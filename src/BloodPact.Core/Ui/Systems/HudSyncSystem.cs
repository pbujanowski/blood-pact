using System.Threading;
using Arch.Core;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;
using BloodPact.Core.Ui.Components;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ui.Systems;

public sealed class HudSyncSystem
{
    private static readonly UiColor NormalBloodColor = new(138, 18, 48);
    private static readonly UiColor FrenzyBloodColor = new(240, 52, 72);
    private static readonly UiColor ReadyFeedColor = new(220, 48, 84);
    private static readonly UiColor IdleFeedColor = new(120, 32, 54);
    private static readonly UiColor HiddenSuspicionColor = new(86, 148, 122);
    private static readonly UiColor RumorsSuspicionColor = new(222, 168, 74);
    private static readonly UiColor HuntedSuspicionColor = new(214, 42, 58);

    private readonly QueryDescription _hudQuery =
        new QueryDescription().WithAll<UiHudElementComponent>();
    private readonly QueryDescription _staggeredEnemyQuery =
        new QueryDescription().WithAll<PositionComponent, HealthComponent, FactionComponent, StaggerComponent>();
    private readonly ForEach _syncHudElement;
    private readonly ForEach _checkStaggeredEnemy;

    private ArchWorld? _uiWorld;
    private ArchWorld? _gameplayWorld;
    private Entity _player;
    private int _updateInProgress;

    private float _healthRatio;
    private int _healthCurrentInt = -1;
    private int _healthMaxInt = -1;
    private string _cachedHealthText = "0/0";

    private float _bloodRatio;
    private int _bloodCurrentInt = -1;
    private int _bloodMaxInt = -1;
    private string _cachedBloodText = "0/0";
    private bool _isFrenzyActive;
    private bool _hasFrenzyState;

    private float _attackReadyRatio;
    private float _dashReadyRatio;
    private float _feedReadyRatio;
    private bool _hasFeedTargetInRange;
    private float _suspicionRatio;
    private int _alertTier;

    private bool _hasMoonPhase;
    private MoonPhase _moonPhase;
    private string _objectiveText = "OBJECTIVE: -";

    public HudSyncSystem()
    {
        _syncHudElement = SyncHudElement;
        _checkStaggeredEnemy = CheckStaggeredEnemy;
    }

    public void Update(ArchWorld uiWorld, ArchWorld gameplayWorld, Entity player)
    {
        ArgumentNullException.ThrowIfNull(uiWorld);
        ArgumentNullException.ThrowIfNull(gameplayWorld);

        if (Interlocked.CompareExchange(ref _updateInProgress, 1, 0) != 0)
        {
            throw new InvalidOperationException("HUD sync system updates cannot overlap.");
        }

        _uiWorld = uiWorld;
        _gameplayWorld = gameplayWorld;
        _player = player;

        try
        {
            SnapshotGameplayState(gameplayWorld, player);
            uiWorld.Query(in _hudQuery, _syncHudElement);
        }
        finally
        {
            _uiWorld = null;
            _gameplayWorld = null;
            Volatile.Write(ref _updateInProgress, 0);
        }
    }

    private void SnapshotGameplayState(ArchWorld gameplayWorld, Entity player)
    {
        _hasMoonPhase = MoonCycleSystem.TryGetActivePhase(gameplayWorld, out _moonPhase);
        _hasFeedTargetInRange = false;
        _suspicionRatio = 0f;
        _alertTier = 0;

        if (!gameplayWorld.IsAlive(player))
        {
            _healthRatio = 0f;
            _bloodRatio = 0f;
            _isFrenzyActive = false;
            _attackReadyRatio = 0f;
            _dashReadyRatio = 0f;
            _feedReadyRatio = 0f;
            return;
        }

        if (gameplayWorld.Has<HealthComponent>(player))
        {
            var health = gameplayWorld.Get<HealthComponent>(player);
            _healthRatio = health.Max > 0f ? Math.Clamp(health.Current / health.Max, 0f, 1f) : 0f;
            var cur = (int)MathF.Ceiling(health.Current);
            var max = (int)MathF.Ceiling(health.Max);
            if (cur != _healthCurrentInt || max != _healthMaxInt)
            {
                _healthCurrentInt = cur;
                _healthMaxInt = max;
                _cachedHealthText = $"{cur}/{max}";
            }
        }

        if (gameplayWorld.Has<BloodPoolComponent>(player))
        {
            var blood = gameplayWorld.Get<BloodPoolComponent>(player);
            _bloodRatio = blood.Max > 0f ? Math.Clamp(blood.Current / blood.Max, 0f, 1f) : 0f;
            var cur = (int)MathF.Ceiling(blood.Current);
            var max = (int)MathF.Ceiling(blood.Max);
            if (cur != _bloodCurrentInt || max != _bloodMaxInt)
            {
                _bloodCurrentInt = cur;
                _bloodMaxInt = max;
                _cachedBloodText = $"{cur}/{max}";
            }
        }

        _isFrenzyActive = gameplayWorld.Has<BloodFrenzyComponent>(player) &&
                          gameplayWorld.Get<BloodFrenzyComponent>(player).IsActive;

        if (gameplayWorld.Has<MeleeAttackComponent>(player))
        {
            var attack = gameplayWorld.Get<MeleeAttackComponent>(player);
            _attackReadyRatio = attack.CooldownSeconds > 0f
                ? Math.Clamp(1f - attack.CooldownRemaining / attack.CooldownSeconds, 0f, 1f)
                : 1f;
        }
        else
        {
            _attackReadyRatio = 1f;
        }

        if (gameplayWorld.Has<DashComponent>(player))
        {
            var dash = gameplayWorld.Get<DashComponent>(player);
            _dashReadyRatio = dash.CooldownSeconds > 0f
                ? Math.Clamp(1f - dash.CooldownRemaining / dash.CooldownSeconds, 0f, 1f)
                : 1f;
        }
        else
        {
            _dashReadyRatio = 1f;
        }

        if (gameplayWorld.Has<FeedComponent>(player))
        {
            var feed = gameplayWorld.Get<FeedComponent>(player);
            _feedReadyRatio = feed.RecoverySeconds > 0f
                ? Math.Clamp(1f - feed.RecoveryRemainingSeconds / feed.RecoverySeconds, 0f, 1f)
                : 1f;
            gameplayWorld.Query(in _staggeredEnemyQuery, _checkStaggeredEnemy);
        }
        else
        {
            _feedReadyRatio = 1f;
        }

        _hasFrenzyState = _isFrenzyActive;
        _objectiveText = BuildObjectiveText(gameplayWorld);

        if (gameplayWorld.Has<SuspicionComponent>(player))
        {
            var suspicion = gameplayWorld.Get<SuspicionComponent>(player);
            _suspicionRatio = Math.Clamp(suspicion.Current / SuspicionSystem.MaxSuspicion, 0f, 1f);
            _alertTier = suspicion.AlertTier is >= 0 and <= 2
                ? suspicion.AlertTier
                : suspicion.Current >= SuspicionSystem.HuntedThreshold
                    ? 2
                    : suspicion.Current >= SuspicionSystem.RumorsThreshold ? 1 : 0;
        }
    }

    private void CheckStaggeredEnemy(Entity entity)
    {
        if (_hasFeedTargetInRange)
        {
            return;
        }

        var gameplayWorld = _gameplayWorld!;
        if (entity == _player ||
            !gameplayWorld.Has<PositionComponent>(_player) ||
            !gameplayWorld.Has<FactionComponent>(_player) ||
            !gameplayWorld.Has<FeedComponent>(_player))
        {
            return;
        }

        var health = gameplayWorld.Get<HealthComponent>(entity);
        var stagger = gameplayWorld.Get<StaggerComponent>(entity);
        var faction = gameplayWorld.Get<FactionComponent>(entity).Value;
        var playerFaction = gameplayWorld.Get<FactionComponent>(_player).Value;

        if (health.Current <= 0f ||
            stagger.RemainingSeconds <= 0f ||
            faction == playerFaction ||
            faction == Faction.Neutral)
        {
            return;
        }

        var playerPosition = gameplayWorld.Get<PositionComponent>(_player).Value;
        var enemyPosition = gameplayWorld.Get<PositionComponent>(entity).Value;
        var range = gameplayWorld.Get<FeedComponent>(_player).Range;
        var dx = (double)enemyPosition.X - playerPosition.X;
        var dy = (double)enemyPosition.Y - playerPosition.Y;
        if (dx * dx + dy * dy <= (double)range * range)
        {
            _hasFeedTargetInRange = true;
        }
    }

    private void SyncHudElement(Entity entity)
    {
        var uiWorld = _uiWorld ?? throw new InvalidOperationException("The HUD sync query is not active.");
        var role = uiWorld.Get<UiHudElementComponent>(entity).Role;

        switch (role)
        {
            case HudElementRole.HealthOrb:
                if (uiWorld.Has<UiBarComponent>(entity))
                {
                    uiWorld.Get<UiBarComponent>(entity).FillFraction = _healthRatio;
                }

                if (uiWorld.Has<UiTextComponent>(entity))
                {
                    uiWorld.Get<UiTextComponent>(entity).Text = _cachedHealthText;
                }

                break;

            case HudElementRole.BloodOrb:
                if (uiWorld.Has<UiBarComponent>(entity))
                {
                    ref var bar = ref uiWorld.Get<UiBarComponent>(entity);
                    bar.FillFraction = _bloodRatio;
                    bar.FillColor = _hasFrenzyState ? FrenzyBloodColor : NormalBloodColor;
                }

                if (uiWorld.Has<UiTextComponent>(entity))
                {
                    uiWorld.Get<UiTextComponent>(entity).Text = _cachedBloodText;
                }

                break;

            case HudElementRole.BloodText:
                if (uiWorld.Has<UiTextComponent>(entity))
                {
                    uiWorld.Get<UiTextComponent>(entity).Text = _hasFrenzyState ? "FRENZY!" : "BLOOD";
                }

                break;

            case HudElementRole.MoonBadge:
                if (_hasMoonPhase && uiWorld.Has<UiBarComponent>(entity))
                {
                    uiWorld.Get<UiBarComponent>(entity).FillColor = GetMoonColor(_moonPhase);
                }

                break;

            case HudElementRole.MoonLabel:
                if (_hasMoonPhase && uiWorld.Has<UiTextComponent>(entity))
                {
                    uiWorld.Get<UiTextComponent>(entity).Text = GetMoonLabel(_moonPhase);
                }

                break;

            case HudElementRole.PrimaryAttackSlot:
                if (uiWorld.Has<UiBarComponent>(entity))
                {
                    uiWorld.Get<UiBarComponent>(entity).FillFraction = _attackReadyRatio;
                }

                break;

            case HudElementRole.DashSlot:
                if (uiWorld.Has<UiBarComponent>(entity))
                {
                    uiWorld.Get<UiBarComponent>(entity).FillFraction = _dashReadyRatio;
                }

                break;

            case HudElementRole.FeedSlot:
                if (uiWorld.Has<UiBarComponent>(entity))
                {
                    ref var feedBar = ref uiWorld.Get<UiBarComponent>(entity);
                    feedBar.FillFraction = _feedReadyRatio;
                    feedBar.FillColor = _hasFeedTargetInRange ? ReadyFeedColor : IdleFeedColor;
                }

                break;

            case HudElementRole.ObjectiveText:
                if (uiWorld.Has<UiTextComponent>(entity))
                {
                    uiWorld.Get<UiTextComponent>(entity).Text = _objectiveText;
                }
                break;

            case HudElementRole.SuspicionBar:
                if (uiWorld.Has<UiBarComponent>(entity))
                {
                    ref var suspicionBar = ref uiWorld.Get<UiBarComponent>(entity);
                    suspicionBar.FillFraction = _suspicionRatio;
                    suspicionBar.FillColor = GetSuspicionColor(_alertTier);
                }

                break;

            case HudElementRole.SuspicionLabel:
                if (uiWorld.Has<UiTextComponent>(entity))
                {
                    ref var suspicionText = ref uiWorld.Get<UiTextComponent>(entity);
                    suspicionText.Text = GetAlertTierLabel(_alertTier);
                    suspicionText.Color = GetSuspicionColor(_alertTier);
                }

                break;
        }
    }

    private static UiColor GetSuspicionColor(int alertTier)
    {
        return alertTier switch
        {
            2 => HuntedSuspicionColor,
            1 => RumorsSuspicionColor,
            _ => HiddenSuspicionColor
        };
    }

    private static string GetAlertTierLabel(int alertTier)
    {
        return alertTier switch
        {
            2 => "HUNTED",
            1 => "RUMORS",
            _ => "HIDDEN"
        };
    }

    private static string BuildObjectiveText(ArchWorld gameplayWorld)
    {
        QuestComponent? active = null;
        QuestComponent? completed = null;
        var query = new QueryDescription().WithAll<QuestComponent>();
        gameplayWorld.Query(in query, (Entity _, ref QuestComponent quest) =>
        {
            if (quest.State == QuestState.Active && active is null)
            {
                active = quest;
            }
            else if (quest.State == QuestState.Completed && completed is null)
            {
                completed = quest;
            }
        });

        var quest = active ?? completed;
        if (quest is null)
        {
            return "OBJECTIVE: Explore Vesper";
        }

        var q = quest.Value;
        var prefix = q.State == QuestState.Completed ? "TURN IN" : "OBJECTIVE";
        var target = !string.IsNullOrWhiteSpace(q.TargetItemId) ? q.TargetItemId.Replace('_', ' ') : q.TargetFaction.ToString();
        var detail = q.ObjectiveType switch
        {
            QuestObjectiveType.Kill => $"Slay {target} ({q.CurrentCount}/{q.RequiredCount})",
            QuestObjectiveType.Fetch => $"Find {q.TargetItemId.Replace('_', ' ')} ({q.CurrentCount}/{q.RequiredCount})",
            QuestObjectiveType.Explore => $"Reach objective ({q.CurrentCount}/{q.RequiredCount})",
            _ => q.Title
        };
        return $"{prefix}: {detail}";
    }

    private static UiColor GetMoonColor(MoonPhase phase)
    {
        return phase switch
        {
            MoonPhase.NewMoon => new UiColor(56, 62, 82),
            MoonPhase.Waxing => new UiColor(178, 188, 212),
            MoonPhase.BloodMoon => new UiColor(214, 42, 58),
            MoonPhase.Waning => new UiColor(114, 134, 174),
            _ => new UiColor(255, 255, 255)
        };
    }

    private static string GetMoonLabel(MoonPhase phase)
    {
        return phase switch
        {
            MoonPhase.NewMoon => "NEW MOON",
            MoonPhase.Waxing => "WAXING",
            MoonPhase.BloodMoon => "BLOOD MOON",
            MoonPhase.Waning => "WANING",
            _ => "NIGHT"
        };
    }
}
