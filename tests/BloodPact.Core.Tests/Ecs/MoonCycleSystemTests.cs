using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;

namespace BloodPact.Core.Tests.Ecs;

public sealed class MoonCycleSystemTests
{
    [Fact]
    public void Update_WhenPhaseDurationElapses_CyclesThroughAllFourPhases()
    {
        using var world = new GameplayWorld();
        var moon = world.Entities.Create(new MoonCycleComponent
        {
            Phase = MoonPhase.NewMoon,
            PhaseDurationSeconds = 10f,
            ElapsedInPhaseSeconds = 0f
        });
        var system = new MoonCycleSystem();

        system.Update(world.Entities, elapsedSeconds: 12f);
        Assert.Equal(MoonPhase.Waxing, world.Entities.Get<MoonCycleComponent>(moon).Phase);
        Assert.Equal(2f, world.Entities.Get<MoonCycleComponent>(moon).ElapsedInPhaseSeconds, precision: 5);

        system.Update(world.Entities, elapsedSeconds: 10f);
        Assert.Equal(MoonPhase.BloodMoon, world.Entities.Get<MoonCycleComponent>(moon).Phase);

        system.Update(world.Entities, elapsedSeconds: 10f);
        Assert.Equal(MoonPhase.Waning, world.Entities.Get<MoonCycleComponent>(moon).Phase);

        system.Update(world.Entities, elapsedSeconds: 10f);
        Assert.Equal(MoonPhase.NewMoon, world.Entities.Get<MoonCycleComponent>(moon).Phase);
    }

    [Fact]
    public void GetModifiers_WhenBloodMoonIsActive_BoostsEnemyAndRewardMultipliers()
    {
        var modifiers = MoonCycleSystem.GetModifiers(MoonPhase.BloodMoon);

        Assert.True(modifiers.EnemyDamageMultiplier > 1f);
        Assert.True(modifiers.EnemySpeedMultiplier > 1f);
        Assert.True(modifiers.EnemyAggroMultiplier > 1f);
        Assert.True(modifiers.BloodMagicPotencyMultiplier > 1f);
        Assert.True(modifiers.XpGainMultiplier > 1f);
        Assert.True(modifiers.LootRarityMultiplier > 1f);
    }

    [Fact]
    public void GetActiveModifiers_WhenNoMoonCycleExists_ReturnsNeutralMultipliers()
    {
        using var world = new GameplayWorld();

        var modifiers = MoonCycleSystem.GetActiveModifiers(world.Entities);

        Assert.Equal(1f, modifiers.EnemyDamageMultiplier);
        Assert.Equal(1f, modifiers.EnemySpeedMultiplier);
        Assert.Equal(1f, modifiers.EnemyAggroMultiplier);
        Assert.Equal(1f, modifiers.BloodMagicPotencyMultiplier);
        Assert.Equal(1f, modifiers.XpGainMultiplier);
        Assert.Equal(1f, modifiers.LootRarityMultiplier);
    }

    [Fact]
    public void Update_WhenDurationIsNonPositive_ThrowsInvalidDataException()
    {
        using var world = new GameplayWorld();
        world.Entities.Create(new MoonCycleComponent
        {
            Phase = MoonPhase.NewMoon,
            PhaseDurationSeconds = 0f
        });

        Assert.Throws<InvalidDataException>(
            () => new MoonCycleSystem().Update(world.Entities, elapsedSeconds: 1f));
    }
}
