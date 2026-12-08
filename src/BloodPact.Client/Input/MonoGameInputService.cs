using BloodPact.Core.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using NumericsVector2 = System.Numerics.Vector2;
using XnaVector2 = Microsoft.Xna.Framework.Vector2;

namespace BloodPact.Client.Input;

public sealed class MonoGameInputService(PlayerIndex playerIndex = PlayerIndex.One) : IInputService
{
    private GameAction _previousActions;
    private int _previousScrollWheelValue;
    private bool _hasReadMouseWheel;

    public InputFrame Current { get; private set; }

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

        var heldActions = GetHeldActions(keyboard, mouse, gamePad);
        var pressedActions = heldActions & ~_previousActions;
        var aimDirection = gamePad.IsConnected
            ? ToScreenDirection(gamePad.ThumbSticks.Right)
            : NumericsVector2.Zero;
        var zoomAxis =
            (keyboard.IsKeyDown(Keys.OemPlus) || keyboard.IsKeyDown(Keys.Add) ? 1f : 0f) -
            (keyboard.IsKeyDown(Keys.OemMinus) || keyboard.IsKeyDown(Keys.Subtract) ? 1f : 0f);
        var zoomSteps = _hasReadMouseWheel
            ? (mouse.ScrollWheelValue - _previousScrollWheelValue) / 120f
            : 0f;

        Current = new InputFrame(
            movement,
            aimDirection,
            new NumericsVector2(mouse.X, mouse.Y),
            zoomAxis,
            zoomSteps,
            heldActions,
            pressedActions);
        _previousActions = heldActions;
        _previousScrollWheelValue = mouse.ScrollWheelValue;
        _hasReadMouseWheel = true;
    }

    private static GameAction GetHeldActions(KeyboardState keyboard, MouseState mouse, GamePadState gamePad)
    {
        var actions = GameAction.None;

        if (mouse.LeftButton == ButtonState.Pressed ||
            (gamePad.IsConnected && gamePad.IsButtonDown(Buttons.RightTrigger)))
        {
            actions |= GameAction.PrimaryAttack;
        }

        if (mouse.RightButton == ButtonState.Pressed ||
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
            (gamePad.IsConnected &&
             (gamePad.IsButtonDown(Buttons.DPadUp) || gamePad.ThumbSticks.Left.Y > 0.5f)))
        {
            actions |= GameAction.UiUp;
        }

        if (keyboard.IsKeyDown(Keys.Down) ||
            (gamePad.IsConnected &&
             (gamePad.IsButtonDown(Buttons.DPadDown) || gamePad.ThumbSticks.Left.Y < -0.5f)))
        {
            actions |= GameAction.UiDown;
        }

        if (keyboard.IsKeyDown(Keys.Left) ||
            (gamePad.IsConnected &&
             (gamePad.IsButtonDown(Buttons.DPadLeft) || gamePad.ThumbSticks.Left.X < -0.5f)))
        {
            actions |= GameAction.UiLeft;
        }

        if (keyboard.IsKeyDown(Keys.Right) ||
            (gamePad.IsConnected &&
             (gamePad.IsButtonDown(Buttons.DPadRight) || gamePad.ThumbSticks.Left.X > 0.5f)))
        {
            actions |= GameAction.UiRight;
        }

        if (keyboard.IsKeyDown(Keys.Enter) ||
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

        if (keyboard.IsKeyDown(Keys.K))
        {
            actions |= GameAction.TogglePowerTree;
        }

        if (keyboard.IsKeyDown(Keys.J))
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
