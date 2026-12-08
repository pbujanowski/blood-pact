namespace BloodPact.Core.Ecs.Components;

public struct MoonCycleComponent
{
    public MoonPhase Phase;
    public float PhaseDurationSeconds;
    public float ElapsedInPhaseSeconds;
}
