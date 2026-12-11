using System.Text.Json;
using BloodPact.Core.CharacterCreation;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;
using BloodPact.Core.Persistence;
using Xunit;

namespace BloodPact.Core.Tests;

public sealed class PlayerSavePersistenceTests
{
    private static CharacterCreatorConfig CreateTestConfig()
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
                    "crimson_lash",
                    new CharacterAttributeBonuses(1, 0, 1, 2, 1),
                    "passive_noble_presence"),
                new BloodlineDefinition(
                    1,
                    "nightstalker",
                    "bloodline.nightstalker.name",
                    "bloodline.nightstalker.desc",
                    VampiricBranch.Shadow,
                    "mist_step",
                    new CharacterAttributeBonuses(0, 3, 0, 1, 1),
                    "passive_veil_walker")
            ],
            DarkFlaws:
            [
                new DarkFlawDefinition(
                    0,
                    "insatiable_thirst",
                    "flaw.insatiable_thirst.name",
                    2,
                    "flaw_insatiable_thirst")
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
            MaleNames: ["Alaric", "Corvin", "Dorian"],
            FemaleNames: ["Carmilla", "Vespera", "Lenore"]);
    }

    [Fact]
    public void PlayerSaveService_RoundTripSerialization_PreservesIdentityAppearanceAndModifiers()
    {
        var config = CreateTestConfig();
        var creationSystem = new CharacterCreationSystem(config);
        var saveService = new PlayerSaveService(config);

        using var sourceWorld = new GameplayWorld();
        var sourcePlayer = sourceWorld.Entities.Create();

        var builder = creationSystem.CreateInitialBuilderState();
        var identity = creationSystem.CreateInitialIdentity();
        var appearance = creationSystem.CreateInitialAppearance();

        creationSystem.CycleBloodline(ref identity, 1);
        creationSystem.CycleFlaw(ref builder, ref identity, 1);
        creationSystem.TryAllocateAttribute(ref builder, CharacterAttributeSlot.Dexterity, 3);
        creationSystem.TrySetName(ref builder, ref identity, "Vespera");

        appearance = new CharacterAppearanceComponent
        {
            SkinColorIndex = 1,
            HairStyleIndex = 2,
            HairColorIndex = 1,
            EyeColorIndex = 1,
            CloakStyleIndex = 1,
            CloakColorIndex = 1
        };

        creationSystem.ApplyToPlayerEntity(sourceWorld.Entities, sourcePlayer, in builder, in identity, in appearance);

        var captured = saveService.CaptureWorldSave(sourceWorld.Entities, sourcePlayer, "prologue");
        var json = saveService.Serialize(captured);
        var deserialized = saveService.Deserialize(json);

        using var targetWorld = new GameplayWorld();
        var targetPlayer = targetWorld.Entities.Create();
        saveService.RestorePlayer(targetWorld.Entities, targetPlayer, deserialized);

        var restoredIdentity = targetWorld.Entities.Get<CharacterIdentityComponent>(targetPlayer);
        var restoredAppearance = targetWorld.Entities.Get<CharacterAppearanceComponent>(targetPlayer);
        var restoredAttributes = targetWorld.Entities.Get<AttributesComponent>(targetPlayer);
        var restoredBlood = targetWorld.Entities.Get<BloodPoolComponent>(targetPlayer);
        var restoredPowers = targetWorld.Entities.Get<VampiricPowersComponent>(targetPlayer);

        Assert.Equal("Vespera", restoredIdentity.Name);
        Assert.Equal(1, restoredIdentity.BloodlineIndex);
        Assert.Equal(0, restoredIdentity.FlawIndex);

        Assert.Equal(appearance, restoredAppearance);
        Assert.Equal(sourceWorld.Entities.Get<AttributesComponent>(sourcePlayer), restoredAttributes);
        Assert.Equal(sourceWorld.Entities.Get<BloodPoolComponent>(sourcePlayer).Max, restoredBlood.Max, precision: 3);
        Assert.True((restoredPowers.UnlockedPowers & VampiricPowerFlags.MistStep) != 0);
    }

    [Fact]
    public void PlayerSaveService_DeserializeInvalidBloodlineIndex_ThrowsJsonException()
    {
        var config = CreateTestConfig();
        var saveService = new PlayerSaveService(config);

        var invalidSave = new WorldSaveDto(
            PlayerSaveService.CurrentSaveVersion,
            "prologue",
            new PlayerSaveDto(
                "Alaric",
                BloodlineIndex: 99,
                FlawIndex: -1,
                new CharacterAppearanceSaveDto(0, 0, 0, 0, 0, 0),
                new PlayerAttributesSaveDto(1, 1, 1, 1, 1, 5),
                100f,
                100f,
                0.75f,
                0u));

        var rawJson = JsonSerializer.Serialize(invalidSave, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        Assert.Throws<JsonException>(() => saveService.Deserialize(rawJson));
    }

    [Fact]
    public void PlayerSaveService_DeserializeInvalidName_ThrowsJsonException()
    {
        var config = CreateTestConfig();
        var saveService = new PlayerSaveService(config);

        var invalidSave = new WorldSaveDto(
            PlayerSaveService.CurrentSaveVersion,
            "prologue",
            new PlayerSaveDto(
                "!",
                BloodlineIndex: 0,
                FlawIndex: -1,
                new CharacterAppearanceSaveDto(0, 0, 0, 0, 0, 0),
                new PlayerAttributesSaveDto(1, 1, 1, 1, 1, 5),
                100f,
                100f,
                0.75f,
                0u));

        var rawJson = JsonSerializer.Serialize(invalidSave, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        Assert.Throws<JsonException>(() => saveService.Deserialize(rawJson));
    }
}
