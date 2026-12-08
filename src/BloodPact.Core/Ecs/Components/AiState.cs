namespace BloodPact.Core.Ecs.Components;

public enum AiState : byte
{
    Idle,
    Patrol,
    Chase,
    Attack,
    Staggered,
    Flee
}
