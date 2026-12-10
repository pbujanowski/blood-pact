using System.Numerics;

namespace BloodPact.Core.Input;

public readonly record struct InputFrame(
    Vector2 Movement,
    Vector2 AimDirection,
    Vector2 PointerPosition,
    float ZoomAxis,
    float ZoomSteps,
    GameAction HeldActions,
    GameAction PressedActions,
    char? TypedChar = null,
    bool BackspacePressed = false);
