using System.Numerics;
using Arch.Core;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;

namespace BloodPact.Core.Tests.Ecs;

public sealed class MeleeAttackSystemTests
{
    [Fact]
    public void Update_WhenHostileTargetIsInAttackArc_QueuesDamageAndStartsCooldown()
    {
        using var world = new GameplayWorld();
        CreateCombatEntity(
            world,
            new Vector2(0f, 0f),
            Faction.Player,
            addAttack: true,
            requested: true,
            direction: new Vector2(1f, 0f));
        var enemy = CreateCombatEntity(world, new Vector2(1f, 0f), Faction.Enemy);

        new MeleeAttackSystem().Update(world.Entities, elapsedSeconds: 0f);

        Assert.Equal(12f, world.Entities.Get<PendingDamageComponent>(enemy).Amount);
    }

    [Fact]
    public void Update_WhenFollowedByDamageSystem_AppliesTheStrikeToTargetHealth()
    {
        using var world = new GameplayWorld();
        CreateCombatEntity(
            world,
            Vector2.Zero,
            Faction.Player,
            addAttack: true,
            requested: true,
            direction: new Vector2(1f, 0f));
        var enemy = CreateCombatEntity(world, new Vector2(1f, 0f), Faction.Enemy);

        new MeleeAttackSystem().Update(world.Entities, elapsedSeconds: 0f);
        new DamageSystem().Update(world.Entities);

        Assert.Equal(88f, world.Entities.Get<HealthComponent>(enemy).Current);
        Assert.Equal(0f, world.Entities.Get<PendingDamageComponent>(enemy).Amount);
    }

    [Fact]
    public void Update_WhenWindupExpires_DealsDamageOnceAndAdvancesThroughRecovery()
    {
        using var world = new GameplayWorld();
        var attacker = CreateCombatEntity(
            world,
            Vector2.Zero,
            Faction.Player,
            addAttack: true,
            requested: true,
            direction: Vector2.UnitX,
            windupSeconds: 0.1f);
        var enemy = CreateCombatEntity(world, Vector2.UnitX, Faction.Enemy);
        var system = new MeleeAttackSystem();

        system.Update(world.Entities, elapsedSeconds: 0f);
        Assert.Equal(MeleeAttackPhase.Windup, world.Entities.Get<MeleeAttackComponent>(attacker).Phase);
        Assert.Equal(0f, world.Entities.Get<PendingDamageComponent>(enemy).Amount);

        system.Update(world.Entities, elapsedSeconds: 0.05f);
        Assert.Equal(0f, world.Entities.Get<PendingDamageComponent>(enemy).Amount);

        system.Update(world.Entities, elapsedSeconds: 0.05f);
        Assert.Equal(MeleeAttackPhase.Active, world.Entities.Get<MeleeAttackComponent>(attacker).Phase);
        Assert.Equal(12f, world.Entities.Get<PendingDamageComponent>(enemy).Amount);

        new DamageSystem().Update(world.Entities);
        system.Update(world.Entities, elapsedSeconds: 0.05f);
        Assert.Equal(0f, world.Entities.Get<PendingDamageComponent>(enemy).Amount);
        Assert.Equal(MeleeAttackPhase.Active, world.Entities.Get<MeleeAttackComponent>(attacker).Phase);

        system.Update(world.Entities, elapsedSeconds: 0.05f);
        Assert.Equal(MeleeAttackPhase.Recovery, world.Entities.Get<MeleeAttackComponent>(attacker).Phase);
        system.Update(world.Entities, elapsedSeconds: 0.2f);
        Assert.Equal(MeleeAttackPhase.Idle, world.Entities.Get<MeleeAttackComponent>(attacker).Phase);
    }

    [Fact]
    public void Update_WhenTargetsAreOutsideArcOrNotHostile_LeavesThemUnaffected()
    {
        using var world = new GameplayWorld();
        CreateCombatEntity(
            world,
            Vector2.Zero,
            Faction.Player,
            addAttack: true,
            requested: true,
            direction: new Vector2(1f, 0f));
        var behind = CreateCombatEntity(world, new Vector2(-1f, 0f), Faction.Enemy);
        var ally = CreateCombatEntity(world, new Vector2(1f, 0f), Faction.Player);
        var neutral = CreateCombatEntity(world, new Vector2(1f, 0f), Faction.Neutral);
        var outOfRange = CreateCombatEntity(world, new Vector2(3f, 0f), Faction.Enemy);

        new MeleeAttackSystem().Update(world.Entities, elapsedSeconds: 0f);

        Assert.Equal(0f, world.Entities.Get<PendingDamageComponent>(behind).Amount);
        Assert.Equal(0f, world.Entities.Get<PendingDamageComponent>(ally).Amount);
        Assert.Equal(0f, world.Entities.Get<PendingDamageComponent>(neutral).Amount);
        Assert.Equal(0f, world.Entities.Get<PendingDamageComponent>(outOfRange).Amount);
    }

    [Fact]
    public void Update_WhenAttackIsRequestedDuringCooldown_BuffersItUntilCooldownExpires()
    {
        using var world = new GameplayWorld();
        var attacker = CreateCombatEntity(
            world,
            Vector2.Zero,
            Faction.Player,
            addAttack: true,
            requested: true,
            direction: new Vector2(1f, 0f),
            cooldownRemaining: 1f);
        var enemy = CreateCombatEntity(world, new Vector2(1f, 0f), Faction.Enemy);

        var system = new MeleeAttackSystem();
        system.Update(world.Entities, elapsedSeconds: 0.5f);

        Assert.True(world.Entities.Get<MeleeAttackRequestComponent>(attacker).IsRequested);
        Assert.Equal(0f, world.Entities.Get<PendingDamageComponent>(enemy).Amount);

        system.Update(world.Entities, elapsedSeconds: 0.5f);

        Assert.False(world.Entities.Get<MeleeAttackRequestComponent>(attacker).IsRequested);
        Assert.Equal(12f, world.Entities.Get<PendingDamageComponent>(enemy).Amount);
    }

    [Fact]
    public void Update_WhenRequestedDirectionIsZero_ThrowsInvalidDataException()
    {
        using var world = new GameplayWorld();
        CreateCombatEntity(
            world,
            Vector2.Zero,
            Faction.Player,
            addAttack: true,
            requested: true,
            direction: Vector2.Zero);

        Assert.Throws<InvalidDataException>(
            () => new MeleeAttackSystem().Update(world.Entities, elapsedSeconds: 0f));
    }

    [Fact]
    public void Update_WhenBloodMoonOrBloodFrenzyIsActive_ScalesMeleeDamage()
    {
        using var world = new GameplayWorld();
        world.Entities.Create(new MoonCycleComponent
        {
            Phase = MoonPhase.BloodMoon,
            PhaseDurationSeconds = 30f
        });
        var player = CreateCombatEntity(
            world,
            Vector2.Zero,
            Faction.Player,
            addAttack: true,
            requested: true,
            direction: Vector2.UnitX);
        world.Entities.Add(
            player,
            new BloodFrenzyComponent
            {
                IsActive = true,
                MeleeDamageMultiplier = 1.5f,
                HealthDrainPerSecond = 2f,
                MinimumHealth = 1f
            });
        var enemy = CreateCombatEntity(
            world,
            Vector2.UnitX,
            Faction.Enemy,
            addAttack: true,
            requested: true,
            direction: -Vector2.UnitX);

        new MeleeAttackSystem().Update(world.Entities, elapsedSeconds: 0f);

        Assert.Equal(18f, world.Entities.Get<PendingDamageComponent>(enemy).Amount, precision: 5);
        Assert.Equal(
            12f * MoonCycleSystem.GetModifiers(MoonPhase.BloodMoon).EnemyDamageMultiplier,
            world.Entities.Get<PendingDamageComponent>(player).Amount,
            precision: 5);
    }

    private static Entity CreateCombatEntity(
        GameplayWorld world,
        Vector2 position,
        Faction faction,
        bool addAttack = false,
        bool requested = false,
        Vector2 direction = default,
        float cooldownRemaining = 0f,
        float windupSeconds = 0f)
    {
        var entity = world.Entities.Create(
            new PositionComponent { Value = position },
            new HealthComponent { Current = 100f, Max = 100f },
            new FactionComponent { Value = faction },
            new PendingDamageComponent());

        if (addAttack)
        {
            world.Entities.Add(
                entity,
                new MeleeAttackComponent
                {
                    Damage = 12f,
                    Range = 2f,
                    HalfAngleRadians = MathF.PI / 4f,
                    CooldownSeconds = 1f,
                    CooldownRemaining = cooldownRemaining,
                    WindupSeconds = windupSeconds,
                    ActiveSeconds = 0.1f,
                    RecoverySeconds = 0.2f
                });
            world.Entities.Add(
                entity,
                new MeleeAttackRequestComponent { IsRequested = requested, Direction = direction });
        }

        return entity;
    }
}
