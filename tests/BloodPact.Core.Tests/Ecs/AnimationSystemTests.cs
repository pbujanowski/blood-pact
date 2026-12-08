using System.Numerics;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;
using Arch.Core;

namespace BloodPact.Core.Tests.Ecs;

public sealed class AnimationSystemTests
{
    [Theory]
    [InlineData(1f, -1f, Direction8.East)]
    [InlineData(1f, 0f, Direction8.SouthEast)]
    [InlineData(1f, 1f, Direction8.South)]
    [InlineData(0f, 1f, Direction8.SouthWest)]
    [InlineData(-1f, 1f, Direction8.West)]
    [InlineData(-1f, 0f, Direction8.NorthWest)]
    [InlineData(-1f, -1f, Direction8.North)]
    [InlineData(0f, -1f, Direction8.NorthEast)]
    public void Update_WhenVelocityPointsInOneOfEightDirections_SelectsMatchingScreenFacing(
        float velocityX,
        float velocityY,
        Direction8 expectedDirection)
    {
        using var world = new GameplayWorld();
        var entity = CreateAnimatedEntity(
            world,
            new Vector2(velocityX, velocityY),
            new AnimationComponent { State = AnimationState.Idle, Direction = Direction8.South });

        new AnimationSystem().Update(world.Entities, elapsedSeconds: 0f);

        var animation = world.Entities.Get<AnimationComponent>(entity);
        Assert.Equal(AnimationState.Walk, animation.State);
        Assert.Equal(expectedDirection, animation.Direction);
    }

    [Fact]
    public void Update_WhenVelocityIsZero_SetsIdleAndKeepsLastFacing()
    {
        using var world = new GameplayWorld();
        var entity = CreateAnimatedEntity(
            world,
            Vector2.Zero,
            new AnimationComponent { State = AnimationState.Walk, Direction = Direction8.NorthWest });

        new AnimationSystem().Update(world.Entities, elapsedSeconds: 0f);

        var animation = world.Entities.Get<AnimationComponent>(entity);
        Assert.Equal(AnimationState.Idle, animation.State);
        Assert.Equal(Direction8.NorthWest, animation.Direction);
        Assert.Equal(0, animation.FrameIndex);
    }

    [Fact]
    public void Update_WhenWalkingAdvancesFramesAndWraps()
    {
        using var world = new GameplayWorld();
        var entity = CreateAnimatedEntity(
            world,
            new Vector2(1f, 0f),
            new AnimationComponent { State = AnimationState.Idle, Direction = Direction8.South });

        new AnimationSystem().Update(world.Entities, elapsedSeconds: 0.45f);

        var animation = world.Entities.Get<AnimationComponent>(entity);
        Assert.Equal(AnimationState.Walk, animation.State);
        Assert.Equal(0, animation.FrameIndex);
        Assert.Equal(0.05f, animation.FrameTimer, precision: 5);
    }

    [Fact]
    public void Update_WhenStateOrDirectionChanges_ResetsTheAnimationFrame()
    {
        using var world = new GameplayWorld();
        var entity = CreateAnimatedEntity(
            world,
            new Vector2(1f, 0f),
            new AnimationComponent
            {
                State = AnimationState.Walk,
                Direction = Direction8.West,
                FrameIndex = 2,
                FrameTimer = 0.05f
            });

        new AnimationSystem().Update(world.Entities, elapsedSeconds: 0f);

        var animation = world.Entities.Get<AnimationComponent>(entity);
        Assert.Equal(Direction8.SouthEast, animation.Direction);
        Assert.Equal(0, animation.FrameIndex);
        Assert.Equal(0f, animation.FrameTimer);
    }

    [Fact]
    public void Update_WhenClipConfigurationIsInvalid_ThrowsInvalidDataException()
    {
        using var world = new GameplayWorld();
        CreateAnimatedEntity(
            world,
            Vector2.Zero,
            default,
            new AnimationClipComponent { IdleFrameCount = 0, WalkFrameCount = 4, FrameDuration = 0.1f });

        Assert.Throws<InvalidDataException>(
            () => new AnimationSystem().Update(world.Entities, elapsedSeconds: 0f));
    }

    private static Entity CreateAnimatedEntity(
        GameplayWorld world,
        Vector2 velocity,
        AnimationComponent animation,
        AnimationClipComponent? clip = null)
    {
        return world.Entities.Create(
            new VelocityComponent { Value = velocity },
            animation,
            clip ?? new AnimationClipComponent
            {
                IdleFrameCount = 1,
                WalkFrameCount = 4,
                FrameDuration = 0.1f
            });
    }
}
