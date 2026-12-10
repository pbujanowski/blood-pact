using BloodPact.Core.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using NumericsVector2 = System.Numerics.Vector2;
using XnaVector2 = Microsoft.Xna.Framework.Vector2;

namespace BloodPact.Client.Input;

public sealed class MonoGameInputService(PlayerIndex playerIndex = PlayerIndex.One) : IInputService
{
    private const int MaxBufferedCharacters = 64;

    private readonly Queue<char> _typedCharacters = new();
    private GameAction _previousActions;
    private int _previousScrollWheelValue;
    private bool _previousBackspaceDown;
    private GameWindow? _window;

    public bool InvertAimY { get; set; }

    public InputFrame Current { get; private set; }

    /// <summary>Subscribes to window text input so the creator can receive typed characters.</summary>
    public void AttachToWindow(GameWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (ReferenceEquals(_window, window))
        {
            return;
        }

        DetachFromWindow();
        _window = window;
        _window.TextInput += OnTextInput;
    }

    public void DetachFromWindow()
    {
        if (_window is null)
        {
            return;
        }

        _window.TextInput -= OnTextInput;
        _window = null;
    }

    private void OnTextInput(object? sender, TextInputEventArgs args)
    {
        if (_typedCharacters.Count >= MaxBufferedCharacters)
        {
            return;
        }

        var character = args.Character;
        if (char.IsControl(character))
        {
            return;
        }

        _typedCharacters.Enqueue(character);
    }

    public void Update()
    {
        var keyboard = Keyboard.GetState();
        var mouse = Mouse.GetState();
        var gamePad = GamePad.GetState(playerIndex, GamePadDeadZone.Circular);

        var movement = new NumericsVector2(
            (keyboard.IsKeyDown(Keys.D) ? 1f : 0f) - (keyboard.IsKeyDown(Keys.A) ? 1f : 0f),
            (keyboard.IsKeyDown(Keys.S) ? 1f : 0f) - (keyboard.IsKeyDown(Keys.W) ? 1f : 0f));

        if (gamePad.IsConnected)
        {
            movement += ToScreenDirection(gamePad.ThumbSticks.Left);
        }

        if (movement.LengthSquared() > 1f)
        {
            movement = NumericsVector2.Normalize(movement);
        }

        var aimYDown = (keyboard.IsKeyDown(Keys.Down) ? 1f : 0f) - (keyboard.IsKeyDown(Keys.Up) ? 1f : 0f);
        if (InvertAimY)
        {
            aimYDown = -aimYDown;
        }

        var aimDirection = new NumericsVector2(
            (keyboard.IsKeyDown(Keys.Right) ? 1f : 0f) - (keyboard.IsKeyDown(Keys.Left) ? 1f : 0f),
            aimYDown);

        if (gamePad.IsConnected)
        {
            var stickAim = ToScreenDirection(gamePad.ThumbSticks.Right);
            if (InvertAimY)
            {
                stickAim.Y = -stickAim.Y;
            }
            aimDirection += stickAim;
        }

        if (aimDirection.LengthSquared() > 1f)
        {
            aimDirection = NumericsVector2.Normalize(aimDirection);
        }

        var heldActions = GetHeldActions(keyboard, mouse, gamePad);
        var pressedActions = heldActions & ~_previousActions;
        var zoomAxis =
            (keyboard.IsKeyDown(Keys.OemPlus) || keyboard.IsKeyDown(Keys.Add) ? 1f : 0f) -
            (keyboard.IsKeyDown(Keys.OemMinus) || keyboard.IsKeyDown(Keys.Subtract) ? 1f : 0f);
        var scrollDelta = mouse.ScrollWheelValue - _previousScrollWheelValue;
        _previousScrollWheelValue = mouse.ScrollWheelValue;
        var zoomSteps = scrollDelta / 120f;

        var backspaceDown = keyboard.IsKeyDown(Keys.Back);
        var backspacePressed = backspaceDown && !_previousBackspaceDown;
        _previousBackspaceDown = backspaceDown;
        char? typedChar = _typedCharacters.Count > 0 ? _typedCharacters.Dequeue() : null;

        Current = new InputFrame(
            movement,
            aimDirection,
            new NumericsVector2(mouse.X, mouse.Y),
            zoomAxis,
            zoomSteps,
            heldActions,
            pressedActions,
            typedChar,
            backspacePressed);
        _previousActions = heldActions;
    }

    private static GameAction GetHeldActions(KeyboardState keyboard, MouseState mouse, GamePadState gamePad)
    {
        var actions = GameAction.None;

        if (keyboard.IsKeyDown(Keys.E) ||
            keyboard.IsKeyDown(Keys.RightControl) ||
            mouse.LeftButton == ButtonState.Pressed ||
            (gamePad.IsConnected && gamePad.IsButtonDown(Buttons.RightTrigger)))
        {
            actions |= GameAction.PrimaryAttack;
        }

        if (keyboard.IsKeyDown(Keys.Q) ||
            keyboard.IsKeyDown(Keys.RightShift) ||
            (gamePad.IsConnected && gamePad.IsButtonDown(Buttons.RightShoulder)))
        {
            actions |= GameAction.VampiricPower;
        }

        if (keyboard.IsKeyDown(Keys.Space) ||
            (gamePad.IsConnected && gamePad.IsButtonDown(Buttons.A)))
        {
            actions |= GameAction.Dash;
        }

        if (keyboard.IsKeyDown(Keys.F) ||
            (gamePad.IsConnected && gamePad.IsButtonDown(Buttons.X)))
        {
            actions |= GameAction.FeedOrInteract;
        }

        if (keyboard.IsKeyDown(Keys.Escape) ||
            (gamePad.IsConnected && gamePad.IsButtonDown(Buttons.Start)))
        {
            actions |= GameAction.Pause;
        }

        if (keyboard.IsKeyDown(Keys.Up) ||
            keyboard.IsKeyDown(Keys.W) ||
            (gamePad.IsConnected &&
             (gamePad.IsButtonDown(Buttons.DPadUp) || gamePad.ThumbSticks.Left.Y > 0.5f)))
        {
            actions |= GameAction.UiUp;
        }

        if (keyboard.IsKeyDown(Keys.Down) ||
            keyboard.IsKeyDown(Keys.S) ||
            (gamePad.IsConnected &&
             (gamePad.IsButtonDown(Buttons.DPadDown) || gamePad.ThumbSticks.Left.Y < -0.5f)))
        {
            actions |= GameAction.UiDown;
        }

        if (keyboard.IsKeyDown(Keys.Left) ||
            keyboard.IsKeyDown(Keys.A) ||
            (gamePad.IsConnected &&
             (gamePad.IsButtonDown(Buttons.DPadLeft) || gamePad.ThumbSticks.Left.X < -0.5f)))
        {
            actions |= GameAction.UiLeft;
        }

        if (keyboard.IsKeyDown(Keys.Right) ||
            keyboard.IsKeyDown(Keys.D) ||
            (gamePad.IsConnected &&
             (gamePad.IsButtonDown(Buttons.DPadRight) || gamePad.ThumbSticks.Left.X > 0.5f)))
        {
            actions |= GameAction.UiRight;
        }

        if (keyboard.IsKeyDown(Keys.Enter) ||
            keyboard.IsKeyDown(Keys.E) ||
            (gamePad.IsConnected && gamePad.IsButtonDown(Buttons.A)))
        {
            actions |= GameAction.UiConfirm;
        }

        if (keyboard.IsKeyDown(Keys.Escape) ||
            (gamePad.IsConnected && gamePad.IsButtonDown(Buttons.B)))
        {
            actions |= GameAction.UiCancel;
        }

        if (keyboard.IsKeyDown(Keys.C) ||
            (gamePad.IsConnected && gamePad.IsButtonDown(Buttons.Back)))
        {
            actions |= GameAction.ToggleCharacterSheet;
        }

        if (keyboard.IsKeyDown(Keys.K) ||
            (gamePad.IsConnected && gamePad.IsButtonDown(Buttons.Y)))
        {
            actions |= GameAction.TogglePowerTree;
        }

        if (keyboard.IsKeyDown(Keys.L) ||
            (gamePad.IsConnected && gamePad.IsButtonDown(Buttons.LeftShoulder)))
        {
            actions |= GameAction.ToggleQuestLog;
        }

        return actions;
    }

    private static NumericsVector2 ToScreenDirection(XnaVector2 stick)
    {
        return new NumericsVector2(stick.X, -stick.Y);
    }
}
