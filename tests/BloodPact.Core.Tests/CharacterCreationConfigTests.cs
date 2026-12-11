using System.Text.Json;
using BloodPact.Core.CharacterCreation;
using BloodPact.Core.Ecs.Components;
using BloodPact.Data;

namespace BloodPact.Core.Tests;

public sealed class CharacterCreationConfigTests
{
    private const string ValidJson = """
    {
      "baseUnspentPoints": 5,
      "maxStartingAttribute": 10,
      "bloodlines": [
        {
          "id": "aristocrat",
          "nameKey": "bloodline_aristocrat_name",
          "descriptionKey": "bloodline_aristocrat_description",
          "startingPowerBranch": "Crimson",
          "startingPowerId": "blood_lance",
          "attributeBonuses": {
            "strength": 1,
            "dexterity": 2,
            "vitality": 3,
            "bloodPotency": 4,
            "occultism": 5
          },
          "passiveModifierId": "passive_aristocrat"
        },
        {
          "id": "nightstalker",
          "nameKey": "bloodline_nightstalker_name",
          "descriptionKey": "bloodline_nightstalker_description",
          "startingPowerBranch": "Shadow",
          "startingPowerId": "mist_step",
          "attributeBonuses": {
            "strength": 0,
            "dexterity": 2,
            "vitality": 1,
            "bloodPotency": 1,
            "occultism": 1
          },
          "passiveModifierId": "passive_nightstalker"
        }
      ],
      "darkFlaws": [
        {
          "id": "insatiable_thirst",
          "nameKey": "flaw_insatiable_thirst_name",
          "bonusPoints": 2,
          "penaltyModifierId": "flaw_insatiable_thirst"
        }
      ],
      "appearanceOptions": {
        "skinTones": ["#11223344"],
        "hairColors": ["#AABBCC"],
        "eyeColors": ["#B3121FFF"],
        "cloakColors": ["#2B0F16FF"],
        "hairStyleKeys": ["hair_none", "hair_long"],
        "cloakStyleKeys": ["cloak_tattered"],
        "outfitStyleKeys": ["aristocrat_coat", "shadow_tunic"],
        "facialDetailKeys": ["clean", "trimmed_beard"],
        "accessoryKeys": ["none", "silver_circlet"]
      },
      "randomGothicNames": ["Alaric", "Carmilla"]
    }
    """;

    [Fact]
    public void Deserialize_WhenConfigIsValid_ReturnsParsedValues()
    {
        var config = CharacterCreatorConfigLoader.Deserialize(ValidJson);

        Assert.Equal(5, config.BaseUnspentPoints);
        Assert.Equal(10, config.MaxStartingAttribute);
        Assert.Equal(2, config.Bloodlines.Count);
        Assert.Equal(0, config.Bloodlines[0].Index);
        Assert.Equal(1, config.Bloodlines[1].Index);
        Assert.Equal("aristocrat", config.Bloodlines[0].Id);
        Assert.Equal(VampiricBranch.Crimson, config.Bloodlines[0].StartingPowerBranch);
        Assert.Equal("blood_lance", config.Bloodlines[0].StartingPowerId);
        Assert.Equal("passive_aristocrat", config.Bloodlines[0].PassiveModifierId);
        Assert.Equal(1, config.Bloodlines[0].AttributeBonuses.Strength);
        Assert.Equal(5, config.Bloodlines[0].AttributeBonuses.Occultism);
        Assert.Single(config.DarkFlaws);
        Assert.Equal(2, config.DarkFlaws[0].BonusPoints);
        Assert.Single(config.AppearanceOptions.SkinTones);
        Assert.Equal(2, config.AppearanceOptions.HairStyleKeys.Count);
        Assert.Equal(2, config.MaleNames.Count);
        Assert.Equal(2, config.FemaleNames.Count);
    }

    [Fact]
    public void Deserialize_WhenHexColorsAreProvided_PacksRgbaInCorrectOrder()
    {
        var config = CharacterCreatorConfigLoader.Deserialize(ValidJson);

        Assert.Equal(0x11223344u, config.AppearanceOptions.SkinTones[0]);
        Assert.Equal(0xAABBCCFFu, config.AppearanceOptions.HairColors[0]);
    }

    [Fact]
    public void Deserialize_WhenBaseUnspentPointsIsNegative_ThrowsInvalidDataException()
    {
        var json = ValidJson.Replace("\"baseUnspentPoints\": 5", "\"baseUnspentPoints\": -1");

        var ex = Assert.Throws<InvalidDataException>(() => CharacterCreatorConfigLoader.Deserialize(json));
        Assert.Contains("BaseUnspentPoints", ex.Message);
    }

    [Fact]
    public void Deserialize_WhenMaxStartingAttributeIsNegative_ThrowsInvalidDataException()
    {
        var json = ValidJson.Replace("\"maxStartingAttribute\": 10", "\"maxStartingAttribute\": -4");

        var ex = Assert.Throws<InvalidDataException>(() => CharacterCreatorConfigLoader.Deserialize(json));
        Assert.Contains("MaxStartingAttribute", ex.Message);
    }

    [Fact]
    public void Deserialize_WhenBloodlineIdIsMissing_ThrowsInvalidDataException()
    {
        var json = ValidJson.Replace("\"id\": \"nightstalker\",", string.Empty);

        var ex = Assert.Throws<InvalidDataException>(() => CharacterCreatorConfigLoader.Deserialize(json));
        Assert.Contains("id", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Deserialize_WhenBloodlineIdsAreDuplicated_ThrowsInvalidDataException()
    {
        var json = ValidJson.Replace("\"id\": \"nightstalker\"", "\"id\": \"aristocrat\"");

        var ex = Assert.Throws<InvalidDataException>(() => CharacterCreatorConfigLoader.Deserialize(json));
        Assert.Contains("Duplicate bloodline id", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Deserialize_WhenStartingPowerBranchIsUnknown_ThrowsInvalidDataException()
    {
        var json = ValidJson.Replace("\"startingPowerBranch\": \"Crimson\"", "\"startingPowerBranch\": \"Moonlight\"");

        var ex = Assert.Throws<InvalidDataException>(() => CharacterCreatorConfigLoader.Deserialize(json));
        Assert.Contains("StartingPowerBranch", ex.Message);
    }

    [Fact]
    public void Deserialize_WhenColorPaletteIsEmpty_ThrowsInvalidDataException()
    {
        var json = ValidJson.Replace("\"skinTones\": [\"#11223344\"]", "\"skinTones\": []");

        var ex = Assert.Throws<InvalidDataException>(() => CharacterCreatorConfigLoader.Deserialize(json));
        Assert.Contains("SkinTones", ex.Message);
    }

    [Fact]
    public void Deserialize_WhenJsonIsMalformed_ThrowsJsonException()
    {
        const string json = """{ "baseUnspentPoints": 5, "bloodlines": [ """;

        Assert.ThrowsAny<JsonException>(() => CharacterCreatorConfigLoader.Deserialize(json));
    }

    [Fact]
    public void Load_WhenShippedConfigIsPresent_ReturnsFullCatalog()
    {
        var config = CharacterCreatorConfigLoader.Load(CharacterCreatorConfigStore.GetConfigPath());

        Assert.Equal(5, config.BaseUnspentPoints);
        Assert.Equal(10, config.MaxStartingAttribute);
        Assert.Equal(3, config.Bloodlines.Count);
        Assert.Equal(3, config.DarkFlaws.Count);
        Assert.Equal(12, config.MaleNames.Count);
        Assert.Equal(12, config.FemaleNames.Count);
        Assert.All(config.MaleNames, name => Assert.False(string.IsNullOrWhiteSpace(name)));
        Assert.All(config.FemaleNames, name => Assert.False(string.IsNullOrWhiteSpace(name)));
        Assert.NotEmpty(config.AppearanceOptions.SkinTones);
        Assert.NotEmpty(config.AppearanceOptions.HairColors);
        Assert.NotEmpty(config.AppearanceOptions.EyeColors);
        Assert.NotEmpty(config.AppearanceOptions.CloakColors);
        Assert.NotEmpty(config.AppearanceOptions.HairStyleKeys);
        Assert.NotEmpty(config.AppearanceOptions.CloakStyleKeys);
        Assert.NotEmpty(config.AppearanceOptions.OutfitStyleKeys);
        Assert.NotEmpty(config.AppearanceOptions.FacialDetailKeys);
        Assert.NotEmpty(config.AppearanceOptions.AccessoryKeys);
        Assert.Equal(8, config.AppearanceOptions.HairStyleKeys.Count);
        Assert.Equal(6, config.AppearanceOptions.OutfitStyleKeys.Count);
        Assert.Equal(6, config.AppearanceOptions.FacialDetailKeys.Count);
        Assert.Equal(6, config.AppearanceOptions.AccessoryKeys.Count);
    }
}
