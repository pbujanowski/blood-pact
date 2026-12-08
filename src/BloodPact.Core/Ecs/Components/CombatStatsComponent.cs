namespace BloodPact.Core.Ecs.Components;

public struct CombatStatsComponent
{
    public float BaseMaxHealth;
    public float BaseMaxBlood;
    public float BaseMeleeDamage;
    public float BaseMoveSpeed;
    public float BaseDashCooldownSeconds;
    public float BaseFeedBloodRestored;
    public float EffectiveMoveSpeed;
    public float CooldownReductionFraction;
    public float BloodMagicDamageMultiplier;
}
