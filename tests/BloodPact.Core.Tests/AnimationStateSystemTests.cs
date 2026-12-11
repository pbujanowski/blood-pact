using System.Numerics;
using Arch.Core;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;

namespace BloodPact.Core.Tests.Ecs;

public sealed class AnimationStateSystemTests
{
    [Fact]
    public void Update_WhenEntityStartsMoving_TransitionsFromIdleToWalk()
    {
        using var world = new GameplayWorld();
        var entity = world.Entities.Create(
            new VelocityComponent { Value = Vector2.UnitX },
            new AnimationComponent { State = AnimationState.Idle, Direction = Direction8.South });

        new AnimationStateSystem().Update(world.Entities, elapsedSeconds: 0.016f);

        var animation = world.Entities.Get<AnimationComponent>(entity);
        Assert.Equal(AnimationState.Walk, animation.State);
        Assert.Equal(Direction8.East, animation.Direction);
    }

    [Fact]
    public void Update_WhenEntityStopsMoving_TransitionsFromWalkToIdle()
    {
        using var world = new GameplayWorld();
        var entity = world.Entities.Create(
            new VelocityComponent(),
            new AnimationComponent { State = AnimationState.Walk, Direction = Direction8.NorthWest });

        new AnimationStateSystem().Update(world.Entities, elapsedSeconds: 0.016f);

        var animation = world.Entities.Get<AnimationComponent>(entity);
        Assert.Equal(AnimationState.Idle, animation.State);
        Assert.Equal(Direction8.NorthWest, animation.Direction);
    }

    [Theory]
    [InlineData(MeleeAttackPhase.Windup, AnimationState.AttackWindup, 0.5f)]
    [InlineData(MeleeAttackPhase.Active, AnimationState.AttackStrike, 0.75f)]
    [InlineData(MeleeAttackPhase.Recovery, AnimationState.AttackRecovery, 0.75f)]
    public void Update_WhenMeleeAttackPhaseIsActive_SelectsMatchingAttackState(
        MeleeAttackPhase phase,
        AnimationState expectedState,
        float expectedProgress)
    {
        using var world = new GameplayWorld();
        var entity = CreateAttacker(world, phase, phaseRemainingSeconds: 0.05f);

        new AnimationStateSystem().Update(world.Entities, elapsedSeconds: 0.016f);

        var animation = world.Entities.Get<AnimationComponent>(entity);
        Assert.Equal(expectedState, animation.State);
        Assert.Equal(Direction8.East, animation.Direction);
        Assert.Equal(expectedProgress, animation.FrameProgress, precision: 3);
    }

    [Fact]
    public void Update_WhenAttackAdvancesThroughPhases_SyncsStrikeFrameToActiveHitbox()
    {
        using var world = new GameplayWorld();
        var attacker = CreateAttacker(world, MeleeAttackPhase.Windup, phaseRemainingSeconds: 0.1f);
        var enemy = world.Entities.Create(
            new PositionComponent { Value = Vector2.UnitX },
            new HealthComponent { Current = 100f, Max = 100f },
            new FactionComponent { Value = Faction.Enemy },
            new PendingDamageComponent(),
            new AnimationComponent { State = AnimationState.Idle, Direction = Direction8.West });
        var system = new AnimationStateSystem();

        system.Update(world.Entities, elapsedSeconds: 0.016f);
        Assert.Equal(AnimationState.AttackWindup, world.Entities.Get<AnimationComponent>(attacker).State);

        var attack = world.Entities.Get<MeleeAttackComponent>(attacker);
        attack.Phase = MeleeAttackPhase.Active;
        attack.PhaseRemainingSeconds = attack.ActiveSeconds * 0.25f;
        world.Entities.Set(attacker, attack);

        system.Update(world.Entities, elapsedSeconds: 0.016f);
        var strike = world.Entities.Get<AnimationComponent>(attacker);
        Assert.Equal(AnimationState.AttackStrike, strike.State);
        Assert.Equal(0.75f, strike.FrameProgress, precision: 3);
        Assert.Equal(1, strike.FrameIndex);
        Assert.Equal(AnimationState.Idle, world.Entities.Get<AnimationComponent>(enemy).State);

        attack.Phase = MeleeAttackPhase.Recovery;
        attack.PhaseRemainingSeconds = attack.RecoverySeconds;
        world.Entities.Set(attacker, attack);

        system.Update(world.Entities, elapsedSeconds: 0.016f);
        Assert.Equal(AnimationState.AttackRecovery, world.Entities.Get<AnimationComponent>(attacker).State);
    }

    [Fact]
    public void Update_WhenDashingDuringAttack_PrioritizesMistDash()
    {
        using var world = new GameplayWorld();
        var entity = CreateAttacker(world, MeleeAttackPhase.Windup, phaseRemainingSeconds: 0.1f);
        world.Entities.Add(entity, new DashComponent
        {
            Direction = Vector2.UnitY,
            Speed = 20f,
            DurationSeconds = 0.2f,
            CooldownSeconds = 1f,
            InvulnerabilitySeconds = 0.2f,
            RemainingSeconds = 0.1f
        });

        new AnimationStateSystem().Update(world.Entities, elapsedSeconds: 0.016f);

        var animation = world.Entities.Get<AnimationComponent>(entity);
        Assert.Equal(AnimationState.MistDash, animation.State);
        Assert.Equal(Direction8.South, animation.Direction);
        Assert.Equal(0.5f, animation.FrameProgress, precision: 3);
    }

    [Fact]
    public void Update_WhenPendingDamageIsQueued_SelectsHurtReaction()
    {
        using var world = new GameplayWorld();
        var entity = world.Entities.Create(
            new VelocityComponent { Value = Vector2.UnitX },
            new AnimationComponent { State = AnimationState.Walk, Direction = Direction8.East },
            new PendingDamageComponent { Amount = 12f });

        new AnimationStateSystem().Update(world.Entities, elapsedSeconds: 0.016f);

        var animation = world.Entities.Get<AnimationComponent>(entity);
        Assert.Equal(AnimationState.Hurt, animation.State);
        Assert.Equal(1f, animation.FrameProgress);
    }

    [Fact]
    public void Update_WhenStaggerIsActive_SelectsHurtReactionWithStaggerProgress()
    {
        using var world = new GameplayWorld();
        var entity = world.Entities.Create(
            new VelocityComponent(),
            new AnimationComponent { State = AnimationState.Idle, Direction = Direction8.West },
            new StaggerComponent { HealthThresholdFraction = 0.3f, DurationSeconds = 0.4f, RemainingSeconds = 0.1f });

        new AnimationStateSystem().Update(world.Entities, elapsedSeconds: 0.016f);

        var animation = world.Entities.Get<AnimationComponent>(entity);
        Assert.Equal(AnimationState.Hurt, animation.State);
        Assert.Equal(0.75f, animation.FrameProgress, precision: 3);
    }

    [Fact]
    public void Update_WhenFeedRecoveryIsRunning_SelectsFeedBiteState()
    {
        using var world = new GameplayWorld();
        var entity = world.Entities.Create(
            new VelocityComponent(),
            new AnimationComponent { State = AnimationState.Idle, Direction = Direction8.South },
            new FeedComponent
            {
                Range = 1f,
                BloodRestored = 20f,
                HealthRestored = 10f,
                InvulnerabilitySeconds = 0.5f,
                RecoverySeconds = 0.6f,
                RecoveryRemainingSeconds = 0.3f
            });

        new AnimationStateSystem().Update(world.Entities, elapsedSeconds: 0.016f);

        var animation = world.Entities.Get<AnimationComponent>(entity);
        Assert.Equal(AnimationState.FeedBite, animation.State);
        Assert.Equal(0.5f, animation.FrameProgress, precision: 3);
    }

    [Fact]
    public void Update_WhenCalledTwiceInSequence_KeepsFrameProgressClamped()
    {
        using var world = new GameplayWorld();
        var entity = CreateAttacker(world, MeleeAttackPhase.Active, phaseRemainingSeconds: 0f);
        var system = new AnimationStateSystem();

        system.Update(world.Entities, elapsedSeconds: 0.016f);
        system.Update(world.Entities, elapsedSeconds: 0.016f);

        var animation = world.Entities.Get<AnimationComponent>(entity);
        Assert.InRange(animation.FrameProgress, 0f, 1f);
        Assert.Equal(AnimationState.AttackStrike, animation.State);
    }

    private static Entity CreateAttacker(
        GameplayWorld world,
        MeleeAttackPhase phase,
        float phaseRemainingSeconds)
    {
        return world.Entities.Create(
            new VelocityComponent(),
            new AnimationComponent { State = AnimationState.Idle, Direction = Direction8.South },
            new AnimationClipComponent { IdleFrameCount = 1, WalkFrameCount = 4, FrameDuration = 0.1f },
            new MeleeAttackComponent
            {
                Damage = 20f,
                Range = 2.5f,
                HalfAngleRadians = MathF.PI / 4f,
                CooldownSeconds = 0.5f,
                WindupSeconds = 0.1f,
                ActiveSeconds = 0.2f,
                RecoverySeconds = 0.2f,
                PhaseRemainingSeconds = phaseRemainingSeconds,
                ActiveDirection = Vector2.UnitX,
                Phase = phase
            });
    }
}
