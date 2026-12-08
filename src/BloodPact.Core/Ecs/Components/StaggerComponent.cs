namespace BloodPact.Core.Ecs.Components;

public struct StaggerComponent
{
    public float HealthThresholdFraction;
    public float DurationSeconds;
    public float RemainingSeconds;
    public bool HasTriggered;
}
