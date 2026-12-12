using System.Threading;
using Arch.Core;
using BloodPact.Core.Audio;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Events;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ecs.Systems;

public sealed class QuestSystem
{
    private readonly QueryDescription _questQuery = new QueryDescription().WithAll<QuestComponent>();
    private readonly QueryDescription _killTargetQuery = new QueryDescription().WithAll<HealthComponent, QuestKillTargetComponent>();
    private readonly QueryDescription _pickupQuery = new QueryDescription().WithAll<PositionComponent, QuestItemPickupComponent>();
    private readonly ForEach _validateQuest;
    private readonly ForEach _processKill;
    private readonly ForEach _processPickup;
    private readonly ForEach _processExplore;
    private readonly ForEach _grantReward;
    private readonly ForEach _applyKillCredit;
    private readonly ForEach _applyPickupCredit;

    private ArchWorld? _world;
    private Entity _player;
    private bool _hasPlayer;
    private int _updateInProgress;
    private Faction _pendingKillFaction;
    private string _pendingKillTargetId = string.Empty;
    private string _pendingKillArchetype = string.Empty;
    private string _pendingItemId = string.Empty;
    private bool _pendingPickupCollected;

    public QuestSystem()
    {
        _validateQuest = ValidateQuest;
        _processKill = ProcessKill;
        _processPickup = ProcessPickup;
        _processExplore = ProcessExplore;
        _grantReward = GrantReward;
        _applyKillCredit = ApplyKillCredit;
        _applyPickupCredit = ApplyPickupCredit;
    }

    public AudioEventBuffer? AudioEvents { get; set; }

    public GameplayEventBuffer? GameplayEvents { get; set; }

    public void Update(ArchWorld world, Entity player)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (Interlocked.CompareExchange(ref _updateInProgress, 1, 0) != 0)
        {
            throw new InvalidOperationException("Quest system updates cannot overlap.");
        }

        _world = world;
        _player = player;
        _hasPlayer = world.IsAlive(player)
            && world.Has<PositionComponent>(player)
            && world.Has<FactionComponent>(player);
        try
        {
            world.Query(in _questQuery, _validateQuest);
            world.Query(in _killTargetQuery, _processKill);
            world.Query(in _pickupQuery, _processPickup);
            world.Query(in _questQuery, _processExplore);
            world.Query(in _questQuery, _grantReward);
            ActivatePrerequisiteUnlockedQuests(world);
        }
        finally
        {
            _world = null;
            Volatile.Write(ref _updateInProgress, 0);
        }
    }

    public static void ActivateById(ArchWorld world, string questId)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (string.IsNullOrWhiteSpace(questId))
        {
            return;
        }

        var query = new QueryDescription().WithAll<QuestComponent>();
        world.Query(in query, (Entity _, ref QuestComponent quest) =>
        {
            if (quest.State == QuestState.NotStarted &&
                string.Equals(quest.QuestId, questId, StringComparison.OrdinalIgnoreCase))
            {
                quest.State = QuestState.Active;
            }
        });
    }

    public static void TryTurnInById(ArchWorld world, string questId)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (string.IsNullOrWhiteSpace(questId))
        {
            return;
        }

        var query = new QueryDescription().WithAll<QuestComponent>();
        world.Query(in query, (Entity _, ref QuestComponent quest) =>
        {
            if (quest.State == QuestState.Completed &&
                string.Equals(quest.QuestId, questId, StringComparison.OrdinalIgnoreCase))
            {
                quest.State = QuestState.TurnedIn;
            }
        });
    }

    private static void ActivatePrerequisiteUnlockedQuests(ArchWorld world)
    {
        var completed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var query = new QueryDescription().WithAll<QuestComponent>();
        world.Query(in query, (Entity _, ref QuestComponent quest) =>
        {
            if (quest.State is QuestState.Completed or QuestState.TurnedIn && !string.IsNullOrWhiteSpace(quest.QuestId))
            {
                completed.Add(quest.QuestId);
            }
        });

        world.Query(in query, (Entity _, ref QuestComponent quest) =>
        {
            if (quest.State != QuestState.NotStarted)
            {
                return;
            }

            var hasPrereq = !string.IsNullOrWhiteSpace(quest.PrerequisiteQuestId);
            if (!hasPrereq)
            {
                return;
            }

            if (completed.Contains(quest.PrerequisiteQuestId))
            {
                quest.State = QuestState.Active;
            }
        });
    }

    private void ValidateQuest(Entity entity)
    {
        var world = GetActiveWorld();
        ref var quest = ref world.Get<QuestComponent>(entity);

        if (string.IsNullOrWhiteSpace(quest.QuestId) || string.IsNullOrWhiteSpace(quest.Title))
        {
            throw new InvalidDataException("Quest id and title must not be empty.");
        }
        if (!Enum.IsDefined(quest.ObjectiveType) || !Enum.IsDefined(quest.State) || !Enum.IsDefined(quest.TargetFaction))
        {
            throw new InvalidDataException("Quest enum values must be valid.");
        }
        if (quest.RequiredCount <= 0 || quest.CurrentCount < 0)
        {
            throw new InvalidDataException("Quest counts must be valid.");
        }
        if (!float.IsFinite(quest.TargetPosition.X) || !float.IsFinite(quest.TargetPosition.Y) ||
            !float.IsFinite(quest.TargetRadius) || quest.TargetRadius < 0f ||
            !float.IsFinite(quest.RewardXp) || quest.RewardXp < 0f)
        {
            throw new InvalidDataException("Quest numeric values must be finite and valid.");
        }
        if (quest.ObjectiveType == QuestObjectiveType.Explore && quest.TargetRadius <= 0f)
        {
            throw new InvalidDataException("Explore quests require a positive radius.");
        }
        if (quest.ObjectiveType == QuestObjectiveType.Fetch && string.IsNullOrWhiteSpace(quest.TargetItemId))
        {
            throw new InvalidDataException("Fetch quests require a target item id.");
        }

        if (quest.State == QuestState.Active && quest.CurrentCount >= quest.RequiredCount)
        {
            quest.State = QuestState.Completed;
        }

        if (quest.State == QuestState.NotStarted && quest.AutoActivate && string.IsNullOrWhiteSpace(quest.PrerequisiteQuestId))
        {
            quest.State = QuestState.Active;
        }
    }

    private void ProcessKill(Entity entity)
    {
        var world = GetActiveWorld();
        var health = world.Get<HealthComponent>(entity);
        ref var target = ref world.Get<QuestKillTargetComponent>(entity);
        if (!Enum.IsDefined(target.Faction))
        {
            throw new InvalidDataException("Quest kill target faction is invalid.");
        }
        if (target.Counted || health.Current > 0f)
        {
            return;
        }

        _pendingKillFaction = target.Faction;
        _pendingKillTargetId = target.TargetId ?? string.Empty;
        _pendingKillArchetype = target.Archetype ?? string.Empty;
        world.Query(in _questQuery, _applyKillCredit);
        target.Counted = true;
    }

    private void ApplyKillCredit(Entity entity)
    {
        var world = GetActiveWorld();
        ref var quest = ref world.Get<QuestComponent>(entity);
        if (quest.State != QuestState.Active || quest.ObjectiveType != QuestObjectiveType.Kill)
        {
            return;
        }
        if (quest.TargetFaction != Faction.Neutral && _pendingKillFaction != quest.TargetFaction)
        {
            return;
        }
        if (!string.IsNullOrWhiteSpace(quest.TargetItemId) &&
            !string.Equals(quest.TargetItemId, _pendingKillTargetId, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(quest.TargetItemId, _pendingKillArchetype, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        quest.CurrentCount = Math.Min(quest.RequiredCount, quest.CurrentCount + 1);
        if (quest.CurrentCount >= quest.RequiredCount)
        {
            quest.State = QuestState.Completed;
        }
    }

    private void ProcessPickup(Entity entity)
    {
        if (!_hasPlayer)
        {
            return;
        }

        var world = GetActiveWorld();
        ref var pickup = ref world.Get<QuestItemPickupComponent>(entity);
        if (string.IsNullOrWhiteSpace(pickup.ItemId) || pickup.Collected)
        {
            return;
        }

        var playerPos = world.Get<PositionComponent>(_player).Value;
        var pickupPos = world.Get<PositionComponent>(entity).Value;
        var dx = (double)pickupPos.X - playerPos.X;
        var dy = (double)pickupPos.Y - playerPos.Y;
        if (dx * dx + dy * dy > 1.2d * 1.2d)
        {
            return;
        }

        _pendingItemId = pickup.ItemId;
        _pendingPickupCollected = false;
        world.Query(in _questQuery, _applyPickupCredit);
        if (_pendingPickupCollected)
        {
            pickup.Collected = true;
        }
    }

    private void ApplyPickupCredit(Entity entity)
    {
        if (_pendingPickupCollected)
        {
            return;
        }

        var world = GetActiveWorld();
        ref var quest = ref world.Get<QuestComponent>(entity);
        if (quest.State != QuestState.Active || quest.ObjectiveType != QuestObjectiveType.Fetch)
        {
            return;
        }
        if (!string.Equals(quest.TargetItemId, _pendingItemId, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        quest.CurrentCount = Math.Min(quest.RequiredCount, quest.CurrentCount + 1);
        if (quest.CurrentCount >= quest.RequiredCount)
        {
            quest.State = QuestState.Completed;
        }
        _pendingPickupCollected = true;
    }

    private void ProcessExplore(Entity entity)
    {
        if (!_hasPlayer)
        {
            return;
        }

        var world = GetActiveWorld();
        ref var quest = ref world.Get<QuestComponent>(entity);
        if (quest.State != QuestState.Active || quest.ObjectiveType != QuestObjectiveType.Explore)
        {
            return;
        }

        var playerPos = world.Get<PositionComponent>(_player).Value;
        var dx = (double)playerPos.X - quest.TargetPosition.X;
        var dy = (double)playerPos.Y - quest.TargetPosition.Y;
        var radius = (double)quest.TargetRadius;
        if (dx * dx + dy * dy <= radius * radius)
        {
            quest.CurrentCount = quest.RequiredCount;
            quest.State = QuestState.Completed;
        }
    }

    private void GrantReward(Entity entity)
    {
        if (!_hasPlayer)
        {
            return;
        }

        var world = GetActiveWorld();
        ref var quest = ref world.Get<QuestComponent>(entity);
        if (quest.State != QuestState.Completed || quest.RewardGranted)
        {
            return;
        }

        if (quest.RewardXp > 0f && world.Has<ExperienceComponent>(_player))
        {
            ref var xp = ref world.Get<ExperienceComponent>(_player);
            var pending = (double)xp.PendingXp + quest.RewardXp;
            if (!double.IsFinite(pending) || pending > float.MaxValue)
            {
                throw new InvalidDataException("Quest reward XP exceeds supported range.");
            }
            xp.PendingXp = (float)pending;
        }

        AudioEvents?.Enqueue(SfxKey.QuestComplete);
        GameplayEvents?.Enqueue(
            GameplayEventType.QuestCompleted,
            world.Get<PositionComponent>(_player).Value,
            quest.RewardXp,
            entity.Id);
        quest.RewardGranted = true;
        quest.State = QuestState.TurnedIn;
    }

    private ArchWorld GetActiveWorld()
    {
        return _world ?? throw new InvalidOperationException("Quest query is not active.");
    }
}
