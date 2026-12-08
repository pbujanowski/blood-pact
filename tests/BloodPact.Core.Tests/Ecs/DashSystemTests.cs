using System.Numerics;
using Arch.Core;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;

namespace BloodPact.Core.Tests.Ecs;

public sealed class DashSystemTests
{
    [Fact]
    public void Update_WhenRequested_MovesInNormalizedDirectionAndStartsTimers()
    {
        using var world = new GameplayWorld();
        var entity = CreateDasher(
            world,
            new Vector2(3f, 4f),
            isRequested: true);

        var dashMoved = new DashSystem().Update(world.Entities, elapsedSeconds: 0.1f);

        var position = world.Entities.Get<PositionComponent>(entity).Value;
        var dash = world.Entities.Get<DashComponent>(entity);
        var invulnerability = world.Entities.Get<InvulnerabilityComponent>(entity);
        Assert.True(dashMoved);
        Assert.Equal(0.6f, position.X, precision: 5);
        Assert.Equal(0.8f, position.Y, precision: 5);
        Assert.Equal(0.15f, dash.RemainingSeconds, precision: 5);
        Assert.Equal(1f, dash.CooldownRemaining);
        Assert.Equal(0.1f, invulnerability.RemainingSeconds, precision: 5);
        Assert.False(dash.IsRequested);
    }

    [Fact]
    public void Update_WhenElapsedTimeExceedsDashDuration_StopsAtConfiguredDistance()
    {
        using var world = new GameplayWorld();
        var entity = CreateDasher(world, Vector2.UnitX, isRequested: true);

        var dashMoved = new DashSystem().Update(world.Entities, elapsedSeconds: 0.3f);

        Assert.True(dashMoved);
        Assert.Equal(2.5f, world.Entities.Get<PositionComponent>(entity).Value.X, precision: 5);
        Assert.Equal(0f, world.Entities.Get<DashComponent>(entity).RemainingSeconds);
    }

    [Fact]
    public void Update_WhenRequestedDuringCooldown_DiscardsRequestWithoutMoving()
    {
        using var world = new GameplayWorld();
        var entity = CreateDasher(
            world,
            Vector2.UnitX,
            isRequested: true,
            cooldownRemaining: 0.5f);

        var dashMoved = new DashSystem().Update(world.Entities, elapsedSeconds: 0.1f);

        Assert.False(dashMoved);
        Assert.Equal(Vector2.Zero, world.Entities.Get<PositionComponent>(entity).Value);
        Assert.False(world.Entities.Get<DashComponent>(entity).IsRequested);
    }

    [Fact]
    public void Update_WhenRequestedDirectionIsZero_ThrowsInvalidDataException()
    {
        using var world = new GameplayWorld();
        CreateDasher(world, Vector2.Zero, isRequested: true);

        Assert.Throws<InvalidDataException>(
            () => new DashSystem().Update(world.Entities, elapsedSeconds: 0f));
    }

    private static Entity CreateDasher(
        GameplayWorld world,
        Vector2 direction,
        bool isRequested,
        float cooldownRemaining = 0f)
    {
        return world.Entities.Create(
            new PositionComponent(),
            new InvulnerabilityComponent(),
            new DashComponent
            {
                IsRequested = isRequested,
                Direction = direction,
                Speed = 10f,
                DurationSeconds = 0.25f,
                CooldownSeconds = 1f,
                InvulnerabilitySeconds = 0.2f,
                CooldownRemaining = cooldownRemaining
            });
    }
}
