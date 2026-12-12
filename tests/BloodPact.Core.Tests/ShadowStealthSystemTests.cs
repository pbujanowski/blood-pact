using System.Numerics;
using Arch.Core;
using BloodPact.Core.Content;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;
using BloodPact.Data;

namespace BloodPact.Core.Tests;

public sealed class ShadowStealthSystemTests
{
    [Fact]
    public void Update_PlayerOutsideLightRadii_EntersShadows()
    {
        using var world = new GameplayWorld();
        var player = CreatePlayer(world, Vector2.Zero);
        CreateLight(world, new Vector2(10f, 0f), radius: 3f);

        new ShadowStealthSystem().Update(world.Entities);

        var stealth = world.Entities.Get<ShadowStealthComponent>(player);
        Assert.True(stealth.IsInShadows);
        Assert.Equal(ShadowStealthSystem.ShadowDamageMultiplier, stealth.StealthDamageMultiplier, precision: 4);
        Assert.Equal(ShadowStealthSystem.ShadowAggroRadiusMultiplier, stealth.AggroRadiusMultiplier, precision: 4);
    }

    [Fact]
    public void Update_PlayerInsideActiveLight_LeavesShadows()
    {
        using var world = new GameplayWorld();
        var player = CreatePlayer(world, new Vector2(1f, 1f));
        CreateLight(world, Vector2.Zero, radius: 3f);

        new ShadowStealthSystem().Update(world.Entities);

        var stealth = world.Entities.Get<ShadowStealthComponent>(player);
        Assert.False(stealth.IsInShadows);
        Assert.Equal(ShadowStealthSystem.LitDamageMultiplier, stealth.StealthDamageMultiplier, precision: 4);
        Assert.Equal(ShadowStealthSystem.LitAggroRadiusMultiplier, stealth.AggroRadiusMultiplier, precision: 4);
    }

    [Fact]
    public void Update_InactiveLight_DoesNotRevealPlayer()
    {
        using var world = new GameplayWorld();
        var player = CreatePlayer(world, Vector2.Zero);
        CreateLight(world, Vector2.Zero, radius: 3f, isActive: false);

        var system = new ShadowStealthSystem();
        system.Update(world.Entities);

        Assert.True(world.Entities.Get<ShadowStealthComponent>(player).IsInShadows);
        Assert.Equal(0, system.ActiveLightCount);
    }

    [Fact]
    public void Update_PlayerInShadows_ShrinksEnemyAggroRadius()
    {
        using var world = new GameplayWorld();
        var player = CreatePlayer(world, new Vector2(6f, 0f));
        var enemy = CreateChaser(world, Vector2.Zero);

        new ShadowStealthSystem().Update(world.Entities);
        new EnemyAiSystem().Update(world.Entities, 0f);

        Assert.True(world.Entities.Get<ShadowStealthComponent>(player).IsInShadows);
        Assert.NotEqual(AiState.Chase, world.Entities.Get<AiStateComponent>(enemy).State);
    }

    [Fact]
    public void Update_PlayerLit_KeepsEnemyAggroRadius()
    {
        using var world = new GameplayWorld();
        var player = CreatePlayer(world, new Vector2(6f, 0f));
        var enemy = CreateChaser(world, Vector2.Zero);
        CreateLight(world, Vector2.Zero, radius: 7f);

        new ShadowStealthSystem().Update(world.Entities);
        new EnemyAiSystem().Update(world.Entities, 0f);

        Assert.False(world.Entities.Get<ShadowStealthComponent>(player).IsInShadows);
        Assert.Equal(AiState.Chase, world.Entities.Get<AiStateComponent>(enemy).State);
    }

    [Fact]
    public void Update_MeleeStrikeFromShadows_AppliesAmbushDamageBonus()
    {
        using var world = new GameplayWorld();
        var stealth = new ShadowStealthComponent
        {
            IsInShadows = true,
            StealthDamageMultiplier = ShadowStealthSystem.ShadowDamageMultiplier,
            AggroRadiusMultiplier = ShadowStealthSystem.ShadowAggroRadiusMultiplier
        };
        CreateStriker(world, Vector2.Zero, stealth);
        var target = CreateTarget(world, new Vector2(1f, 0f));

        new MeleeAttackSystem().Update(world.Entities, 0f);

        var expected = 20f * ShadowStealthSystem.ShadowDamageMultiplier;
        Assert.Equal(expected, world.Entities.Get<PendingDamageComponent>(target).Amount, precision: 4);
    }

    [Fact]
    public void Update_MeleeStrikeWhileLit_DealsBaseDamage()
    {
        using var world = new GameplayWorld();
        var stealth = new ShadowStealthComponent
        {
            IsInShadows = false,
            StealthDamageMultiplier = ShadowStealthSystem.ShadowDamageMultiplier,
            AggroRadiusMultiplier = ShadowStealthSystem.ShadowAggroRadiusMultiplier
        };
        CreateStriker(world, Vector2.Zero, stealth);
        var target = CreateTarget(world, new Vector2(1f, 0f));

        new MeleeAttackSystem().Update(world.Entities, 0f);

        Assert.Equal(20f, world.Entities.Get<PendingDamageComponent>(target).Amount, precision: 4);
    }

    [Fact]
    public void CreateSession_Prologue_AttachesLightsToBraziersAltarsAndWitchHunters()
    {
        var scenario = ScenarioContentStore.LoadPrologueOrFallback();
        var session = ScenarioBootstrapper.CreateSession(scenario);
        try
        {
            var brazierCount = 0;
            var altarCount = 0;
            var hunterCount = 0;
            var query = new QueryDescription().WithAll<PositionComponent, LightSourceComponent>();
            session.World.Entities.Query(
                in query,
                (Entity entity, ref PositionComponent _, ref LightSourceComponent light) =>
                {
                    Assert.True(light.IsActive);
                    Assert.True(light.Radius > 0f);
                    Assert.True(light.Intensity > 0f);

                    if (session.World.Entities.Has<PropComponent>(entity))
                    {
                        var kind = session.World.Entities.Get<PropComponent>(entity).Kind;
                        if (kind == "prop_brazier_lit")
                        {
                            brazierCount++;
                        }
                        else if (kind == "prop_blood_altar")
                        {
                            altarCount++;
                        }
                    }

                    if (session.World.Entities.Has<QuestKillTargetComponent>(entity) &&
                        session.World.Entities.Get<QuestKillTargetComponent>(entity).Archetype is { } archetype &&
                        archetype.Contains("witch_hunter", StringComparison.OrdinalIgnoreCase))
                    {
                        hunterCount++;
                    }
                });

            Assert.True(brazierCount >= 2);
            Assert.True(altarCount >= 1);
            Assert.True(hunterCount >= 1);
            Assert.True(session.World.Entities.Has<ShadowStealthComponent>(session.Player));
        }
        finally
        {
            session.World.Dispose();
        }
    }

    [Fact]
    public void Update_PrologueSpawn_IsLitByCrossroadsBrazier()
    {
        var scenario = ScenarioContentStore.LoadPrologueOrFallback();
        var session = ScenarioBootstrapper.CreateSession(scenario);
        try
        {
            new ShadowStealthSystem().Update(session.World.Entities);

            Assert.False(session.World.Entities.Get<ShadowStealthComponent>(session.Player).IsInShadows);
        }
        finally
        {
            session.World.Dispose();
        }
    }

    private static Entity CreatePlayer(GameplayWorld world, Vector2 position)
    {
        return world.Entities.Create(
            new PositionComponent { Value = position },
            new HealthComponent { Current = 100f, Max = 100f },
            new FactionComponent { Value = Faction.Player },
            new ShadowStealthComponent
            {
                IsInShadows = false,
                StealthDamageMultiplier = ShadowStealthSystem.ShadowDamageMultiplier,
                AggroRadiusMultiplier = ShadowStealthSystem.ShadowAggroRadiusMultiplier
            });
    }

    private static Entity CreateLight(
        GameplayWorld world,
        Vector2 position,
        float radius,
        bool isActive = true)
    {
        return world.Entities.Create(
            new PositionComponent { Value = position },
            new LightSourceComponent
            {
                Radius = radius,
                Intensity = 1f,
                ColorRgba = 0xFFA63BFFu,
                IsActive = isActive
            });
    }

    private static Entity CreateChaser(GameplayWorld world, Vector2 position)
    {
        return world.Entities.Create(
            new PositionComponent { Value = position },
            new VelocityComponent(),
            new HealthComponent { Current = 50f, Max = 50f },
            new FactionComponent { Value = Faction.Enemy },
            new AiStateComponent
            {
                State = AiState.Patrol,
                HomePosition = position,
                PatrolOffset = Vector2.Zero,
                PatrolSpeed = 0f,
                ChaseSpeed = 2f,
                AggroRange = 8f,
                LeashRange = 0f,
                AttackRange = 1.2f,
                PatrolForward = true
            });
    }

    private static Entity CreateStriker(
        GameplayWorld world,
        Vector2 position,
        ShadowStealthComponent stealth)
    {
        return world.Entities.Create(
            new PositionComponent { Value = position },
            new HealthComponent { Current = 100f, Max = 100f },
            new FactionComponent { Value = Faction.Player },
            new MeleeAttackComponent
            {
                Damage = 20f,
                Range = 2f,
                HalfAngleRadians = MathF.PI / 2f,
                CooldownSeconds = 0.5f,
                WindupSeconds = 0f,
                ActiveSeconds = 0.1f,
                RecoverySeconds = 0.2f
            },
            new MeleeAttackRequestComponent { IsRequested = true, Direction = Vector2.UnitX },
            stealth);
    }

    private static Entity CreateTarget(GameplayWorld world, Vector2 position)
    {
        return world.Entities.Create(
            new PositionComponent { Value = position },
            new HealthComponent { Current = 100f, Max = 100f },
            new FactionComponent { Value = Faction.Enemy },
            new PendingDamageComponent());
    }
}
