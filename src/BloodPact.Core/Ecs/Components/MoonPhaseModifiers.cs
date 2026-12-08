namespace BloodPact.Core.Ecs.Components;

public readonly record struct MoonPhaseModifiers(
    float EnemyDamageMultiplier,
    float EnemySpeedMultiplier,
    float EnemyAggroMultiplier,
    float BloodMagicPotencyMultiplier,
    float XpGainMultiplier,
    float LootRarityMultiplier);
