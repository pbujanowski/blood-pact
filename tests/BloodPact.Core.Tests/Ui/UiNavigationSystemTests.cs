using System.Numerics;
using Arch.Core;
using BloodPact.Core.Input;
using BloodPact.Core.Ui;
using BloodPact.Core.Ui.Components;
using BloodPact.Core.Ui.Systems;

namespace BloodPact.Core.Tests.Ui;

public sealed class UiNavigationSystemTests
{
    [Fact]
    public void Update_WhenGamepadNavigatesAndConfirms_MovesFocusAndClicksTargetButton()
    {
        using var uiWorld = new UiWorld();
        var topButton = CreateButton(uiWorld, new UiBounds(100f, 100f, 120f, 40f), "TOP", isFocused: true);
        var bottomButton = CreateButton(uiWorld, new UiBounds(100f, 160f, 120f, 40f), "BOTTOM", isFocused: false);

        uiWorld.Entities.Get<UiFocusableComponent>(topButton).Down = bottomButton;
        uiWorld.Entities.Get<UiFocusableComponent>(bottomButton).Up = topButton;

        var system = new UiNavigationSystem();
        system.Update(uiWorld.Entities, CreateInput(pressed: GameAction.UiDown));

        Assert.False(uiWorld.Entities.Get<UiFocusableComponent>(topButton).IsFocused);
        Assert.True(uiWorld.Entities.Get<UiFocusableComponent>(bottomButton).IsFocused);
        Assert.False(uiWorld.Entities.Get<UiButtonComponent>(bottomButton).WasClicked);

        system.Update(uiWorld.Entities, CreateInput(pressed: GameAction.UiConfirm, held: GameAction.UiConfirm));

        var buttonState = uiWorld.Entities.Get<UiButtonComponent>(bottomButton);
        Assert.True(buttonState.WasClicked);
        Assert.True(buttonState.IsPressed);

        system.Update(uiWorld.Entities, CreateInput());
        Assert.False(uiWorld.Entities.Get<UiButtonComponent>(bottomButton).WasClicked);
        Assert.False(uiWorld.Entities.Get<UiButtonComponent>(bottomButton).IsPressed);
    }

    [Fact]
    public void Update_WhenPointerMovesAndClicksTopmostButton_UpdatesFocusAndActivatesTopmostOnly()
    {
        using var uiWorld = new UiWorld();
        var backButton = CreateButton(uiWorld, new UiBounds(100f, 100f, 120f, 40f), "BACK", zOrder: 1, isFocused: true);
        var frontButton = CreateButton(uiWorld, new UiBounds(100f, 100f, 120f, 40f), "FRONT", zOrder: 2, isFocused: false);

        var system = new UiNavigationSystem();
        system.Update(
            uiWorld.Entities,
            CreateInput(pointer: new Vector2(150f, 120f), pressed: GameAction.PrimaryAttack));

        Assert.False(uiWorld.Entities.Get<UiFocusableComponent>(backButton).IsFocused);
        Assert.True(uiWorld.Entities.Get<UiFocusableComponent>(frontButton).IsFocused);
        Assert.False(uiWorld.Entities.Get<UiButtonComponent>(backButton).WasClicked);
        Assert.True(uiWorld.Entities.Get<UiButtonComponent>(frontButton).WasClicked);
    }

    [Fact]
    public void Update_WhenTargetButtonIsDisabled_MovesFocusButConfirmDoesNotClick()
    {
        using var uiWorld = new UiWorld();
        var first = CreateButton(uiWorld, new UiBounds(10f, 10f, 80f, 30f), "FIRST", isFocused: true);
        var disabled = CreateButton(uiWorld, new UiBounds(10f, 50f, 80f, 30f), "DISABLED", isEnabled: false);
        uiWorld.Entities.Get<UiFocusableComponent>(first).Down = disabled;
        uiWorld.Entities.Get<UiFocusableComponent>(disabled).Up = first;

        var system = new UiNavigationSystem();
        system.Update(uiWorld.Entities, CreateInput(pressed: GameAction.UiDown));

        Assert.False(uiWorld.Entities.Get<UiFocusableComponent>(first).IsFocused);
        Assert.True(uiWorld.Entities.Get<UiFocusableComponent>(disabled).IsFocused);

        system.Update(uiWorld.Entities, CreateInput(pressed: GameAction.UiConfirm, held: GameAction.UiConfirm));
        Assert.False(uiWorld.Entities.Get<UiButtonComponent>(disabled).WasClicked);
        Assert.False(uiWorld.Entities.Get<UiButtonComponent>(disabled).IsPressed);
    }

    [Fact]
    public void Update_WhenTargetIsInvisible_KeepsCurrentFocus()
    {
        using var uiWorld = new UiWorld();
        var first = CreateButton(uiWorld, new UiBounds(10f, 10f, 80f, 30f), "FIRST", isFocused: true);
        var hidden = CreateButton(uiWorld, new UiBounds(10f, 50f, 80f, 30f), "HIDDEN", isEnabled: true);
        uiWorld.Entities.Get<UiTransformComponent>(hidden).IsVisible = false;
        uiWorld.Entities.Get<UiFocusableComponent>(first).Down = hidden;

        new UiNavigationSystem().Update(uiWorld.Entities, CreateInput(pressed: GameAction.UiDown));

        Assert.True(uiWorld.Entities.Get<UiFocusableComponent>(first).IsFocused);
        Assert.False(uiWorld.Entities.Get<UiFocusableComponent>(hidden).IsFocused);
    }

    private static Entity CreateButton(
        UiWorld uiWorld,
        UiBounds bounds,
        string actionId,
        int zOrder = 1,
        bool isFocused = false,
        bool isEnabled = true)
    {
        return uiWorld.Entities.Create(
            new UiTransformComponent
            {
                ComputedBounds = bounds,
                Size = new Vector2(bounds.Width, bounds.Height),
                ZOrder = zOrder,
                IsVisible = true
            },
            new UiButtonComponent
            {
                ActionId = actionId,
                IsEnabled = isEnabled
            },
            new UiFocusableComponent
            {
                Up = Entity.Null,
                Down = Entity.Null,
                Left = Entity.Null,
                Right = Entity.Null,
                IsFocused = isFocused
            });
    }

    private static InputFrame CreateInput(
        Vector2 pointer = default,
        GameAction held = GameAction.None,
        GameAction pressed = GameAction.None)
    {
        return new InputFrame(
            Vector2.Zero,
            Vector2.Zero,
            pointer,
            0f,
            0f,
            held,
            pressed);
    }
}
