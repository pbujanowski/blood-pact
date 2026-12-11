namespace BloodPact.Core.Ecs.Components;

public struct AnimationComponent
{
    public AnimationState State;
    public Direction8 Direction;
    public int FrameIndex;
    public float FrameTimer;

    /// <summary>Normalized progress (0.0 - 1.0) through the active state's frame clip.</summary>
    public float FrameProgress;
}
