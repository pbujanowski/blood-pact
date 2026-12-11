using System.Numerics;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;

namespace BloodPact.Core.Tests;

public sealed class RoofVisibilitySystemTests
{
    private static BuildingRoofZoneComponent CreateZone()
    {
        return new BuildingRoofZoneComponent
        {
            BuildingId = 1,
            MinX = 10f,
            MinY = 10f,
            MaxX = 20f,
            MaxY = 20f,
            RevealMargin = 1.25f
        };
    }

    [Fact]
    public void Update_OnFirstTickWithDefaultComponent_StartsOpaque()
    {
        using var world = new GameplayWorld();
        var entity = world.Entities.Create(CreateZone());
        var system = new RoofVisibilitySystem();

        system.Update(world.Entities, new Vector2(0f, 0f), 1f / 60f);

        var zone = world.Entities.Get<BuildingRoofZoneComponent>(entity);
        Assert.True(zone.Initialized);
        Assert.Equal(RoofVisibilitySystem.OpaqueAlpha, zone.CurrentAlpha);
        Assert.Equal(RoofVisibilitySystem.OpaqueAlpha, zone.TargetAlpha);
    }

    [Fact]
    public void Update_WhenPlayerEntersZone_FadesRoofToRevealAlpha()
    {
        using var world = new GameplayWorld();
        var entity = world.Entities.Create(CreateZone());
        var system = new RoofVisibilitySystem();
        var player = new Vector2(15f, 15f);

        for (var i = 0; i < 240; i++)
        {
            system.Update(world.Entities, player, 1f / 60f);
        }

        var zone = world.Entities.Get<BuildingRoofZoneComponent>(entity);
        Assert.Equal(RoofVisibilitySystem.RevealAlpha, zone.TargetAlpha);
        Assert.InRange(zone.CurrentAlpha, RoofVisibilitySystem.RevealAlpha, 0.09f);
    }

    [Fact]
    public void Update_WhenPlayerApproachesWithinMargin_FadesRoof()
    {
        using var world = new GameplayWorld();
        var entity = world.Entities.Create(CreateZone());
        var system = new RoofVisibilitySystem();

        system.Update(world.Entities, new Vector2(9f, 9f), 0.5f);

        var zone = world.Entities.Get<BuildingRoofZoneComponent>(entity);
        Assert.Equal(RoofVisibilitySystem.RevealAlpha, zone.TargetAlpha);
        Assert.True(zone.CurrentAlpha < RoofVisibilitySystem.OpaqueAlpha);
    }

    [Fact]
    public void Update_WhenPlayerLeavesZone_RestoresOpaqueRoof()
    {
        using var world = new GameplayWorld();
        var entity = world.Entities.Create(CreateZone());
        var system = new RoofVisibilitySystem();
        for (var i = 0; i < 240; i++)
        {
            system.Update(world.Entities, new Vector2(15f, 15f), 1f / 60f);
        }

        for (var i = 0; i < 240; i++)
        {
            system.Update(world.Entities, new Vector2(0f, 0f), 1f / 60f);
        }

        var zone = world.Entities.Get<BuildingRoofZoneComponent>(entity);
        Assert.Equal(RoofVisibilitySystem.OpaqueAlpha, zone.TargetAlpha);
        Assert.InRange(zone.CurrentAlpha, 0.99f, RoofVisibilitySystem.OpaqueAlpha);
    }

    [Fact]
    public void Update_WhenElapsedTimeIsInvalid_ThrowsArgumentOutOfRangeException()
    {
        using var world = new GameplayWorld();
        var system = new RoofVisibilitySystem();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => system.Update(world.Entities, Vector2.Zero, float.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => system.Update(world.Entities, Vector2.Zero, -0.1f));
    }
}
