using Arch.Core;
using BloodPact.Core.App;
using BloodPact.Core.Input;
using BloodPact.Core.Settings;
using BloodPact.Core.Ui.Components;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ui.Systems;

public sealed class FlowMenuSystem
{
    private readonly QueryDescription _screenQuery = new QueryDescription().WithAll<UiTransformComponent, UiScreenTagComponent>();
    private readonly QueryDescription _buttonQuery = new QueryDescription().WithAll<UiTransformComponent, UiButtonComponent, UiScreenTagComponent>();
    private readonly QueryDescription _focusQuery = new QueryDescription().WithAll<UiTransformComponent, UiFocusableComponent, UiScreenTagComponent>();
    private readonly ForEach _setVisibility;
    private readonly ForEach _clearFocus;

    private ArchWorld? _uiWorld;
    private MenuScreen _activeMenu;

    private readonly MenuUi _mainMenu;
    private readonly MenuUi _pauseMenu;
    private readonly OptionsMenuUi _optionsMenu;

    public FlowMenuSystem(MenuUi mainMenu, MenuUi pauseMenu, OptionsMenuUi optionsMenu)
    {
        _mainMenu = mainMenu;
        _pauseMenu = pauseMenu;
        _optionsMenu = optionsMenu;
        _setVisibility = SetVisibility;
        _clearFocus = ClearFocusForInactive;
    }

    public void Update(ArchWorld uiWorld, GameFlowStateMachine flow, InputFrame input)
    {
        ArgumentNullException.ThrowIfNull(uiWorld);
        ArgumentNullException.ThrowIfNull(flow);

        _uiWorld = uiWorld;
        _activeMenu = flow.ActiveMenu;
        try
        {
            if (flow.ActiveMenu == MenuScreen.Options && (input.PressedActions & GameAction.UiCancel) != 0)
            {
                flow.BackFromOptions();
                _activeMenu = flow.ActiveMenu;
            }

            uiWorld.Query(in _screenQuery, _setVisibility);
            uiWorld.Query(in _focusQuery, _clearFocus);
            EnsureInitialFocus(uiWorld, flow.ActiveMenu);
            FlowMenuBuilder.SyncOptionsLabels(_optionsMenu, uiWorld, flow.Settings);
        }
        finally
        {
            _uiWorld = null;
        }
    }

    public GameSettings ConsumeClicks(ArchWorld uiWorld, GameFlowStateMachine flow)
    {
        ArgumentNullException.ThrowIfNull(uiWorld);
        ArgumentNullException.ThrowIfNull(flow);

        var settings = flow.Settings;
        var changed = false;

        uiWorld.Query(in _buttonQuery, (Entity entity, ref UiTransformComponent t, ref UiButtonComponent button, ref UiScreenTagComponent tag) =>
        {
            if (!t.IsVisible || !button.IsEnabled || !button.WasClicked)
            {
                return;
            }

            button.WasClicked = false;
            if (tag.Screen == UiScreen.OptionsMenu)
            {
                var action = FlowMenuBuilder.ParseMenuAction(button.ActionId);
                if (action == MenuAction.Back)
                {
                    flow.BackFromOptions();
                    return;
                }

                if (FlowMenuBuilder.TryApplyOptionAction(button.ActionId, settings, out var updated))
                {
                    settings = updated.Normalized();
                    changed = true;
                }
                return;
            }

            if (tag.Screen == UiScreen.MainMenu || tag.Screen == UiScreen.PauseMenu)
            {
                var action = FlowMenuBuilder.ParseMenuAction(button.ActionId);
                if (action != MenuAction.None)
                {
                    flow.HandleMenuAction(action);
                }
            }
        });

        if (changed)
        {
            flow.ApplySettings(settings);
        }

        return flow.Settings;
    }

    private void SetVisibility(Entity entity)
    {
        var world = _uiWorld ?? throw new InvalidOperationException("Flow menu query is not active.");
        var tag = world.Get<UiScreenTagComponent>(entity);
        if (tag.Screen is not (UiScreen.MainMenu or UiScreen.PauseMenu or UiScreen.OptionsMenu))
        {
            return;
        }

        var visible = ToMenuScreen(tag.Screen) == _activeMenu;
        world.Get<UiTransformComponent>(entity).IsVisible = visible;
        if (!visible && world.Has<UiFocusableComponent>(entity))
        {
            world.Get<UiFocusableComponent>(entity).IsFocused = false;
        }
    }

    private void ClearFocusForInactive(Entity entity)
    {
        var world = _uiWorld ?? throw new InvalidOperationException("Flow menu query is not active.");
        var tag = world.Get<UiScreenTagComponent>(entity);
        if (tag.Screen is not (UiScreen.MainMenu or UiScreen.PauseMenu or UiScreen.OptionsMenu))
        {
            return;
        }

        if (ToMenuScreen(tag.Screen) != _activeMenu && world.Has<UiFocusableComponent>(entity))
        {
            world.Get<UiFocusableComponent>(entity).IsFocused = false;
        }
    }

    private void EnsureInitialFocus(ArchWorld uiWorld, MenuScreen activeMenu)
    {
        if (activeMenu == MenuScreen.None)
        {
            return;
        }

        var hasFocus = false;
        Entity focused = Entity.Null;
        uiWorld.Query(in _focusQuery, (Entity entity, ref UiTransformComponent t, ref UiFocusableComponent f, ref UiScreenTagComponent tag) =>
        {
            if (ToMenuScreen(tag.Screen) == activeMenu && t.IsVisible && f.IsFocused)
            {
                hasFocus = true;
                focused = entity;
            }
        });

        if (hasFocus)
        {
            return;
        }

        if (focused != Entity.Null && uiWorld.IsAlive(focused) && uiWorld.Has<UiFocusableComponent>(focused))
        {
            uiWorld.Get<UiFocusableComponent>(focused).IsFocused = false;
        }

        Entity first = activeMenu switch
        {
            MenuScreen.MainMenu => FirstEnabled(uiWorld, _mainMenu.Buttons),
            MenuScreen.PauseMenu => FirstEnabled(uiWorld, _pauseMenu.Buttons),
            MenuScreen.Options => FirstEnabled(uiWorld, _optionsMenu.MasterButton, _optionsMenu.ResolutionButton, _optionsMenu.InvertAimButton, _optionsMenu.BackButton),
            _ => Entity.Null
        };

        if (first != Entity.Null && uiWorld.IsAlive(first) && uiWorld.Has<UiFocusableComponent>(first))
        {
            uiWorld.Get<UiFocusableComponent>(first).IsFocused = true;
        }
    }

    private static Entity FirstEnabled(ArchWorld world, MenuButtonUi[] buttons)
    {
        foreach (var button in buttons)
        {
            if (IsFocusableEnabledButton(world, button.Button))
            {
                return button.Button;
            }
        }

        return Entity.Null;
    }

    private static Entity FirstEnabled(ArchWorld world, params Entity[] buttons)
    {
        foreach (var button in buttons)
        {
            if (IsFocusableEnabledButton(world, button))
            {
                return button;
            }
        }

        return Entity.Null;
    }

    private static bool IsFocusableEnabledButton(ArchWorld world, Entity button)
    {
        return button != Entity.Null &&
               world.IsAlive(button) &&
               world.Has<UiButtonComponent>(button) &&
               world.Get<UiButtonComponent>(button).IsEnabled &&
               world.Has<UiFocusableComponent>(button);
    }

    private static MenuScreen ToMenuScreen(UiScreen screen) => screen switch
    {
        UiScreen.MainMenu => MenuScreen.MainMenu,
        UiScreen.PauseMenu => MenuScreen.PauseMenu,
        UiScreen.OptionsMenu => MenuScreen.Options,
        _ => MenuScreen.None
    };
}
