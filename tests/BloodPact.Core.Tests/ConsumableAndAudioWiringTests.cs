using System.Numerics;
using Arch.Core;
using BloodPact.Core.Audio;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;
using BloodPact.Core.Input;
using BloodPact.Core.Ui;
using BloodPact.Core.Ui.Components;
using BloodPact.Core.Ui.Systems;

namespace BloodPact.Core.Tests;

public sealed class ConsumableAndAudioWiringTests
{
    [Fact]
    public void PickupSystem_WhenBloodVialIsCollected_RestoresTwentyFiveBloodAndEmitsFeedBite()
    {
        using var world = new GameplayWorld();
        var player = world.Entities.Create(
            new PositionComponent { Value = Vector2.Zero },
            new BloodPoolComponent { Current = 40f, Max = 100f, DecayRate = 1f });
        world.Entities.Create(
            new PositionComponent { Value = new Vector2(1f, 0f) },
            new QuestItemPickupComponent { ItemId = "blood_vial", Collected = false });
        var system = new PickupSystem { AudioEvents = world.AudioEvents };

        system.Update(world.Entities, player);

        Assert.Equal(65f, world.Entities.Get<BloodPoolComponent>(player).Current);
        Assert.True(world.AudioEvents.TryDequeue(out var key));
        Assert.Equal(SfxKey.FeedBite, key);
        Assert.True(world.AudioEvents.IsEmpty);
    }

    [Fact]
    public void PickupSystem_WhenBloodPoolIsNearMax_ClampsRestorationToMax()
    {
        using var world = new GameplayWorld();
        var player = world.Entities.Create(
            new PositionComponent { Value = Vector2.Zero },
            new BloodPoolComponent { Current = 90f, Max = 100f, DecayRate = 1f });
        var pickup = world.Entities.Create(
            new PositionComponent { Value = new Vector2(0.5f, 0f) },
            new QuestItemPickupComponent { ItemId = "item_blood_vial", Collected = false });
        var system = new PickupSystem { AudioEvents = world.AudioEvents };

        system.Update(world.Entities, player);

        Assert.Equal(100f, world.Entities.Get<BloodPoolComponent>(player).Current);
        Assert.True(world.Entities.Get<QuestItemPickupComponent>(pickup).Collected);
    }

    [Fact]
    public void PickupSystem_WhenPickupIsNotABloodVial_DoesNotCollectOrEmit()
    {
        using var world = new GameplayWorld();
        var player = world.Entities.Create(
            new PositionComponent { Value = Vector2.Zero },
            new BloodPoolComponent { Current = 40f, Max = 100f, DecayRate = 1f });
        var pickup = world.Entities.Create(
            new PositionComponent { Value = Vector2.Zero },
            new QuestItemPickupComponent { ItemId = "moon_chalice", Collected = false });
        var system = new PickupSystem { AudioEvents = world.AudioEvents };

        system.Update(world.Entities, player);

        Assert.Equal(40f, world.Entities.Get<BloodPoolComponent>(player).Current);
        Assert.False(world.Entities.Get<QuestItemPickupComponent>(pickup).Collected);
        Assert.True(world.AudioEvents.IsEmpty);
    }

    [Fact]
    public void EnemyAiSystem_WhenPatrolTransitionsToChase_EmitsGhoulGrowl()
    {
        using var world = new GameplayWorld();
        var enemy = CreateEnemy(world, "feral_ghoul");
        world.Entities.Create(
            new PositionComponent { Value = new Vector2(2f, 0f) },
            new HealthComponent { Current = 100f, Max = 100f },
            new FactionComponent { Value = Faction.Player });
        var system = new EnemyAiSystem { AudioEvents = world.AudioEvents };

        system.Update(world.Entities, elapsedSeconds: 0.1f);

        Assert.Equal(AiState.Chase, world.Entities.Get<AiStateComponent>(enemy).State);
        Assert.True(world.AudioEvents.TryDequeue(out var key));
        Assert.Equal(SfxKey.GhoulGrowl, key);
        Assert.True(world.AudioEvents.IsEmpty);
    }

    [Fact]
    public void EnemyAiSystem_WhenHunterTransitionsToChase_EmitsHunterShout()
    {
        using var world = new GameplayWorld();
        CreateEnemy(world, "witch_hunter");
        world.Entities.Create(
            new PositionComponent { Value = new Vector2(2f, 0f) },
            new HealthComponent { Current = 100f, Max = 100f },
            new FactionComponent { Value = Faction.Player });
        var system = new EnemyAiSystem { AudioEvents = world.AudioEvents };

        system.Update(world.Entities, elapsedSeconds: 0.1f);

        Assert.True(world.AudioEvents.TryDequeue(out var key));
        Assert.Equal(SfxKey.HunterShout, key);
    }

    [Fact]
    public void EnemyAiSystem_WhenAggroBarkCooldownIsActive_DoesNotEmitAgain()
    {
        using var world = new GameplayWorld();
        var enemy = CreateEnemy(world, "feral_ghoul");
        world.Entities.Create(
            new PositionComponent { Value = new Vector2(2f, 0f) },
            new HealthComponent { Current = 100f, Max = 100f },
            new FactionComponent { Value = Faction.Player });
        var system = new EnemyAiSystem { AudioEvents = world.AudioEvents };

        system.Update(world.Entities, elapsedSeconds: 0.1f);
        Assert.True(world.AudioEvents.TryDequeue(out _));

        // Force a fresh Patrol -> Chase transition while the bark cooldown is still running.
        var ai = world.Entities.Get<AiStateComponent>(enemy);
        ai.State = AiState.Patrol;
        world.Entities.Set(enemy, ai);

        system.Update(world.Entities, elapsedSeconds: 0.1f);

        Assert.Equal(AiState.Chase, world.Entities.Get<AiStateComponent>(enemy).State);
        Assert.True(world.AudioEvents.IsEmpty);
    }

    [Fact]
    public void UiNavigationSystem_WhenFocusedButtonIsConfirmed_EmitsUiClick()
    {
        using var uiWorld = new UiWorld();
        CreateButton(uiWorld, isFocused: true, bounds: new UiBounds(100f, 100f, 200f, 50f));
        var buffer = new AudioEventBuffer();
        var system = new UiNavigationSystem { AudioEvents = buffer };
        var input = new InputFrame(
            Vector2.Zero,
            Vector2.Zero,
            new Vector2(10f, 10f),
            0f,
            0f,
            GameAction.None,
            GameAction.UiConfirm);

        system.Update(uiWorld.Entities, input);

        Assert.True(buffer.TryDequeue(out var key));
        Assert.Equal(SfxKey.UiClick, key);
        Assert.True(buffer.IsEmpty);
    }

    [Fact]
    public void UiNavigationSystem_WhenPointerClicksButton_EmitsUiClick()
    {
        using var uiWorld = new UiWorld();
        CreateButton(uiWorld, isFocused: false, bounds: new UiBounds(100f, 100f, 200f, 50f));
        var buffer = new AudioEventBuffer();
        var system = new UiNavigationSystem { AudioEvents = buffer };
        var input = new InputFrame(
            Vector2.Zero,
            Vector2.Zero,
            new Vector2(150f, 120f),
            0f,
            0f,
            GameAction.PrimaryAttack,
            GameAction.PrimaryAttack);

        system.Update(uiWorld.Entities, input);

        Assert.True(buffer.TryDequeue(out var key));
        Assert.Equal(SfxKey.UiClick, key);
        Assert.True(buffer.IsEmpty);
    }

    private static Entity CreateEnemy(GameplayWorld world, string archetype)
    {
        return world.Entities.Create(
            new PositionComponent { Value = Vector2.Zero },
            new VelocityComponent(),
            new HealthComponent { Current = 100f, Max = 100f },
            new FactionComponent { Value = Faction.Enemy },
            new AiStateComponent
            {
                State = AiState.Patrol,
                HomePosition = Vector2.Zero,
                PatrolOffset = new Vector2(1f, 0f),
                PatrolSpeed = 1.5f,
                ChaseSpeed = 2.5f,
                AggroRange = 5f,
                LeashRange = 8f,
                AttackRange = 1f,
                PatrolForward = true
            },
            new QuestKillTargetComponent { Archetype = archetype, Faction = Faction.Enemy });
    }

    private static Entity CreateButton(UiWorld world, bool isFocused, UiBounds bounds)
    {
        return world.Entities.Create(
            new UiTransformComponent
            {
                ComputedBounds = bounds,
                IsVisible = true,
                ZOrder = 1
            },
            new UiButtonComponent { ActionId = "test_action", IsEnabled = true },
            new UiFocusableComponent { IsFocused = isFocused });
    }
}
