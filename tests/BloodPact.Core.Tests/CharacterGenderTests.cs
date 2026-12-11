using BloodPact.Core.CharacterCreation;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;
using BloodPact.Core.Persistence;
using BloodPact.Core.Quests;

namespace BloodPact.Core.Tests;

public sealed class CharacterGenderTests
{
    private static readonly string[] MaleNames = ["Alaric", "Corvin", "Dorian"];
    private static readonly string[] FemaleNames = ["Carmilla", "Vespera", "Lenore"];

    private static CharacterCreatorConfig CreateConfig()
    {
        return new CharacterCreatorConfig(
            BaseUnspentPoints: 5,
            MaxStartingAttribute: 10,
            Bloodlines:
            [
                new BloodlineDefinition(
                    0,
                    "aristocrat",
                    "bloodline.aristocrat.name",
                    "bloodline.aristocrat.desc",
                    VampiricBranch.Crimson,
                    "blood_lance",
                    new CharacterAttributeBonuses(1, 0, 1, 2, 1),
                    "passive_noble_presence")
            ],
            DarkFlaws:
            [
                new DarkFlawDefinition(0, "insatiable_thirst", "flaw.insatiable_thirst.name", 2, "flaw_insatiable_thirst")
            ],
            AppearanceOptions: new AppearanceOptions(
                SkinTones: [0xE6D3C5FF, 0xC9B1A0FF],
                HairColors: [0x1C191EFF, 0x8A2229FF],
                EyeColors: [0xD92B3AFF, 0xE5A93BFF],
                CloakColors: [0x261B29FF, 0x5A1A24FF],
                HairStyleKeys: ["hair_none", "hair_long", "hair_hood"],
                CloakStyleKeys: ["cloak_tattered", "cloak_noble", "cloak_mantle"],
                OutfitStyleKeys: ["aristocrat_coat", "shadow_tunic", "covenant_robes"],
                FacialDetailKeys: ["clean", "subtle_fangs", "trimmed_beard"],
                AccessoryKeys: ["none", "silver_circlet", "ruby_amulet"]),
            MaleNames: MaleNames,
            FemaleNames: FemaleNames);
    }

    [Fact]
    public void ToggleGender_FromMale_SwitchesToFemale()
    {
        var system = new CharacterCreationSystem(CreateConfig());
        var identity = system.CreateInitialIdentity();

        system.ToggleGender(ref identity, 1);

        Assert.Equal(CharacterGender.Female, identity.Gender);
    }

    [Fact]
    public void ToggleGender_FromFemale_SwitchesBackToMale()
    {
        var system = new CharacterCreationSystem(CreateConfig());
        var identity = system.CreateInitialIdentity();
        identity.Gender = CharacterGender.Female;

        system.ToggleGender(ref identity, -1);

        Assert.Equal(CharacterGender.Male, identity.Gender);
    }

    [Fact]
    public void SetGender_WithFemale_StoresFemale()
    {
        var system = new CharacterCreationSystem(CreateConfig());
        var identity = system.CreateInitialIdentity();

        system.SetGender(ref identity, CharacterGender.Female);

        Assert.Equal(CharacterGender.Female, identity.Gender);
    }

    [Fact]
    public void RandomizeName_WithMaleGender_SelectsMaleName()
    {
        var system = new CharacterCreationSystem(CreateConfig(), new Random(1234));
        var identity = system.CreateInitialIdentity();
        identity.Gender = CharacterGender.Male;

        for (var i = 0; i < 50; i++)
        {
            system.RandomizeName(ref identity);

            Assert.Contains(identity.Name, MaleNames);
        }
    }

    [Fact]
    public void RandomizeName_WithFemaleGender_SelectsFemaleName()
    {
        var system = new CharacterCreationSystem(CreateConfig(), new Random(4321));
        var identity = system.CreateInitialIdentity();
        identity.Gender = CharacterGender.Female;

        for (var i = 0; i < 50; i++)
        {
            system.RandomizeName(ref identity);

            Assert.Contains(identity.Name, FemaleNames);
        }
    }

    [Fact]
    public void RandomizeAll_WithFemaleGender_KeepsGenderAndSelectsFemaleName()
    {
        var system = new CharacterCreationSystem(CreateConfig(), new Random(99));
        var appearance = system.CreateInitialAppearance();
        var identity = system.CreateInitialIdentity();
        identity.Gender = CharacterGender.Female;

        system.RandomizeAll(ref appearance, ref identity);

        Assert.Equal(CharacterGender.Female, identity.Gender);
        Assert.Contains(identity.Name, FemaleNames);
    }

    [Fact]
    public void Format_WithMaleGender_ReplacesTitleAndPronounTokens()
    {
        var formatter = new DialogueTextFormatter();

        var result = formatter.Format(
            "{Title} said {Subject} would bring {Object} and {Possessive} oath, {title}.",
            CharacterGender.Male);

        Assert.Equal("Lord said he would bring him and his oath, lord.", result);
    }

    [Fact]
    public void Format_WithFemaleGender_ReplacesTitleAndPronounTokens()
    {
        var formatter = new DialogueTextFormatter();

        var result = formatter.Format(
            "{Title} said {Subject} would bring {Object} and {Possessive} oath, {title}.",
            CharacterGender.Female);

        Assert.Equal("Lady said she would bring her and her oath, lady.", result);
    }

    [Fact]
    public void Format_WithUnknownToken_LeavesTokenUntouched()
    {
        var formatter = new DialogueTextFormatter();

        var result = formatter.Format("Hail {Title}, {Unknown}.", CharacterGender.Female);

        Assert.Equal("Hail Lady, {Unknown}.", result);
    }

    [Fact]
    public void PlayerSaveService_RoundTrip_PreservesFemaleGender()
    {
        var config = CreateConfig();
        var creation = new CharacterCreationSystem(config);
        var saveService = new PlayerSaveService(config);

        using var sourceWorld = new GameplayWorld();
        var sourcePlayer = sourceWorld.Entities.Create();
        var builder = creation.CreateInitialBuilderState();
        var identity = creation.CreateInitialIdentity();
        identity.Gender = CharacterGender.Female;
        var appearance = creation.CreateInitialAppearance();
        Assert.True(creation.TrySetName(ref builder, ref identity, "Vespera"));

        creation.ApplyToPlayerEntity(sourceWorld.Entities, sourcePlayer, in builder, in identity, in appearance);
        var json = saveService.Serialize(saveService.CaptureWorldSave(sourceWorld.Entities, sourcePlayer));

        using var targetWorld = new GameplayWorld();
        var targetPlayer = targetWorld.Entities.Create();
        saveService.RestorePlayer(targetWorld.Entities, targetPlayer, saveService.Deserialize(json));

        Assert.Equal(CharacterGender.Female, targetWorld.Entities.Get<CharacterIdentityComponent>(targetPlayer).Gender);
    }

    [Fact]
    public void CycleAppearance_OutfitSelector_WrapsAcrossConfiguredOutfits()
    {
        var system = new CharacterCreationSystem(CreateConfig());
        var appearance = system.CreateInitialAppearance();
        var identity = system.CreateInitialIdentity();

        for (var i = 0; i < 3; i++)
        {
            system.CycleAppearance(ref appearance, ref identity, CharacterAppearanceSlot.Outfit, 1);
        }

        Assert.Equal(0, identity.OutfitIndex);
    }

    [Fact]
    public void CycleAppearance_FacialDetailAndAccessory_SelectExpectedIndexes()
    {
        var system = new CharacterCreationSystem(CreateConfig());
        var appearance = system.CreateInitialAppearance();
        var identity = system.CreateInitialIdentity();

        system.CycleAppearance(ref appearance, ref identity, CharacterAppearanceSlot.FacialDetail, 2);
        system.CycleAppearance(ref appearance, ref identity, CharacterAppearanceSlot.Accessory, -1);

        Assert.Equal(2, identity.FacialDetailIndex);
        Assert.Equal(2, identity.AccessoryIndex);
    }

    [Fact]
    public void RandomizeAppearance_WithFemaleGender_AssignsConfiguredIndexes()
    {
        var system = new CharacterCreationSystem(CreateConfig(), new Random(2468));
        var appearance = system.CreateInitialAppearance();
        var identity = system.CreateInitialIdentity();
        identity.Gender = CharacterGender.Female;

        system.RandomizeAppearance(ref appearance, ref identity);

        Assert.InRange(identity.OutfitIndex, 0, 2);
        Assert.InRange(identity.FacialDetailIndex, 0, 2);
        Assert.InRange(identity.AccessoryIndex, 0, 2);
    }

    [Fact]
    public void PlayerSaveService_RoundTrip_PreservesExpandedAppearanceIndexes()
    {
        var config = CreateConfig();
        var creation = new CharacterCreationSystem(config);
        var saveService = new PlayerSaveService(config);

        using var sourceWorld = new GameplayWorld();
        var sourcePlayer = sourceWorld.Entities.Create();
        var builder = creation.CreateInitialBuilderState();
        var identity = creation.CreateInitialIdentity();
        var appearance = creation.CreateInitialAppearance();
        Assert.True(creation.TrySetName(ref builder, ref identity, "Lyra"));

        identity.FacialDetailIndex = 2;
        identity.OutfitIndex = 1;
        identity.AccessoryIndex = 2;

        creation.ApplyToPlayerEntity(sourceWorld.Entities, sourcePlayer, in builder, in identity, in appearance);
        var json = saveService.Serialize(saveService.CaptureWorldSave(sourceWorld.Entities, sourcePlayer));

        using var targetWorld = new GameplayWorld();
        var targetPlayer = targetWorld.Entities.Create();
        saveService.RestorePlayer(targetWorld.Entities, targetPlayer, saveService.Deserialize(json));

        var restored = targetWorld.Entities.Get<CharacterIdentityComponent>(targetPlayer);
        Assert.Equal((byte)1, restored.OutfitIndex);
        Assert.Equal((byte)2, restored.FacialDetailIndex);
        Assert.Equal((byte)2, restored.AccessoryIndex);
    }
}
