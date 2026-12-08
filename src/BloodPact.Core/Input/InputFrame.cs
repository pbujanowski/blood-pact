using System.Numerics;

namespace BloodPact.Core.Input;

public readonly record struct InputFrame(
    Vector2 Movement,
    Vector2 AimDirection,
    Vector2 PointerPosition,
    GameAction HeldActions,
    GameAction PressedActions);
