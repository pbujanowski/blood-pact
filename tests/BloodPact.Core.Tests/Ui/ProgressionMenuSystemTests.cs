using System.Numerics;
using Arch.Core;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;
using BloodPact.Core.Input;
using BloodPact.Core.Ui;
using BloodPact.Core.Ui.Components;
using BloodPact.Core.Ui.Systems;

namespace BloodPact.Core.Tests.Ui;

public sealed class ProgressionMenuSystemTests
{
    [Fact]
    public void Update_WhenToggleCharacterSheetPressed_TogglesVisibility()
    {
        using var uiWorld = new UiWorld();
        using var gameplayWorld = new GameplayWorld();
        var player = CreatePlayer(gameplayWorld);
        var sheet = ProgressionMenuBuilder.CreateCharacterSheet(uiWorld);
        var tree = ProgressionMenuBuilder.CreatePowerTree(uiWorld);
        var system = new ProgressionMenuSystem(sheet, tree);

        system.Update(uiWorld.Entities, gameplayWorld.Entities, player, CreateInput(GameAction.ToggleCharacterSheet));

        Assert.Equal(UiScreen.CharacterSheet, system.VisibleScreen);
        Assert.True(uiWorld.Entities.Get<UiTransformComponent>(sheet.Root).IsVisible);
        Assert.False(uiWorld.Entities.Get<UiTransformComponent>(tree.Root).IsVisible);

        system.Update(uiWorld.Entities, gameplayWorld.Entities, player, CreateInput(GameAction.ToggleCharacterSheet));

        Assert.Equal(UiScreen.None, system.VisibleScreen);
        Assert.False(uiWorld.Entities.Get<UiTransformComponent>(sheet.Root).IsVisible);
    }

    [Fact]
    public void Update_WhenCharacterSheetOpen_ShowsLevelXpAndAttributeValues()
    {
        using var uiWorld = new UiWorld();
        using var gameplayWorld = new GameplayWorld();
        var player = CreatePlayer(gameplayWorld);
        var sheet = ProgressionMenuBuilder.CreateCharacterSheet(uiWorld);
        var tree = ProgressionMenuBuilder.CreatePowerTree(uiWorld);
        var system = new ProgressionMenuSystem(sheet, tree);

        system.Update(uiWorld.Entities, gameplayWorld.Entities, player, CreateInput(GameAction.ToggleCharacterSheet));

        Assert.Equal("LEVEL 1", uiWorld.Entities.Get<UiTextComponent>(sheet.LevelText).Text);
        Assert.Equal("XP 0/100", uiWorld.Entities.Get<UiTextComponent>(sheet.XpText).Text);
        Assert.Equal("POINTS 0", uiWorld.Entities.Get<UiTextComponent>(sheet.PointsText).Text);
        Assert.Equal("5", uiWorld.Entities.Get<UiTextComponent>(sheet.Rows[0].Value).Text);
        Assert.False(uiWorld.Entities.Get<UiButtonComponent>(sheet.Rows[0].Button).IsEnabled);
    }

    [Fact]
    public void ConsumeClicks_WhenAllocateButtonClicked_SetsAttributeAllocationRequest()
    {
        using var uiWorld = new UiWorld();
        using var gameplayWorld = new GameplayWorld();
        var player = CreatePlayer(gameplayWorld);
        ref var attributes = ref gameplayWorld.Entities.Get<AttributesComponent>(player);
        attributes.UnspentPoints = 2;

        var sheet = ProgressionMenuBuilder.CreateCharacterSheet(uiWorld);
        var tree = ProgressionMenuBuilder.CreatePowerTree(uiWorld);
        var system = new ProgressionMenuSystem(sheet, tree);

        system.Update(uiWorld.Entities, gameplayWorld.Entities, player, CreateInput(GameAction.ToggleCharacterSheet));

        // Simulate a focused click on STR allocate.
        ref var button = ref uiWorld.Entities.Get<UiButtonComponent>(sheet.Rows[0].Button);
        button.WasClicked = true;
        button.IsEnabled = true;

        system.ConsumeClicks(uiWorld.Entities, gameplayWorld.Entities, player);

        var request = gameplayWorld.Entities.Get<AttributeAllocationRequestComponent>(player);
        Assert.True(request.HasRequest);
        Assert.Equal(AttributeKind.Strength, request.Attribute);
    }

    [Fact]
    public void Update_WhenPowerTreeOpen_DisablesLockedNodesAndEnablesAffordableRoot()
    {
        using var uiWorld = new UiWorld();
        using var gameplayWorld = new GameplayWorld();
        var player = CreatePlayer(gameplayWorld);
        ref var powers = ref gameplayWorld.Entities.Get<VampiricPowersComponent>(player);
        powers.AvailableSkillPoints = 1;
        powers.UnlockedPowers = VampiricPowerFlags.None;

        var sheet = ProgressionMenuBuilder.CreateCharacterSheet(uiWorld);
        var tree = ProgressionMenuBuilder.CreatePowerTree(uiWorld);
        var system = new ProgressionMenuSystem(sheet, tree);

        system.Update(uiWorld.Entities, gameplayWorld.Entities, player, CreateInput(GameAction.TogglePowerTree));

        var bloodLance = FindNode(tree, VampiricPowerFlags.BloodLance);
        var crimsonNova = FindNode(tree, VampiricPowerFlags.CrimsonNova);
        Assert.True(uiWorld.Entities.Get<UiButtonComponent>(bloodLance.Button).IsEnabled);
        Assert.False(uiWorld.Entities.Get<UiButtonComponent>(crimsonNova.Button).IsEnabled);
        Assert.Equal("COST 1", uiWorld.Entities.Get<UiTextComponent>(bloodLance.Status).Text);
        Assert.Equal("LOCKED", uiWorld.Entities.Get<UiTextComponent>(crimsonNova.Status).Text);
        // Keyboard/gamepad navigation needs an initial focus.
        Assert.True(uiWorld.Entities.Get<UiFocusableComponent>(bloodLance.Button).IsFocused);
    }

    [Fact]
    public void Update_WhenNoAffordableNodes_FocusesFirstNodeForKeyboardNavigation()
    {
        using var uiWorld = new UiWorld();
        using var gameplayWorld = new GameplayWorld();
        var player = CreatePlayer(gameplayWorld);
        ref var powers = ref gameplayWorld.Entities.Get<VampiricPowersComponent>(player);
        powers.AvailableSkillPoints = 0;
        powers.UnlockedPowers = VampiricPowerFlags.None;

        var sheet = ProgressionMenuBuilder.CreateCharacterSheet(uiWorld);
        var tree = ProgressionMenuBuilder.CreatePowerTree(uiWorld);
        var system = new ProgressionMenuSystem(sheet, tree);

        system.Update(uiWorld.Entities, gameplayWorld.Entities, player, CreateInput(GameAction.TogglePowerTree));

        var bloodLance = FindNode(tree, VampiricPowerFlags.BloodLance);
        Assert.True(uiWorld.Entities.Get<UiFocusableComponent>(bloodLance.Button).IsFocused);
        Assert.False(uiWorld.Entities.Get<UiButtonComponent>(bloodLance.Button).IsEnabled);
    }

    [Fact]
    public void ConsumeClicks_WhenPowerNodeClicked_SetsUnlockRequest()
    {
        using var uiWorld = new UiWorld();
        using var gameplayWorld = new GameplayWorld();
        var player = CreatePlayer(gameplayWorld);
        ref var powers = ref gameplayWorld.Entities.Get<VampiricPowersComponent>(player);
        powers.AvailableSkillPoints = 1;

        var sheet = ProgressionMenuBuilder.CreateCharacterSheet(uiWorld);
        var tree = ProgressionMenuBuilder.CreatePowerTree(uiWorld);
        var system = new ProgressionMenuSystem(sheet, tree);
        system.Update(uiWorld.Entities, gameplayWorld.Entities, player, CreateInput(GameAction.TogglePowerTree));

        var bloodLance = FindNode(tree, VampiricPowerFlags.BloodLance);
        ref var button = ref uiWorld.Entities.Get<UiButtonComponent>(bloodLance.Button);
        button.WasClicked = true;
        button.IsEnabled = true;

        system.ConsumeClicks(uiWorld.Entities, gameplayWorld.Entities, player);

        var request = gameplayWorld.Entities.Get<PowerUnlockRequestComponent>(player);
        Assert.True(request.HasRequest);
        Assert.Equal(VampiricPowerFlags.BloodLance, request.Power);
    }

    [Fact]
    public void TryParsePowerAction_WhenActionIsKnown_ReturnsPower()
    {
        var ok = ProgressionMenuBuilder.TryParsePowerAction("power.1", out var power);

        Assert.True(ok);
        Assert.Equal(VampiricPowerFlags.BloodLance, power);
    }

    private static PowerNodeUi FindNode(PowerTreeUi tree, VampiricPowerFlags power)
    {
        foreach (var node in tree.Nodes)
        {
            if (node.Power == power)
            {
                return node;
            }
        }

        throw new InvalidOperationException("Node not found.");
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

    private static InputFrame CreateInput(GameAction pressed = GameAction.None)
    {
        return new InputFrame(
            Vector2.Zero,
            Vector2.Zero,
            Vector2.Zero,
            0f,
            0f,
            GameAction.None,
            pressed);
    }
}
