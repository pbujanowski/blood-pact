using System.Numerics;
using System.Threading;
using Arch.Core;
using BloodPact.Core.Audio;
using BloodPact.Core.Input;
using BloodPact.Core.Ui.Components;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ui.Systems;

public sealed class UiNavigationSystem
{
    private readonly QueryDescription _buttonQuery =
        new QueryDescription().WithAll<UiTransformComponent, UiButtonComponent>();
    private readonly QueryDescription _focusableQuery =
        new QueryDescription().WithAll<UiTransformComponent, UiFocusableComponent>();
    private readonly List<FocusableEntry> _focusables = new();
    private readonly ForEach _resetButton;
    private readonly ForEach _collectFocusable;
    private readonly ForEach _clearFocus;
    private readonly ForEach _findHoveredButton;
    private ArchWorld? _world;
    private Vector2 _pointerPosition;
    private Entity? _hoveredButton;
    private int _hoveredButtonZOrder;
    private Vector2 _previousPointerPosition;
    private bool _hasPreviousPointer;
    private int _updateInProgress;

    public AudioEventBuffer? AudioEvents { get; set; }

    public UiNavigationSystem()
    {
        _resetButton = ResetButton;
        _collectFocusable = CollectFocusable;
        _clearFocus = ClearFocus;
        _findHoveredButton = FindHoveredButton;
    }

    public void Update(ArchWorld world, InputFrame input)
    {
        ArgumentNullException.ThrowIfNull(world);

        if (Interlocked.CompareExchange(ref _updateInProgress, 1, 0) != 0)
        {
            throw new InvalidOperationException("UI navigation system updates cannot overlap.");
        }

        _world = world;

        try
        {
            world.Query(in _buttonQuery, _resetButton);

            _focusables.Clear();
            world.Query(in _focusableQuery, _collectFocusable);

            var pointerMoved = _hasPreviousPointer
                ? Vector2.DistanceSquared(input.PointerPosition, _previousPointerPosition) > 0.01f
                : input.PointerPosition.LengthSquared() > 0.01f;
            _previousPointerPosition = input.PointerPosition;
            _hasPreviousPointer = true;

            var primaryPressed = (input.PressedActions & GameAction.PrimaryAttack) != 0;
            var primaryHeld = (input.HeldActions & GameAction.PrimaryAttack) != 0;
            var clickEmitted = false;

            var activeFocus = FindCurrentFocus();
            var hovered = FindTopmostHoveredFocusable(input.PointerPosition);
            if (hovered.HasValue && (pointerMoved || primaryPressed))
            {
                activeFocus = hovered.Value;
            }

            var focusBeforeNavigation = activeFocus;
            activeFocus = ApplyDirectionalNavigation(world, activeFocus, input.PressedActions);
            if (activeFocus.HasValue && activeFocus != focusBeforeNavigation)
            {
                // Focus moved to another control (tab/directional switch).
                clickEmitted = true;
            }

            world.Query(in _focusableQuery, _clearFocus);
            if (activeFocus.HasValue && IsEligibleFocusable(world, activeFocus.Value))
            {
                world.Get<UiFocusableComponent>(activeFocus.Value).IsFocused = true;
            }

            if (ApplyPointerButtonState(world, input.PointerPosition, primaryPressed, primaryHeld))
            {
                clickEmitted = true;
            }

            if (activeFocus.HasValue &&
                world.IsAlive(activeFocus.Value) &&
                world.Has<UiButtonComponent>(activeFocus.Value))
            {
                ref var focusedButton = ref world.Get<UiButtonComponent>(activeFocus.Value);
                if (focusedButton.IsEnabled)
                {
                    if ((input.PressedActions & GameAction.UiConfirm) != 0)
                    {
                        focusedButton.WasClicked = true;
                        clickEmitted = true;
                    }

                    if ((input.HeldActions & GameAction.UiConfirm) != 0)
                    {
                        focusedButton.IsPressed = true;
                    }
                }
            }

            if (clickEmitted)
            {
                AudioEvents?.Enqueue(SfxKey.UiClick);
            }
        }
        finally
        {
            _world = null;
            Volatile.Write(ref _updateInProgress, 0);
        }
    }

    private void ResetButton(Entity entity)
    {
        var world = GetActiveWorld();
        ref var button = ref world.Get<UiButtonComponent>(entity);
        button.IsPressed = false;
        button.WasClicked = false;
    }

    private void CollectFocusable(Entity entity)
    {
        var world = GetActiveWorld();
        if (!IsEligibleFocusable(world, entity))
        {
            return;
        }

        var transform = world.Get<UiTransformComponent>(entity);
        var focusable = world.Get<UiFocusableComponent>(entity);
        _focusables.Add(new FocusableEntry(entity, transform.ComputedBounds, transform.ZOrder, focusable.IsFocused));
    }

    private void ClearFocus(Entity entity)
    {
        var world = GetActiveWorld();
        world.Get<UiFocusableComponent>(entity).IsFocused = false;
    }

    private Entity? FindCurrentFocus()
    {
        foreach (var entry in _focusables)
        {
            if (entry.WasFocused)
            {
                return entry.Entity;
            }
        }

        return null;
    }

    private Entity? FindTopmostHoveredFocusable(Vector2 pointerPosition)
    {
        Entity? bestEntity = null;
        var bestZOrder = int.MinValue;

        foreach (var entry in _focusables)
        {
            if (entry.Bounds.Contains(pointerPosition) && entry.ZOrder >= bestZOrder)
            {
                bestZOrder = entry.ZOrder;
                bestEntity = entry.Entity;
            }
        }

        return bestEntity;
    }

    private Entity? ApplyDirectionalNavigation(ArchWorld world, Entity? currentFocus, GameAction pressedActions)
    {
        var moveUp = (pressedActions & GameAction.UiUp) != 0;
        var moveDown = (pressedActions & GameAction.UiDown) != 0;
        var moveLeft = (pressedActions & GameAction.UiLeft) != 0;
        var moveRight = (pressedActions & GameAction.UiRight) != 0;

        if (!moveUp && !moveDown && !moveLeft && !moveRight)
        {
            return currentFocus;
        }

        if (!currentFocus.HasValue || !IsEligibleFocusable(world, currentFocus.Value))
        {
            return _focusables.Count > 0 ? _focusables[0].Entity : null;
        }

        var focusable = world.Get<UiFocusableComponent>(currentFocus.Value);
        Entity next = Entity.Null;

        if (moveUp)
        {
            next = focusable.Up;
        }
        else if (moveDown)
        {
            next = focusable.Down;
        }
        else if (moveLeft)
        {
            next = focusable.Left;
        }
        else if (moveRight)
        {
            next = focusable.Right;
        }

        return next != Entity.Null && IsEligibleFocusable(world, next)
            ? next
            : currentFocus;
    }

    private bool ApplyPointerButtonState(
        ArchWorld world,
        Vector2 pointerPosition,
        bool primaryPressed,
        bool primaryHeld)
    {
        if (!primaryPressed && !primaryHeld)
        {
            return false;
        }

        _pointerPosition = pointerPosition;
        _hoveredButton = null;
        _hoveredButtonZOrder = int.MinValue;
        world.Query(in _buttonQuery, _findHoveredButton);

        if (!_hoveredButton.HasValue)
        {
            return false;
        }

        ref var activeButton = ref world.Get<UiButtonComponent>(_hoveredButton.Value);
        if (primaryPressed)
        {
            activeButton.WasClicked = true;
        }

        if (primaryHeld)
        {
            activeButton.IsPressed = true;
        }

        return primaryPressed && activeButton.IsEnabled;
    }

    private void FindHoveredButton(Entity entity)
    {
        var world = GetActiveWorld();
        var transform = world.Get<UiTransformComponent>(entity);
        var button = world.Get<UiButtonComponent>(entity);
        if (!transform.IsVisible || !button.IsEnabled)
        {
            return;
        }

        if (transform.ComputedBounds.Contains(_pointerPosition) && transform.ZOrder >= _hoveredButtonZOrder)
        {
            _hoveredButtonZOrder = transform.ZOrder;
            _hoveredButton = entity;
        }
    }

    private static bool IsEligibleFocusable(ArchWorld world, Entity entity)
    {
        if (!world.IsAlive(entity) ||
            !world.Has<UiTransformComponent>(entity) ||
            !world.Has<UiFocusableComponent>(entity))
        {
            return false;
        }

        if (!world.Get<UiTransformComponent>(entity).IsVisible)
        {
            return false;
        }

        // Disabled buttons remain focusable for keyboard/gamepad navigation,
        // but click/confirm actions are ignored by callers.
        return true;
    }

    private ArchWorld GetActiveWorld()
    {
        return _world ?? throw new InvalidOperationException("The UI navigation query is not active.");
    }

    private readonly record struct FocusableEntry(Entity Entity, UiBounds Bounds, int ZOrder, bool WasFocused);
}
