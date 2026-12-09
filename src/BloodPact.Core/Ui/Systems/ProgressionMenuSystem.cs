using System.Threading;
using Arch.Core;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;
using BloodPact.Core.Input;
using BloodPact.Core.Ui.Components;
using ArchWorld = Arch.Core.World;
using EcsWorld = Arch.Core.World;

namespace BloodPact.Core.Ui.Systems;

public sealed class ProgressionMenuSystem
{
    private readonly QueryDescription _screenQuery =
        new QueryDescription().WithAll<UiTransformComponent, UiScreenTagComponent>();
    private readonly QueryDescription _focusQuery =
        new QueryDescription().WithAll<UiTransformComponent, UiFocusableComponent, UiScreenTagComponent>();
    private readonly ForEach _setVisibility;
    private ArchWorld? _uiWorld;
    private UiScreen _visibleScreen;
    private int _updateInProgress;

    private readonly CharacterSheetUi _sheet;
    private readonly PowerTreeUi _tree;

    public ProgressionMenuSystem(CharacterSheetUi sheet, PowerTreeUi tree)
    {
        _sheet = sheet;
        _tree = tree;
        _setVisibility = SetVisibility;
    }

    public UiScreen VisibleScreen => _visibleScreen;

    public void Hide()
    {
        _visibleScreen = UiScreen.None;
    }

    public void Update(ArchWorld uiWorld, EcsWorld gameplayWorld, Entity player, InputFrame input)
    {
        ArgumentNullException.ThrowIfNull(uiWorld);
        ArgumentNullException.ThrowIfNull(gameplayWorld);

        if (Interlocked.CompareExchange(ref _updateInProgress, 1, 0) != 0)
        {
            throw new InvalidOperationException("Progression menu system updates cannot overlap.");
        }

        _uiWorld = uiWorld;
        try
        {
            HandleToggle(input);
            ApplyVisibility(uiWorld);
            SyncCharacterSheet(uiWorld, gameplayWorld, player);
            SyncPowerTree(uiWorld, gameplayWorld, player);
        }
        finally
        {
            _uiWorld = null;
            Volatile.Write(ref _updateInProgress, 0);
        }
    }

    public void ConsumeClicks(ArchWorld uiWorld, EcsWorld gameplayWorld, Entity player)
    {
        ArgumentNullException.ThrowIfNull(uiWorld);
        ArgumentNullException.ThrowIfNull(gameplayWorld);

        if (Interlocked.CompareExchange(ref _updateInProgress, 1, 0) != 0)
        {
            throw new InvalidOperationException("Progression menu system updates cannot overlap.");
        }

        _uiWorld = uiWorld;
        try
        {
            HandleClicks(uiWorld, gameplayWorld, player);
        }
        finally
        {
            _uiWorld = null;
            Volatile.Write(ref _updateInProgress, 0);
        }
    }

    private void HandleToggle(InputFrame input)
    {
        var toggleSheet = (input.PressedActions & GameAction.ToggleCharacterSheet) != 0;
        var toggleTree = (input.PressedActions & GameAction.TogglePowerTree) != 0;
        var cancel = (input.PressedActions & GameAction.UiCancel) != 0;

        if (toggleSheet)
        {
            _visibleScreen = _visibleScreen == UiScreen.CharacterSheet ? UiScreen.None : UiScreen.CharacterSheet;
        }
        else if (toggleTree)
        {
            _visibleScreen = _visibleScreen == UiScreen.PowerTree ? UiScreen.None : UiScreen.PowerTree;
        }
        else if (cancel && _visibleScreen != UiScreen.None)
        {
            _visibleScreen = UiScreen.None;
        }
    }

    private void ApplyVisibility(ArchWorld uiWorld)
    {
        uiWorld.Query(in _screenQuery, _setVisibility);
        // Clear focus on hidden screens.
        uiWorld.Query(in _focusQuery, (Entity entity, ref UiTransformComponent t, ref UiFocusableComponent f, ref UiScreenTagComponent tag) =>
        {
            if (tag.Screen is not (UiScreen.CharacterSheet or UiScreen.PowerTree))
            {
                return;
            }
            if (tag.Screen != _visibleScreen || _visibleScreen == UiScreen.None)
            {
                f.IsFocused = false;
            }
        });
        EnsureInitialFocus(uiWorld);
    }

    private void SetVisibility(Entity entity)
    {
        var world = _uiWorld ?? throw new InvalidOperationException("Progression menu query is not active.");
        var tag = world.Get<UiScreenTagComponent>(entity);
        if (tag.Screen is not (UiScreen.CharacterSheet or UiScreen.PowerTree))
        {
            return;
        }

        var visible = tag.Screen == _visibleScreen && _visibleScreen != UiScreen.None;
        world.Get<UiTransformComponent>(entity).IsVisible = visible;

        if (!visible && world.Has<UiFocusableComponent>(entity))
        {
            world.Get<UiFocusableComponent>(entity).IsFocused = false;
        }
    }

    private void EnsureInitialFocus(ArchWorld uiWorld)
    {
        if (_visibleScreen == UiScreen.None)
        {
            return;
        }

        var hasFocus = false;
        var hasEnabledFocus = false;
        Entity focused = Entity.Null;
        uiWorld.Query(in _focusQuery, (Entity entity, ref UiTransformComponent t, ref UiFocusableComponent f, ref UiScreenTagComponent tag) =>
        {
            if (tag.Screen == _visibleScreen && t.IsVisible && f.IsFocused)
            {
                hasFocus = true;
                focused = entity;
                hasEnabledFocus = !uiWorld.Has<UiButtonComponent>(entity) || uiWorld.Get<UiButtonComponent>(entity).IsEnabled;
            }
        });
        if (hasFocus && hasEnabledFocus)
        {
            return;
        }

        if (focused != Entity.Null && uiWorld.IsAlive(focused) && uiWorld.Has<UiFocusableComponent>(focused))
        {
            uiWorld.Get<UiFocusableComponent>(focused).IsFocused = false;
        }

        Entity first = Entity.Null;
        if (_visibleScreen == UiScreen.CharacterSheet)
        {
            first = FindFirstEnabledButton(uiWorld, _sheet.Rows[0].Button, _sheet.Rows[1].Button, _sheet.Rows[2].Button, _sheet.Rows[3].Button, _sheet.Rows[4].Button);
        }
        else if (_visibleScreen == UiScreen.PowerTree)
        {
            foreach (var node in _tree.Nodes)
            {
                if (IsEnabledButton(uiWorld, node.Button))
                {
                    first = node.Button;
                    break;
                }
            }
        }

        if (first != Entity.Null)
        {
            uiWorld.Get<UiFocusableComponent>(first).IsFocused = true;
        }
    }

    private static Entity FindFirstEnabledButton(ArchWorld uiWorld, params Entity[] buttons)
    {
        foreach (var button in buttons)
        {
            if (IsEnabledButton(uiWorld, button))
            {
                return button;
            }
        }

        // Fall back to any existing focusable button so keyboard navigation still works.
        foreach (var button in buttons)
        {
            if (button != Entity.Null && uiWorld.IsAlive(button) && uiWorld.Has<UiFocusableComponent>(button))
            {
                return button;
            }
        }

        return Entity.Null;
    }

    private static bool IsEnabledButton(ArchWorld uiWorld, Entity entity)
    {
        return entity != Entity.Null &&
               uiWorld.IsAlive(entity) &&
               uiWorld.Has<UiButtonComponent>(entity) &&
               uiWorld.Get<UiButtonComponent>(entity).IsEnabled &&
               uiWorld.Has<UiFocusableComponent>(entity);
    }

    private void ClearFocusForScreen(Entity entity)
    {
        var world = _uiWorld ?? throw new InvalidOperationException("Progression menu query is not active.");
        var tag = world.Get<UiScreenTagComponent>(entity);
        if (tag.Screen != _visibleScreen)
        {
            world.Get<UiFocusableComponent>(entity).IsFocused = false;
        }
    }

    private void SyncCharacterSheet(ArchWorld uiWorld, EcsWorld gameplayWorld, Entity player)
    {
        if (!gameplayWorld.IsAlive(player) ||
            !gameplayWorld.Has<AttributesComponent>(player) ||
            !gameplayWorld.Has<ExperienceComponent>(player))
        {
            return;
        }

        var attributes = gameplayWorld.Get<AttributesComponent>(player);
        var experience = gameplayWorld.Get<ExperienceComponent>(player);
        SetText(uiWorld, _sheet.LevelText, $"LEVEL {experience.Level}");
        SetText(uiWorld, _sheet.XpText, $"XP {(int)experience.CurrentXp}/{(int)experience.XpToNextLevel}");
        SetText(uiWorld, _sheet.PointsText, $"POINTS {attributes.UnspentPoints}");

        var rows = _sheet.Rows;
        SetRow(uiWorld, rows[0], attributes.Strength, attributes.UnspentPoints);
        SetRow(uiWorld, rows[1], attributes.Dexterity, attributes.UnspentPoints);
        SetRow(uiWorld, rows[2], attributes.Vitality, attributes.UnspentPoints);
        SetRow(uiWorld, rows[3], attributes.BloodPotency, attributes.UnspentPoints);
        SetRow(uiWorld, rows[4], attributes.Occultism, attributes.UnspentPoints);
    }

    private static void SetRow(ArchWorld uiWorld, AttributeRowUi row, int value, int unspent)
    {
        SetText(uiWorld, row.Value, value.ToString());
        if (uiWorld.IsAlive(row.Button) && uiWorld.Has<UiButtonComponent>(row.Button))
        {
            uiWorld.Get<UiButtonComponent>(row.Button).IsEnabled = unspent > 0;
        }
    }

    private void SyncPowerTree(ArchWorld uiWorld, EcsWorld gameplayWorld, Entity player)
    {
        if (!gameplayWorld.IsAlive(player) || !gameplayWorld.Has<VampiricPowersComponent>(player))
        {
            return;
        }

        var powers = gameplayWorld.Get<VampiricPowersComponent>(player);
        SetText(uiWorld, _tree.PointsText, $"SKILL POINTS {powers.AvailableSkillPoints}");

        foreach (var node in _tree.Nodes)
        {
            if (!ProgressionSystem.TryGetPowerDefinition(node.Power, out var definition))
            {
                continue;
            }

            var unlocked = (powers.UnlockedPowers & node.Power) != 0;
            var prereqMet = definition.Prerequisite == VampiricPowerFlags.None ||
                            (powers.UnlockedPowers & definition.Prerequisite) != 0;
            var canUnlock = !unlocked && prereqMet && powers.AvailableSkillPoints >= definition.Cost;

            var status = unlocked ? "UNLOCKED" : prereqMet ? $"COST {definition.Cost}" : "LOCKED";
            SetText(uiWorld, node.Status, status);
            SetTextColor(uiWorld, node.Status, unlocked
                ? new UiColor(160, 220, 160)
                : canUnlock
                    ? new UiColor(235, 228, 232)
                    : new UiColor(140, 128, 140));

            if (uiWorld.IsAlive(node.Button) && uiWorld.Has<UiButtonComponent>(node.Button))
            {
                uiWorld.Get<UiButtonComponent>(node.Button).IsEnabled = canUnlock;
            }
        }
    }

    private static void HandleClicks(ArchWorld uiWorld, EcsWorld gameplayWorld, Entity player)
    {
        if (!gameplayWorld.IsAlive(player))
        {
            return;
        }

        var query = new QueryDescription().WithAll<UiTransformComponent, UiButtonComponent, UiScreenTagComponent>();
        uiWorld.Query(in query, (Entity entity, ref UiTransformComponent transform, ref UiButtonComponent button, ref UiScreenTagComponent tag) =>
        {
            if (!transform.IsVisible || !button.WasClicked || !button.IsEnabled)
            {
                return;
            }

            if (tag.Screen == UiScreen.CharacterSheet)
            {
                var attribute = button.ActionId switch
                {
                    ProgressionMenuBuilder.ActionAllocateStrength => AttributeKind.Strength,
                    ProgressionMenuBuilder.ActionAllocateDexterity => AttributeKind.Dexterity,
                    ProgressionMenuBuilder.ActionAllocateVitality => AttributeKind.Vitality,
                    ProgressionMenuBuilder.ActionAllocateBloodPotency => AttributeKind.BloodPotency,
                    ProgressionMenuBuilder.ActionAllocateOccultism => AttributeKind.Occultism,
                    _ => (AttributeKind?)null
                };

                if (attribute.HasValue && gameplayWorld.Has<AttributeAllocationRequestComponent>(player))
                {
                    ref var request = ref gameplayWorld.Get<AttributeAllocationRequestComponent>(player);
                    request.HasRequest = true;
                    request.Attribute = attribute.Value;
                }
            }
            else if (tag.Screen == UiScreen.PowerTree &&
                     ProgressionMenuBuilder.TryParsePowerAction(button.ActionId, out var power) &&
                     gameplayWorld.Has<PowerUnlockRequestComponent>(player))
            {
                ref var request = ref gameplayWorld.Get<PowerUnlockRequestComponent>(player);
                request.HasRequest = true;
                request.Power = power;
            }
        });
    }

    private static void SetText(ArchWorld world, Entity entity, string value)
    {
        if (entity != Entity.Null && world.IsAlive(entity) && world.Has<UiTextComponent>(entity))
        {
            world.Get<UiTextComponent>(entity).Text = value;
        }
    }

    private static void SetTextColor(ArchWorld world, Entity entity, UiColor color)
    {
        if (entity != Entity.Null && world.IsAlive(entity) && world.Has<UiTextComponent>(entity))
        {
            world.Get<UiTextComponent>(entity).Color = color;
        }
    }
}
