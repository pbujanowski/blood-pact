using System.Numerics;
using Arch.Core;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;

namespace BloodPact.Core.Tests.Ecs;

public sealed class ProgressionSystemTests
{
    [Fact]
    public void Update_WhenAttributeAllocationIsRequested_SpendsPointAndAppliesModifiers()
    {
        using var world = new GameplayWorld();
        var player = CreatePlayer(world);
        ref var attributes = ref world.Entities.Get<AttributesComponent>(player);
        attributes.UnspentPoints = 1;
        world.Entities.Get<AttributeAllocationRequestComponent>(player).HasRequest = true;
        world.Entities.Get<AttributeAllocationRequestComponent>(player).Attribute = AttributeKind.Vitality;

        new ProgressionSystem().Update(world.Entities);

        var updatedAttributes = world.Entities.Get<AttributesComponent>(player);
        var health = world.Entities.Get<HealthComponent>(player);
        var request = world.Entities.Get<AttributeAllocationRequestComponent>(player);
        Assert.Equal(6, updatedAttributes.Vitality);
        Assert.Equal(0, updatedAttributes.UnspentPoints);
        Assert.False(request.HasRequest);
        Assert.Equal(172f, health.Max);
    }

    [Fact]
    public void Update_WhenNoUnspentPoints_IgnoresAllocationRequest()
    {
        using var world = new GameplayWorld();
        var player = CreatePlayer(world);
        ref var request = ref world.Entities.Get<AttributeAllocationRequestComponent>(player);
        request.HasRequest = true;
        request.Attribute = AttributeKind.Strength;
        var before = world.Entities.Get<AttributesComponent>(player).Strength;

        new ProgressionSystem().Update(world.Entities);

        var attributes = world.Entities.Get<AttributesComponent>(player);
        Assert.Equal(before, attributes.Strength);
        Assert.False(world.Entities.Get<AttributeAllocationRequestComponent>(player).HasRequest);
    }

    [Fact]
    public void Update_WhenUnlockRequestedWithoutPrerequisite_DoesNotUnlockPower()
    {
        using var world = new GameplayWorld();
        var player = CreatePlayer(world);
        ref var powers = ref world.Entities.Get<VampiricPowersComponent>(player);
        powers.AvailableSkillPoints = 2;
        ref var request = ref world.Entities.Get<PowerUnlockRequestComponent>(player);
        request.HasRequest = true;
        request.Power = VampiricPowerFlags.CrimsonNova;

        new ProgressionSystem().Update(world.Entities);

        powers = world.Entities.Get<VampiricPowersComponent>(player);
        Assert.Equal(2, powers.AvailableSkillPoints);
        Assert.Equal(VampiricPowerFlags.None, powers.UnlockedPowers);
    }

    [Fact]
    public void Update_WhenUnlockRequestedWithPrerequisiteAndPoints_UnlocksPowerAndSpendsPoints()
    {
        using var world = new GameplayWorld();
        var player = CreatePlayer(world);
        ref var powers = ref world.Entities.Get<VampiricPowersComponent>(player);
        powers.AvailableSkillPoints = 3;
        powers.UnlockedPowers = VampiricPowerFlags.BloodLance;
        ref var request = ref world.Entities.Get<PowerUnlockRequestComponent>(player);
        request.HasRequest = true;
        request.Power = VampiricPowerFlags.CrimsonNova;

        new ProgressionSystem().Update(world.Entities);

        powers = world.Entities.Get<VampiricPowersComponent>(player);
        Assert.Equal(1, powers.AvailableSkillPoints);
        Assert.True((powers.UnlockedPowers & VampiricPowerFlags.BloodLance) != 0);
        Assert.True((powers.UnlockedPowers & VampiricPowerFlags.CrimsonNova) != 0);
        Assert.False(world.Entities.Get<PowerUnlockRequestComponent>(player).HasRequest);
    }

    [Fact]
    public void Update_WhenAttributesAreHigher_RecomputesDerivedStats()
    {
        using var world = new GameplayWorld();
        var player = CreatePlayer(world);
        ref var attributes = ref world.Entities.Get<AttributesComponent>(player);
        attributes.Strength = 10;
        attributes.Dexterity = 10;
        attributes.Vitality = 10;
        attributes.BloodPotency = 10;
        attributes.Occultism = 10;

        new ProgressionSystem().Update(world.Entities);

        var health = world.Entities.Get<HealthComponent>(player);
        var blood = world.Entities.Get<BloodPoolComponent>(player);
        var melee = world.Entities.Get<MeleeAttackComponent>(player);
        var dash = world.Entities.Get<DashComponent>(player);
        var stats = world.Entities.Get<CombatStatsComponent>(player);

        Assert.Equal(220f, health.Max);
        Assert.Equal(180f, blood.Max);
        Assert.Equal(52.5f, melee.Damage);
        Assert.True(dash.CooldownSeconds < 0.8f);
        Assert.True(stats.CooldownReductionFraction > 0f);
        Assert.True(stats.BloodMagicDamageMultiplier > 1f);
        Assert.True(stats.EffectiveMoveSpeed > 4f);
    }

    private static Entity CreatePlayer(GameplayWorld world)
    {
        return world.Entities.Create(
            new PositionComponent { Value = Vector2.Zero },
            new AttributesComponent
            {
                Strength = 5,
                Dexterity = 4,
                Vitality = 5,
                BloodPotency = 4,
                Occultism = 3,
                UnspentPoints = 0
            },
            new CombatStatsComponent
            {
                BaseMaxHealth = 100f,
                BaseMaxBlood = 100f,
                BaseMeleeDamage = 20f,
                BaseMoveSpeed = 4f,
                BaseDashCooldownSeconds = 0.8f,
                BaseFeedBloodRestored = 35f
            },
            new ExperienceComponent
            {
                Level = 1,
                CurrentXp = 0f,
                XpToNextLevel = ExperienceSystem.CalculateXpToNextLevel(1),
                PendingXp = 0f
            },
            new HealthComponent { Current = 100f, Max = 100f },
            new BloodPoolComponent { Current = 80f, Max = 100f, DecayRate = 1f },
            new MeleeAttackComponent
            {
                Damage = 20f,
                Range = 2.5f,
                HalfAngleRadians = MathF.PI / 4f,
                CooldownSeconds = 0.45f,
                WindupSeconds = 0.08f,
                ActiveSeconds = 0.12f,
                RecoverySeconds = 0.18f
            },
            new DashComponent
            {
                Direction = Vector2.UnitX,
                Speed = 18f,
                DurationSeconds = 0.16f,
                CooldownSeconds = 0.8f,
                InvulnerabilitySeconds = 0.16f
            },
            new FeedComponent
            {
                Range = 2.2f,
                BloodRestored = 35f,
                HealthRestored = 20f,
                InvulnerabilitySeconds = 0.4f,
                RecoverySeconds = 0.35f
            },
            new VampiricPowersComponent
            {
                AvailableSkillPoints = 0,
                UnlockedPowers = VampiricPowerFlags.None
            },
            new AttributeAllocationRequestComponent(),
            new PowerUnlockRequestComponent());
    }
}
