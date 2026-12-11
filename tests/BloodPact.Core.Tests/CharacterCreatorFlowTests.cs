using Arch.Core;
using BloodPact.Core.App;
using BloodPact.Core.CharacterCreation;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;
using BloodPact.Core.Input;
using BloodPact.Core.Ui;
using BloodPact.Core.Ui.Components;
using BloodPact.Core.Ui.Systems;

namespace BloodPact.Core.Tests;

public sealed class CharacterCreatorFlowTests
{
    private const string TestJson = """
    {
      "baseUnspentPoints": 5,
      "maxStartingAttribute": 4,
      "bloodlines": [
        {
          "id": "aristocrat",
          "nameKey": "bloodline_aristocrat_name",
          "descriptionKey": "bloodline_aristocrat_description",
          "startingPowerBranch": "Crimson",
          "startingPowerId": "blood_lance",
          "attributeBonuses": { "strength": 1, "dexterity": 2, "vitality": 1, "bloodPotency": 3, "occultism": 1 },
          "passiveModifierId": "passive_aristocrat"
        },
        {
          "id": "nightstalker",
          "nameKey": "bloodline_nightstalker_name",
          "descriptionKey": "bloodline_nightstalker_description",
          "startingPowerBranch": "Shadow",
          "startingPowerId": "mist_step",
          "attributeBonuses": { "strength": 0, "dexterity": 2, "vitality": 1, "bloodPotency": 1, "occultism": 1 },
          "passiveModifierId": "passive_nightstalker"
        }
      ],
      "darkFlaws": [
        {
          "id": "insatiable_thirst",
          "nameKey": "flaw_insatiable_thirst_name",
          "bonusPoints": 2,
          "penaltyModifierId": "flaw_insatiable_thirst"
        },
        {
          "id": "lunar_curse",
          "nameKey": "flaw_lunar_curse_name",
          "bonusPoints": 3,
          "penaltyModifierId": "flaw_lunar_curse"
        }
      ],
      "appearanceOptions": {
        "skinTones": ["#F2D6C4FF", "#7E5236FF"],
        "hairColors": ["#1A1418FF", "#D8D2C6FF"],
        "eyeColors": ["#B3121FFF", "#2FA37AFF"],
        "cloakColors": ["#2B0F16FF", "#1A1A24FF"],
        "hairStyleKeys": ["hair_none", "hair_long", "hair_hood"],
        "cloakStyleKeys": ["cloak_tattered", "cloak_noble"],
        "outfitStyleKeys": ["aristocrat_coat", "shadow_tunic"],
        "facialDetailKeys": ["clean", "trimmed_beard"],
        "accessoryKeys": ["none", "silver_circlet"]
      },
      "randomGothicNames": ["Alaric", "Carmilla", "Vespera"]
    }
    """;

    [Fact]
    public void HandleMenuAction_NewGame_EntersCharacterCreatorWithoutStartingSession()
    {
        var flow = new GameFlowStateMachine();

        flow.HandleMenuAction(MenuAction.NewGame);

        Assert.Equal(GameFlowState.CharacterCreator, flow.State);
        Assert.Equal(MenuScreen.None, flow.ActiveMenu);
        Assert.False(flow.NewGameRequested);
        Assert.True(flow.CharacterCreatorResetRequested);
        Assert.False(flow.IsGameplayActive);
    }

    [Fact]
    public void ConfirmPact_FromCharacterCreator_StartsFreshSession()
    {
        var flow = new GameFlowStateMachine();
        flow.BeginCharacterCreator();

        flow.ConfirmPact();

        Assert.Equal(GameFlowState.Playing, flow.State);
        Assert.Equal(MenuScreen.None, flow.ActiveMenu);
        Assert.True(flow.NewGameRequested);
        Assert.True(flow.IsGameplayActive);
    }

    [Fact]
    public void CancelCharacterCreator_FromCharacterCreator_ReturnsToMainMenuAndRequestsReset()
    {
        var flow = new GameFlowStateMachine();
        flow.BeginCharacterCreator();
        flow.AcknowledgeCharacterCreatorReset();

        flow.HandleMenuAction(MenuAction.Back);

        Assert.Equal(GameFlowState.MainMenu, flow.State);
        Assert.Equal(MenuScreen.MainMenu, flow.ActiveMenu);
        Assert.True(flow.CharacterCreatorResetRequested);
        Assert.False(flow.NewGameRequested);
    }

    [Fact]
    public void Update_WhenCreatorStateActive_ShowsRootAndOnlyActiveTab()
    {
        using var uiWorld = new UiWorld();
        var (ui, system, flow) = CreateHarness(uiWorld);
        flow.BeginCharacterCreator();

        system.Update(uiWorld.Entities, default);

        Assert.True(uiWorld.Entities.Get<UiTransformComponent>(ui.Root).IsVisible);
        Assert.True(uiWorld.Entities.Get<UiTransformComponent>(ui.Tabs[0].Contents[0]).IsVisible);
        Assert.False(uiWorld.Entities.Get<UiTransformComponent>(ui.Tabs[1].Contents[0]).IsVisible);
        Assert.True(uiWorld.Entities.Get<UiFocusableComponent>(ui.Tabs[0].Button).IsFocused);
    }

    [Fact]
    public void Update_WhenCreatorInactive_HidesScreen()
    {
        using var uiWorld = new UiWorld();
        var (ui, system, _) = CreateHarness(uiWorld);

        system.Update(uiWorld.Entities, default);

        Assert.False(uiWorld.Entities.Get<UiTransformComponent>(ui.Root).IsVisible);
    }

    [Fact]
    public void ConsumeClicks_AttributeIncrease_SpendsPointAndUpdatesValue()
    {
        using var uiWorld = new UiWorld();
        var (ui, system, flow) = CreateHarness(uiWorld);
        flow.BeginCharacterCreator();
        system.Update(uiWorld.Entities, default);
        OpenTab(uiWorld, system, ui, 1);

        var unspentBefore = system.Builder.UnspentPoints;
        Click(uiWorld, system, ui.AttributeRows[0].IncreaseButton);

        Assert.Equal(1 + 1, system.Builder.BaseStrength);
        Assert.Equal(unspentBefore - 1, system.Builder.UnspentPoints);

        system.Update(uiWorld.Entities, default);
        Assert.Equal("2", uiWorld.Entities.Get<UiTextComponent>(ui.AttributeRows[0].ValueText).Text);
    }

    [Fact]
    public void ConsumeClicks_TabButton_SwitchesActiveTabAndVisibility()
    {
        using var uiWorld = new UiWorld();
        var (ui, system, flow) = CreateHarness(uiWorld);
        flow.BeginCharacterCreator();
        system.Update(uiWorld.Entities, default);

        Click(uiWorld, system, ui.Tabs[2].Button);

        Assert.Equal(2, system.Builder.ActiveTabIndex);

        system.Update(uiWorld.Entities, default);
        Assert.True(uiWorld.Entities.Get<UiTransformComponent>(ui.Tabs[2].Contents[0]).IsVisible);
        Assert.False(uiWorld.Entities.Get<UiTransformComponent>(ui.Tabs[0].Contents[0]).IsVisible);
    }

    [Fact]
    public void ConsumeClicks_RandomName_ProducesValidNameAndEnablesConfirm()
    {
        using var uiWorld = new UiWorld();
        var (ui, system, flow) = CreateHarness(uiWorld);
        flow.BeginCharacterCreator();
        system.Update(uiWorld.Entities, default);
        OpenTab(uiWorld, system, ui, 3);

        Click(uiWorld, system, ui.RandomNameButton);
        system.Update(uiWorld.Entities, default);

        Assert.True(system.Builder.IsNameValid);
        Assert.False(string.IsNullOrWhiteSpace(system.Identity.Name));
        Assert.True(uiWorld.Entities.Get<UiButtonComponent>(ui.ConfirmButton).IsEnabled);
    }

    [Fact]
    public void Update_TypedCharacters_AppendsValidatedName()
    {
        using var uiWorld = new UiWorld();
        var (_, system, flow) = CreateHarness(uiWorld);
        flow.BeginCharacterCreator();
        system.Update(uiWorld.Entities, default);

        system.Update(uiWorld.Entities, TypedInput('A'));
        system.Update(uiWorld.Entities, TypedInput('l'));

        Assert.Equal("Al", system.Identity.Name);
        Assert.True(system.Builder.IsNameValid);

        system.Update(uiWorld.Entities, TypedInput('!'));
        Assert.Equal("Al", system.Identity.Name);

        system.Update(uiWorld.Entities, BackspaceInput());
        Assert.Equal("A", system.Identity.Name);
    }

    [Fact]
    public void ConsumeClicks_ConfirmWithInvalidName_DoesNotStartSession()
    {
        using var uiWorld = new UiWorld();
        var (ui, system, flow) = CreateHarness(uiWorld);
        flow.BeginCharacterCreator();
        system.Update(uiWorld.Entities, default);

        Click(uiWorld, system, ui.ConfirmButton);

        Assert.Equal(GameFlowState.CharacterCreator, flow.State);
        Assert.False(system.HasCompletedBuild);
    }

    [Fact]
    public void ConsumeClicks_ConfirmWithValidName_TransitionsToPlayingAndStoresBuild()
    {
        using var uiWorld = new UiWorld();
        var (ui, system, flow) = CreateHarness(uiWorld);
        flow.BeginCharacterCreator();
        system.Update(uiWorld.Entities, default);
        OpenTab(uiWorld, system, ui, 3);
        Click(uiWorld, system, ui.RandomNameButton);
        system.Update(uiWorld.Entities, default);

        Click(uiWorld, system, ui.ConfirmButton);

        Assert.Equal(GameFlowState.Playing, flow.State);
        Assert.True(flow.NewGameRequested);
        Assert.True(system.HasCompletedBuild);
    }

    [Fact]
    public void ConsumeClicks_BackButton_ReturnsToMainMenu()
    {
        using var uiWorld = new UiWorld();
        var (ui, system, flow) = CreateHarness(uiWorld);
        flow.BeginCharacterCreator();
        system.Update(uiWorld.Entities, default);

        Click(uiWorld, system, ui.BackButton);

        Assert.Equal(GameFlowState.MainMenu, flow.State);
        Assert.True(flow.CharacterCreatorResetRequested);
    }

    [Fact]
    public void Update_UiCancelDuringCreator_ReturnsToMainMenu()
    {
        using var uiWorld = new UiWorld();
        var (_, system, flow) = CreateHarness(uiWorld);
        flow.BeginCharacterCreator();

        system.Update(uiWorld.Entities, new InputFrame(
            System.Numerics.Vector2.Zero,
            System.Numerics.Vector2.Zero,
            System.Numerics.Vector2.Zero,
            0f,
            0f,
            GameAction.UiCancel,
            GameAction.UiCancel));

        Assert.Equal(GameFlowState.MainMenu, flow.State);
    }

    [Fact]
    public void ConsumeClicks_PreviewDirectionButtons_RotateAndWrapEightWayPreview()
    {
        using var uiWorld = new UiWorld();
        var (ui, system, flow) = CreateHarness(uiWorld);
        flow.BeginCharacterCreator();
        system.Update(uiWorld.Entities, default);

        Assert.Equal(Direction8.South, system.PreviewDirection);

        Click(uiWorld, system, ui.PreviewNextButton);
        Assert.Equal(Direction8.SouthWest, system.PreviewDirection);

        Click(uiWorld, system, ui.PreviewPreviousButton);
        Assert.Equal(Direction8.South, system.PreviewDirection);

        for (var i = 0; i < 8; i++)
        {
            Click(uiWorld, system, ui.PreviewNextButton);
        }

        Assert.Equal(Direction8.South, system.PreviewDirection);
    }

    [Fact]
    public void Update_WhenCreatorBecomesActive_ResetsPreviewDirectionToSouth()
    {
        using var uiWorld = new UiWorld();
        var (ui, system, flow) = CreateHarness(uiWorld);
        flow.BeginCharacterCreator();
        system.Update(uiWorld.Entities, default);
        Click(uiWorld, system, ui.PreviewNextButton);

        flow.CancelCharacterCreator();
        system.Update(uiWorld.Entities, default);
        flow.BeginCharacterCreator();
        system.Update(uiWorld.Entities, default);

        Assert.Equal(Direction8.South, system.PreviewDirection);
    }

    [Fact]
    public void TryApplyCompletedBuild_AfterConfirm_AppliesIdentityToPlayer()
    {
        using var uiWorld = new UiWorld();
        var (ui, system, flow) = CreateHarness(uiWorld);
        flow.BeginCharacterCreator();
        system.Update(uiWorld.Entities, default);
        OpenTab(uiWorld, system, ui, 3);
        Click(uiWorld, system, ui.RandomNameButton);
        system.Update(uiWorld.Entities, default);
        Click(uiWorld, system, ui.ConfirmButton);

        using var gameplayWorld = Arch.Core.World.Create();
        var player = gameplayWorld.Create();

        Assert.True(system.TryApplyCompletedBuild(gameplayWorld, player));
        Assert.False(system.HasCompletedBuild);

        var identity = gameplayWorld.Get<CharacterIdentityComponent>(player);
        Assert.Equal(system.Identity.Name, identity.Name);
        var expectedPower = CharacterCreationSystem.ResolveStartingPowerFlag(
            CreateConfig().Bloodlines[0].StartingPowerId);
        Assert.Equal(expectedPower, gameplayWorld.Get<VampiricPowersComponent>(player).UnlockedPowers);
    }

    private static (CharacterCreatorUi Ui, CharacterCreatorUiSystem System, GameFlowStateMachine Flow)
        CreateHarness(UiWorld uiWorld, int seed = 1234)
    {
        var config = CreateConfig();
        var flow = new GameFlowStateMachine();
        var creation = new CharacterCreationSystem(config, new Random(seed));
        var ui = CharacterCreatorUiBuilder.Create(uiWorld, config);
        var system = new CharacterCreatorUiSystem(ui, creation, flow);
        return (ui, system, flow);
    }

    private static CharacterCreatorConfig CreateConfig()
    {
        return CharacterCreatorConfigLoader.Deserialize(TestJson);
    }

    private static void OpenTab(UiWorld uiWorld, CharacterCreatorUiSystem system, CharacterCreatorUi ui, int tabIndex)
    {
        Click(uiWorld, system, ui.Tabs[tabIndex].Button);
        system.Update(uiWorld.Entities, default);
    }

    private static void Click(UiWorld uiWorld, CharacterCreatorUiSystem system, Entity button)
    {
        ref var component = ref uiWorld.Entities.Get<UiButtonComponent>(button);
        component.WasClicked = true;
        system.ConsumeClicks(uiWorld.Entities);
    }

    private static InputFrame TypedInput(char character)
    {
        return new InputFrame(
            System.Numerics.Vector2.Zero,
            System.Numerics.Vector2.Zero,
            System.Numerics.Vector2.Zero,
            0f,
            0f,
            GameAction.None,
            GameAction.None,
            character);
    }

    private static InputFrame BackspaceInput()
    {
        return new InputFrame(
            System.Numerics.Vector2.Zero,
            System.Numerics.Vector2.Zero,
            System.Numerics.Vector2.Zero,
            0f,
            0f,
            GameAction.None,
            GameAction.None,
            null,
            true);
    }
}
