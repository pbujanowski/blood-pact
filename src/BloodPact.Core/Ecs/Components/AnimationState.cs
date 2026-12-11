namespace BloodPact.Core.Ecs.Components;

public enum AnimationState : byte
{
    Idle,
    Walk,
    AttackWindup,
    AttackStrike,
    AttackRecovery,
    MistDash,
    FeedBite,
    Hurt
}
