using System.Threading;
using Arch.Core;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Quests;
using BloodPact.Core.Ui.Components;
using ArchWorld = Arch.Core.World;
using EcsWorld = Arch.Core.World;

namespace BloodPact.Core.Ui.Systems;

public sealed class QuestDialogueUiSystem
{
    private readonly QueryDescription _screenQuery = new QueryDescription().WithAll<UiTransformComponent, UiScreenTagComponent>();
    private readonly QueryDescription _questQuery = new QueryDescription().WithAll<QuestComponent>();
    private readonly ForEach _setVisibility;
    private readonly ForEach _collectQuestLine;
    private ArchWorld? _uiWorld;
    private EcsWorld? _gameplayWorld;
    private UiScreen _visible;
    private int _updateInProgress;
    private readonly QuestLogUi _questLog;
    private readonly DialogueUi _dialogue;
    private readonly List<string> _questLineBuffer = new(3);
    private readonly DialogueTextFormatter _formatter = new();

    public QuestDialogueUiSystem(QuestLogUi questLog, DialogueUi dialogue)
    {
        _questLog = questLog;
        _dialogue = dialogue;
        _setVisibility = SetVisibility;
        _collectQuestLine = CollectQuestLine;
    }

    public bool IsDialogueVisible => _visible == UiScreen.Dialogue;
    public bool IsQuestLogVisible => _visible == UiScreen.QuestLog;

    public void Update(ArchWorld uiWorld, EcsWorld gameplayWorld, Entity player, bool toggleQuestLogRequested, bool closeRequested)
    {
        ArgumentNullException.ThrowIfNull(uiWorld);
        ArgumentNullException.ThrowIfNull(gameplayWorld);
        if (Interlocked.CompareExchange(ref _updateInProgress, 1, 0) != 0)
        {
            throw new InvalidOperationException("Quest/dialogue UI updates cannot overlap.");
        }

        _uiWorld = uiWorld;
        try
        {
            var dialogueActive = gameplayWorld.IsAlive(player)
                && gameplayWorld.Has<DialogueSessionComponent>(player)
                && gameplayWorld.Get<DialogueSessionComponent>(player).IsActive;

            if (dialogueActive)
            {
                _visible = UiScreen.Dialogue;
            }
            else if (toggleQuestLogRequested)
            {
                _visible = _visible == UiScreen.QuestLog ? UiScreen.None : UiScreen.QuestLog;
            }
            else if (closeRequested && _visible == UiScreen.QuestLog)
            {
                _visible = UiScreen.None;
            }
            else if (_visible == UiScreen.Dialogue)
            {
                _visible = UiScreen.None;
            }

            uiWorld.Query(in _screenQuery, _setVisibility);
            SyncQuestLog(uiWorld, gameplayWorld);
            SyncDialogue(uiWorld, gameplayWorld, player);
        }
        finally
        {
            _uiWorld = null;
            Volatile.Write(ref _updateInProgress, 0);
        }
    }

    public void Hide()
    {
        _visible = UiScreen.None;
    }

    private void SetVisibility(Entity entity)
    {
        var world = _uiWorld ?? throw new InvalidOperationException("Quest/dialogue UI query is not active.");
        var tag = world.Get<UiScreenTagComponent>(entity);
        if (tag.Screen is UiScreen.QuestLog or UiScreen.Dialogue)
        {
            world.Get<UiTransformComponent>(entity).IsVisible = tag.Screen == _visible;
        }
    }

    private void SyncQuestLog(ArchWorld uiWorld, EcsWorld gameplayWorld)
    {
        _questLineBuffer.Clear();
        _gameplayWorld = gameplayWorld;
        try
        {
            gameplayWorld.Query(in _questQuery, _collectQuestLine);
        }
        finally
        {
            _gameplayWorld = null;
        }

        SetText(uiWorld, _questLog.Line1, _questLineBuffer.Count > 0 ? _questLineBuffer[0] : "- no active quests");
        SetText(uiWorld, _questLog.Line2, _questLineBuffer.Count > 1 ? _questLineBuffer[1] : string.Empty);
        SetText(uiWorld, _questLog.Line3, _questLineBuffer.Count > 2 ? _questLineBuffer[2] : string.Empty);
    }

    private void CollectQuestLine(Entity entity)
    {
        var world = _gameplayWorld ?? throw new InvalidOperationException("Quest query is not active.");
        ref var quest = ref world.Get<QuestComponent>(entity);
        if (_questLineBuffer.Count >= 3 || quest.State == QuestState.NotStarted)
        {
            return;
        }

        var state = quest.State switch
        {
            QuestState.Active => "ACTIVE",
            QuestState.Completed => "DONE",
            QuestState.TurnedIn => "TURNED IN",
            _ => string.Empty
        };
        var suffix = quest.State == QuestState.Active && !string.IsNullOrWhiteSpace(quest.Description)
            ? $" - {quest.Description}"
            : string.Empty;
        _questLineBuffer.Add($"{quest.Title} {quest.CurrentCount}/{quest.RequiredCount} {state}{suffix}");
    }

    private void SyncDialogue(ArchWorld uiWorld, EcsWorld gameplayWorld, Entity player)
    {
        if (!gameplayWorld.IsAlive(player) || !gameplayWorld.Has<DialogueSessionComponent>(player))
        {
            return;
        }

        var session = gameplayWorld.Get<DialogueSessionComponent>(player);
        if (!session.IsActive)
        {
            return;
        }

        SetText(uiWorld, _dialogue.Speaker, session.Speaker ?? "NPC");
        var gender = gameplayWorld.Has<CharacterIdentityComponent>(player)
            ? gameplayWorld.Get<CharacterIdentityComponent>(player).Gender
            : CharacterGender.Male;
        SetText(uiWorld, _dialogue.Line, _formatter.Format(session.Line, gender));
    }

    private static void SetText(ArchWorld world, Entity entity, string value)
    {
        if (entity != Entity.Null && world.IsAlive(entity) && world.Has<UiTextComponent>(entity))
        {
            world.Get<UiTextComponent>(entity).Text = value;
        }
    }
}
