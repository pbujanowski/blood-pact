namespace BloodPact.Core.Ecs.Components;

public struct AnimationComponent
{
    public AnimationState State;
    public Direction8 Direction;
    public int FrameIndex;
    public float FrameTimer;
}
