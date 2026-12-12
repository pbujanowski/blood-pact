namespace BloodPact.Core.Ecs.Components;

/// <summary>
/// Regional masquerade suspicion tracked for a vampiric actor.
/// <see cref="Current"/> ranges from 0 (invisible) to 100 (openly hunted).
/// </summary>
public struct SuspicionComponent
{
    public float Current;
    public float DecayRatePerSecond;
    public float HunterSpawnCooldown;
    public int AlertTier;
}

/// <summary>Marks an elite witch hunter patrol spawned by the masquerade system.</summary>
public struct AmbushHunterComponent
{
    public bool IsElite;
}
