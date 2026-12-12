using System.Numerics;
using Arch.Core;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;
using BloodPact.Core.Input;

namespace BloodPact.Core.Tests;

public sealed class VampiricPowerSystemTests
{
    [Fact]
    public void VampiricPowerSystem_BloodLanceCast_SpendsBloodAndStartsCooldown()
    {
        using var world = new GameplayWorld();
        var caster = CreateCaster(world, VampiricPowerId.BloodLance, blood: 80f, bloodCost: 20f);
        var system = new VampiricPowerSystem();

        system.Update(world.Entities, 0f, CastInput(Vector2.UnitX));

        var bloodPool = world.Entities.Get<BloodPoolComponent>(caster);
        var equipped = world.Entities.Get<EquippedPowerComponent>(caster);
        Assert.Equal(60f, bloodPool.Current, precision: 4);
        Assert.Equal(6f, equipped.CooldownRemaining, precision: 4);
        Assert.Equal(1, CountProjectiles(world));
    }

    [Fact]
    public void VampiricPowerSystem_RequestDuringCooldown_DoesNotCastOrSpendBlood()
    {
        using var world = new GameplayWorld();
        var caster = CreateCaster(world, VampiricPowerId.BloodLance, blood: 80f, bloodCost: 20f);
        world.Entities.Get<EquippedPowerComponent>(caster).CooldownRemaining = 2f;
        var system = new VampiricPowerSystem();

        system.Update(world.Entities, 0.5f, CastInput(Vector2.UnitX));

        var bloodPool = world.Entities.Get<BloodPoolComponent>(caster);
        var equipped = world.Entities.Get<EquippedPowerComponent>(caster);
        Assert.Equal(80f, bloodPool.Current, precision: 4);
        Assert.Equal(1.5f, equipped.CooldownRemaining, precision: 4);
        Assert.Equal(0, CountProjectiles(world));
    }

    [Fact]
    public void VampiricPowerSystem_WithoutEnoughBlood_DoesNotCast()
    {
        using var world = new GameplayWorld();
        var caster = CreateCaster(world, VampiricPowerId.BloodLance, blood: 5f, bloodCost: 20f);
        var system = new VampiricPowerSystem();

        system.Update(world.Entities, 0f, CastInput(Vector2.UnitX));

        var bloodPool = world.Entities.Get<BloodPoolComponent>(caster);
        var equipped = world.Entities.Get<EquippedPowerComponent>(caster);
        Assert.Equal(5f, bloodPool.Current, precision: 4);
        Assert.Equal(0f, equipped.CooldownRemaining);
        Assert.Equal(0, CountProjectiles(world));
    }

    [Fact]
    public void VampiricPowerSystem_BloodLanceCast_EmitsPowerCastEventAndSfx()
    {
        using var world = new GameplayWorld();
        CreateCaster(world, VampiricPowerId.BloodLance, blood: 80f, bloodCost: 20f);
        var system = new VampiricPowerSystem
        {
            AudioEvents = world.AudioEvents,
            GameplayEvents = world.GameplayEvents
        };

        system.Update(world.Entities, 0f, CastInput(Vector2.UnitY));

        Assert.True(world.AudioEvents.TryDequeue(out var sfx));
        Assert.Equal(BloodPact.Core.Audio.SfxKey.CrimsonLance, sfx);
        Assert.True(world.GameplayEvents.TryDequeue(out var eventType, out _, out var magnitude, out _));
        Assert.Equal(BloodPact.Core.Events.GameplayEventType.PowerCast, eventType);
        Assert.Equal(28f, magnitude, precision: 4);
    }

    [Fact]
    public void ProjectileSystem_BloodLanceThroughTwoEnemies_PiercesBothAndHealsCaster()
    {
        using var world = new GameplayWorld();
        var caster = CreateCaster(world, VampiricPowerId.BloodLance, blood: 80f, bloodCost: 20f);
        world.Entities.Get<HealthComponent>(caster).Current = 50f;
        var first = CreateEnemy(world, new Vector2(3f, 0f), radius: 0.35f);
        var second = CreateEnemy(world, new Vector2(5f, 0f), radius: 0.35f);
        var untouched = CreateEnemy(world, new Vector2(7f, 0f), radius: 0.35f);

        new VampiricPowerSystem().Update(world.Entities, 0f, CastInput(Vector2.UnitX));

        var projectileSystem = new ProjectileSystem();
        for (var frame = 0; frame < 40; frame++)
        {
            projectileSystem.Update(world.Entities, 1f / 60f);
        }

        const float expectedDamage = 28f;
        Assert.Equal(expectedDamage, world.Entities.Get<PendingDamageComponent>(first).Amount, precision: 4);
        Assert.Equal(expectedDamage, world.Entities.Get<PendingDamageComponent>(second).Amount, precision: 4);
        Assert.Equal(0f, world.Entities.Get<PendingDamageComponent>(untouched).Amount);

        // 25% of 56 total damage returned to the caster.
        Assert.Equal(64f, world.Entities.Get<HealthComponent>(caster).Current, precision: 4);
        Assert.Equal(0, CountProjectiles(world));
    }

    [Fact]
    public void ProjectileSystem_ExpiredProjectile_IsDestroyed()
    {
        using var world = new GameplayWorld();
        var caster = CreateCaster(world, VampiricPowerId.BloodLance, blood: 80f, bloodCost: 20f);
        new VampiricPowerSystem().Update(world.Entities, 0f, CastInput(Vector2.UnitX));

        new ProjectileSystem().Update(world.Entities, 5f);

        Assert.Equal(0, CountProjectiles(world));
        Assert.True(world.Entities.IsAlive(caster));
    }

    [Fact]
    public void VampiricPowerSystem_ShadowStep_TeleportsBehindNearestEnemyAndStuns()
    {
        using var world = new GameplayWorld();
        var caster = CreateCaster(world, VampiricPowerId.ShadowStep, blood: 80f, bloodCost: 20f);
        var near = CreateEnemy(world, new Vector2(3f, 0.2f), radius: 0.35f);
        CreateEnemy(world, new Vector2(5f, 0f), radius: 0.35f);

        new VampiricPowerSystem().Update(world.Entities, 0f, CastInput(Vector2.UnitX));

        var casterPosition = world.Entities.Get<PositionComponent>(caster).Value;
        Assert.Equal(3.75f, casterPosition.X, precision: 4);
        Assert.Equal(0.2f, casterPosition.Y, precision: 4);

        var effects = world.Entities.Get<StatusEffectsComponent>(near);
        Assert.True(StatusEffectSystem.IsActive(effects, StatusEffectType.Stunned));
        Assert.Equal(
            1.2f,
            effects.Slot0.RemainingDuration,
            precision: 4);

        Assert.Equal(
            0.4f,
            world.Entities.Get<InvulnerabilityComponent>(caster).RemainingSeconds,
            precision: 4);
        Assert.Equal(60f, world.Entities.Get<BloodPoolComponent>(caster).Current, precision: 4);
    }

    [Fact]
    public void VampiricPowerSystem_ShadowStepWithoutTarget_DoesNotSpendBlood()
    {
        using var world = new GameplayWorld();
        var caster = CreateCaster(world, VampiricPowerId.ShadowStep, blood: 80f, bloodCost: 20f);
        CreateEnemy(world, new Vector2(-3f, 0f), radius: 0.35f);

        new VampiricPowerSystem().Update(world.Entities, 0f, CastInput(Vector2.UnitX));

        Assert.Equal(80f, world.Entities.Get<BloodPoolComponent>(caster).Current, precision: 4);
        Assert.Equal(0f, world.Entities.Get<EquippedPowerComponent>(caster).CooldownRemaining);
        Assert.Equal(Vector2.Zero, world.Entities.Get<PositionComponent>(caster).Value);
    }

    [Fact]
    public void VampiricPowerSystem_BeastHowl_FearsEnemiesInRadiusAndBoostsAttackSpeed()
    {
        using var world = new GameplayWorld();
        var caster = CreateCaster(world, VampiricPowerId.BeastHowl, blood: 80f, bloodCost: 20f);
        var inside = CreateEnemy(world, new Vector2(3f, 0f), radius: 0.35f);
        var outside = CreateEnemy(world, new Vector2(9f, 0f), radius: 0.35f);

        new VampiricPowerSystem().Update(world.Entities, 0f, CastInput(Vector2.UnitX));

        var insideEffects = world.Entities.Get<StatusEffectsComponent>(inside);
        Assert.True(StatusEffectSystem.IsActive(insideEffects, StatusEffectType.Fear));
        Assert.Equal(3f, insideEffects.Slot0.RemainingDuration, precision: 4);
        Assert.False(world.Entities.Has<StatusEffectsComponent>(outside));

        var casterEffects = world.Entities.Get<StatusEffectsComponent>(caster);
        Assert.True(StatusEffectSystem.IsActive(casterEffects, StatusEffectType.AttackSpeedBoost));
        Assert.Equal(0.35f, casterEffects.Slot0.Magnitude, precision: 4);
        Assert.Equal(4f, casterEffects.Slot0.RemainingDuration, precision: 4);
        Assert.Equal(60f, world.Entities.Get<BloodPoolComponent>(caster).Current, precision: 4);
    }

    [Fact]
    public void VampiricPowerSystem_UpdateTwiceInARow_TicksCooldownDown()
    {
        using var world = new GameplayWorld();
        var caster = CreateCaster(world, VampiricPowerId.BloodLance, blood: 80f, bloodCost: 20f);
        var system = new VampiricPowerSystem();
        system.Update(world.Entities, 0f, CastInput(Vector2.UnitX));

        system.Update(world.Entities, 1.5f, IdleInput());

        Assert.Equal(4.5f, world.Entities.Get<EquippedPowerComponent>(caster).CooldownRemaining, precision: 4);
    }

    [Fact]
    public void VampiricPowerSystem_ZeroAim_FallsBackToMovementDirection()
    {
        using var world = new GameplayWorld();
        CreateCaster(world, VampiricPowerId.BloodLance, blood: 80f, bloodCost: 20f);
        var system = new VampiricPowerSystem();

        system.Update(world.Entities, 0f, CastInput(Vector2.Zero, movement: Vector2.UnitY));

        Assert.True(TryGetProjectileDirection(world, out var direction));
        Assert.Equal(0f, direction.X, precision: 4);
        Assert.Equal(1f, direction.Y, precision: 4);
    }

    [Fact]
    public void VampiricPowerSystem_ZeroAimAndNoMovement_FallsBackToCasterFacing()
    {
        using var world = new GameplayWorld();
        var caster = CreateCaster(world, VampiricPowerId.BloodLance, blood: 80f, bloodCost: 20f);
        world.Entities.Add(caster, new AnimationComponent { Direction = Direction8.North });
        var system = new VampiricPowerSystem();

        system.Update(world.Entities, 0f, CastInput(Vector2.Zero));

        Assert.True(TryGetProjectileDirection(world, out var direction));
        Assert.Equal(0f, direction.X, precision: 4);
        Assert.Equal(-1f, direction.Y, precision: 4);
    }

    private static InputFrame CastInput(Vector2 aim, Vector2? movement = null)
    {
        return new InputFrame(
            movement ?? Vector2.Zero,
            aim,
            Vector2.Zero,
            0f,
            0f,
            GameAction.None,
            GameAction.VampiricPower);
    }

    private static InputFrame IdleInput()
    {
        return new InputFrame(
            Vector2.Zero,
            Vector2.UnitX,
            Vector2.Zero,
            0f,
            0f,
            GameAction.None,
            GameAction.None);
    }

    private static Entity CreateCaster(
        GameplayWorld world,
        VampiricPowerId power,
        float blood,
        float bloodCost)
    {
        return world.Entities.Create(
            new PositionComponent(),
            new HealthComponent { Current = 100f, Max = 100f },
            new PendingDamageComponent(),
            new FactionComponent { Value = Faction.Player },
            new CircleColliderComponent { Radius = 0.35f },
            new AttributesComponent { BloodPotency = 2, Occultism = 0 },
            new BloodPoolComponent { Current = blood, Max = 100f, DecayRate = 0f },
            new EquippedPowerComponent
            {
                ActivePower = power,
                CooldownRemaining = 0f,
                BaseCooldown = 6f,
                BloodCost = bloodCost
            },
            new StatusEffectsComponent(),
            new InvulnerabilityComponent());
    }

    private static Entity CreateEnemy(GameplayWorld world, Vector2 position, float radius)
    {
        return world.Entities.Create(
            new PositionComponent { Value = position },
            new HealthComponent { Current = 100f, Max = 100f },
            new PendingDamageComponent(),
            new FactionComponent { Value = Faction.Enemy },
            new CircleColliderComponent { Radius = radius });
    }

    private static int CountProjectiles(GameplayWorld world)
    {
        var count = 0;
        var query = new QueryDescription().WithAll<ProjectileComponent>();
        world.Entities.Query(in query, (Entity _) => count++);
        return count;
    }

    private static bool TryGetProjectileDirection(GameplayWorld world, out Vector2 direction)
    {
        var found = false;
        var captured = Vector2.Zero;
        var query = new QueryDescription().WithAll<ProjectileComponent>();
        world.Entities.Query(in query, (Entity entity) =>
        {
            if (found)
            {
                return;
            }

            captured = world.Entities.Get<ProjectileComponent>(entity).Direction;
            found = true;
        });

        direction = captured;
        return found;
    }
}
