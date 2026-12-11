using BloodPact.Core.CharacterCreation;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;

namespace BloodPact.Core.Tests;

public sealed class CharacterCreationSystemTests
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

    private static CharacterCreationSystem CreateSystem(int seed = 1234)
    {
        return new CharacterCreationSystem(
            CharacterCreatorConfigLoader.Deserialize(TestJson),
            new Random(seed));
    }

    [Fact]
    public void CreateInitialBuilderState_WithConfig_UsesBasePointsAndMinimumAttributes()
    {
        var system = CreateSystem();

        var builder = system.CreateInitialBuilderState();

        Assert.Equal(5, builder.UnspentPoints);
        Assert.Equal(1, builder.BaseStrength);
        Assert.Equal(1, builder.BaseDexterity);
        Assert.Equal(1, builder.BaseVitality);
        Assert.Equal(1, builder.BaseBloodPotency);
        Assert.Equal(1, builder.BaseOccultism);
        Assert.Equal(0, builder.ActiveTabIndex);
        Assert.False(builder.IsNameValid);
    }

    [Fact]
    public void CreateInitialIdentity_WithConfig_SelectsFirstBloodlineAndNoFlaw()
    {
        var system = CreateSystem();

        var identity = system.CreateInitialIdentity();

        Assert.Equal(string.Empty, identity.Name);
        Assert.Equal(0, identity.BloodlineIndex);
        Assert.Equal(-1, identity.FlawIndex);
    }

    [Fact]
    public void CycleBloodline_WhenAtLastIndex_WrapsToFirst()
    {
        var system = CreateSystem();
        var identity = system.CreateInitialIdentity();
        identity.BloodlineIndex = 1;

        system.CycleBloodline(ref identity, 1);

        Assert.Equal(0, identity.BloodlineIndex);
    }

    [Fact]
    public void CycleBloodline_WhenAtFirstIndexGoingBackward_WrapsToLast()
    {
        var system = CreateSystem();
        var identity = system.CreateInitialIdentity();

        system.CycleBloodline(ref identity, -1);

        Assert.Equal(1, identity.BloodlineIndex);
    }

    [Fact]
    public void CycleFlaw_WhenNoneSelected_SelectsFirstFlawAndGrantsBonusPoints()
    {
        var system = CreateSystem();
        var builder = system.CreateInitialBuilderState();
        var identity = system.CreateInitialIdentity();

        system.CycleFlaw(ref builder, ref identity, 1);

        Assert.Equal(0, identity.FlawIndex);
        Assert.Equal(7, builder.UnspentPoints);
    }

    [Fact]
    public void CycleFlaw_WhenSwitchingFlaws_AdjustsBonusPointDifference()
    {
        var system = CreateSystem();
        var builder = system.CreateInitialBuilderState();
        var identity = system.CreateInitialIdentity();
        system.CycleFlaw(ref builder, ref identity, 1);

        system.CycleFlaw(ref builder, ref identity, 1);

        Assert.Equal(1, identity.FlawIndex);
        Assert.Equal(8, builder.UnspentPoints);
    }

    [Fact]
    public void CycleFlaw_WhenFlawRemoved_WithdrawsBonusPoints()
    {
        var system = CreateSystem();
        var builder = system.CreateInitialBuilderState();
        var identity = system.CreateInitialIdentity();
        system.CycleFlaw(ref builder, ref identity, 1);
        builder.UnspentPoints = 3;

        system.CycleFlaw(ref builder, ref identity, -1);

        Assert.Equal(-1, identity.FlawIndex);
        Assert.Equal(1, builder.UnspentPoints);
    }

    [Fact]
    public void CycleFlaw_WhenFlawRemovedWithoutUnspentPoints_ClampsAllocatedAttributes()
    {
        var system = CreateSystem();
        var builder = system.CreateInitialBuilderState();
        var identity = system.CreateInitialIdentity();
        system.CycleFlaw(ref builder, ref identity, 1);
        builder.UnspentPoints = 0;
        builder.BaseOccultism = 3;
        builder.BaseStrength = 3;

        system.CycleFlaw(ref builder, ref identity, -1);

        Assert.Equal(-1, identity.FlawIndex);
        Assert.Equal(0, builder.UnspentPoints);
        Assert.Equal(1, builder.BaseOccultism);
        Assert.Equal(3, builder.BaseStrength);
    }

    [Fact]
    public void TryAllocateAttribute_WhenPointsAvailable_IncreasesAttributeAndSpendsPoint()
    {
        var system = CreateSystem();
        var builder = system.CreateInitialBuilderState();

        var allocated = system.TryAllocateAttribute(ref builder, CharacterAttributeSlot.Vitality);

        Assert.True(allocated);
        Assert.Equal(2, builder.BaseVitality);
        Assert.Equal(4, builder.UnspentPoints);
    }

    [Fact]
    public void TryAllocateAttribute_WhenAttributeAtMax_ReturnsFalse()
    {
        var system = CreateSystem();
        var builder = system.CreateInitialBuilderState();
        builder.BaseStrength = 4;

        var allocated = system.TryAllocateAttribute(ref builder, CharacterAttributeSlot.Strength);

        Assert.False(allocated);
        Assert.Equal(4, builder.BaseStrength);
        Assert.Equal(5, builder.UnspentPoints);
    }

    [Fact]
    public void TryAllocateAttribute_WhenNotEnoughPoints_SpendsOnlyAvailablePoints()
    {
        var system = CreateSystem();
        var builder = system.CreateInitialBuilderState();
        builder.UnspentPoints = 1;

        var allocated = system.TryAllocateAttribute(ref builder, CharacterAttributeSlot.Occultism, 3);

        Assert.True(allocated);
        Assert.Equal(2, builder.BaseOccultism);
        Assert.Equal(0, builder.UnspentPoints);
    }

    [Fact]
    public void TryAllocateAttribute_WhenAmountIsNotPositive_ReturnsFalse()
    {
        var system = CreateSystem();
        var builder = system.CreateInitialBuilderState();

        Assert.False(system.TryAllocateAttribute(ref builder, CharacterAttributeSlot.Strength, 0));
        Assert.Equal(5, builder.UnspentPoints);
    }

    [Fact]
    public void TryDeallocateAttribute_WhenAtMinimum_ReturnsFalse()
    {
        var system = CreateSystem();
        var builder = system.CreateInitialBuilderState();

        var deallocated = system.TryDeallocateAttribute(ref builder, CharacterAttributeSlot.Dexterity);

        Assert.False(deallocated);
        Assert.Equal(1, builder.BaseDexterity);
        Assert.Equal(5, builder.UnspentPoints);
    }

    [Fact]
    public void TryDeallocateAttribute_WhenAboveMinimum_ReturnsPoint()
    {
        var system = CreateSystem();
        var builder = system.CreateInitialBuilderState();
        builder.BaseDexterity = 3;
        builder.UnspentPoints = 3;

        var deallocated = system.TryDeallocateAttribute(ref builder, CharacterAttributeSlot.Dexterity, 2);

        Assert.True(deallocated);
        Assert.Equal(1, builder.BaseDexterity);
        Assert.Equal(5, builder.UnspentPoints);
    }

    [Fact]
    public void CycleAppearance_WhenAtLastOption_WrapsToFirst()
    {
        var system = CreateSystem();
        var appearance = system.CreateInitialAppearance();
        appearance.SkinColorIndex = 1;

        system.CycleAppearance(ref appearance, CharacterAppearanceSlot.SkinColor, 1);

        Assert.Equal(0, appearance.SkinColorIndex);
    }

    [Fact]
    public void CycleAppearance_WhenGoingBackward_WrapsToLast()
    {
        var system = CreateSystem();
        var appearance = system.CreateInitialAppearance();
        appearance.HairStyleIndex = 0;

        system.CycleAppearance(ref appearance, CharacterAppearanceSlot.HairStyle, -1);

        Assert.Equal(2, appearance.HairStyleIndex);
    }

    [Fact]
    public void RandomizeAppearance_WithSeed_StaysWithinConfiguredPalettes()
    {
        var system = CreateSystem();
        var appearance = system.CreateInitialAppearance();

        system.RandomizeAppearance(ref appearance);

        Assert.InRange(appearance.SkinColorIndex, 0, 1);
        Assert.InRange(appearance.HairStyleIndex, 0, 2);
        Assert.InRange(appearance.HairColorIndex, 0, 1);
        Assert.InRange(appearance.EyeColorIndex, 0, 1);
        Assert.InRange(appearance.CloakStyleIndex, 0, 1);
        Assert.InRange(appearance.CloakColorIndex, 0, 1);
    }

    [Fact]
    public void RandomizeName_WithSeed_SelectsConfiguredName()
    {
        var system = CreateSystem();
        var identity = system.CreateInitialIdentity();

        system.RandomizeName(ref identity);

        Assert.Contains(identity.Name, new[] { "Alaric", "Carmilla", "Vespera" });
    }

    [Fact]
    public void TrySetName_WhenNameHasOuterWhitespace_TrimsAndMarksValid()
    {
        var system = CreateSystem();
        var builder = system.CreateInitialBuilderState();
        var identity = system.CreateInitialIdentity();

        var accepted = system.TrySetName(ref builder, ref identity, "  Vespera  ");

        Assert.True(accepted);
        Assert.True(builder.IsNameValid);
        Assert.Equal("Vespera", identity.Name);
    }

    [Fact]
    public void TrySetName_WhenNameIsTooLong_MarksInvalid()
    {
        var system = CreateSystem();
        var builder = system.CreateInitialBuilderState();
        var identity = system.CreateInitialIdentity();

        var accepted = system.TrySetName(ref builder, ref identity, "Arthurius Vonderhausen");

        Assert.False(accepted);
        Assert.False(builder.IsNameValid);
    }

    [Theory]
    [InlineData("Alaric", true)]
    [InlineData("Ab", true)]
    [InlineData("D'Angelo", true)]
    [InlineData("Alaric the Bold", true)]
    [InlineData(" A ", false)]
    [InlineData("Alaric!", false)]
    [InlineData("", false)]
    [InlineData("Aaaaaaaaaaaaaaaaaaa", false)]
    public void IsValidName_WithInput_ReturnsExpected(string name, bool expected)
    {
        Assert.Equal(expected, CharacterCreationSystem.IsValidName(name));
    }

    [Fact]
    public void ResolveStartingPowerFlag_WithConfiguredId_ReturnsFlag()
    {
        Assert.Equal(VampiricPowerFlags.BloodLance, CharacterCreationSystem.ResolveStartingPowerFlag("blood_lance"));
        Assert.Equal(VampiricPowerFlags.MistStep, CharacterCreationSystem.ResolveStartingPowerFlag("mist_step"));
        Assert.Equal(VampiricPowerFlags.ClawsFrenzy, CharacterCreationSystem.ResolveStartingPowerFlag("claws_frenzy"));
    }

    [Fact]
    public void ResolveStartingPowerFlag_WhenUnknown_ThrowsInvalidDataException()
    {
        Assert.Throws<InvalidDataException>(
            () => CharacterCreationSystem.ResolveStartingPowerFlag("moon_beam"));
    }

    [Fact]
    public void ApplyToPlayerEntity_WithValidBuild_PopulatesComponentsAndStartingPower()
    {
        var system = CreateSystem();
        using var world = new GameplayWorld();
        var player = world.Entities.Create(new PositionComponent());
        var builder = system.CreateInitialBuilderState();
        builder.BaseStrength = 2;
        builder.BaseDexterity = 3;
        builder.BaseVitality = 4;
        builder.BaseBloodPotency = 2;
        builder.BaseOccultism = 1;
        builder.UnspentPoints = 1;
        var identity = system.CreateInitialIdentity();
        identity.Name = "Alaric";
        var appearance = system.CreateInitialAppearance();
        appearance.SkinColorIndex = 1;
        appearance.HairStyleIndex = 2;
        appearance.HairColorIndex = 1;
        appearance.EyeColorIndex = 1;
        appearance.CloakStyleIndex = 1;
        appearance.CloakColorIndex = 1;

        system.ApplyToPlayerEntity(world.Entities, player, builder, identity, appearance);

        var attributes = world.Entities.Get<AttributesComponent>(player);
        Assert.Equal(3, attributes.Strength);
        Assert.Equal(5, attributes.Dexterity);
        Assert.Equal(5, attributes.Vitality);
        Assert.Equal(5, attributes.BloodPotency);
        Assert.Equal(2, attributes.Occultism);
        Assert.Equal(1, attributes.UnspentPoints);

        var blood = world.Entities.Get<BloodPoolComponent>(player);
        Assert.Equal(140f, blood.Max);
        Assert.Equal(140f, blood.Current);
        Assert.Equal(CharacterCreationSystem.DefaultBloodDecayRate, blood.DecayRate);

        var powers = world.Entities.Get<VampiricPowersComponent>(player);
        Assert.Equal(VampiricPowerFlags.BloodLance, powers.UnlockedPowers);

        var appliedIdentity = world.Entities.Get<CharacterIdentityComponent>(player);
        Assert.Equal("Alaric", appliedIdentity.Name);
        Assert.Equal(0, appliedIdentity.BloodlineIndex);
        Assert.Equal(-1, appliedIdentity.FlawIndex);

        Assert.Equal(appearance, world.Entities.Get<CharacterAppearanceComponent>(player));
    }

    [Fact]
    public void ApplyToPlayerEntity_WhenFlawSelected_ReducesBloodPool()
    {
        var system = CreateSystem();
        using var world = new GameplayWorld();
        var player = world.Entities.Create(new PositionComponent());
        var builder = system.CreateInitialBuilderState();
        var identity = system.CreateInitialIdentity();
        identity.Name = "Carmilla";
        identity.FlawIndex = 0;
        var appearance = system.CreateInitialAppearance();

        system.ApplyToPlayerEntity(world.Entities, player, builder, identity, appearance);

        var attributes = world.Entities.Get<AttributesComponent>(player);
        var blood = world.Entities.Get<BloodPoolComponent>(player);
        var expectedMax = (CharacterCreationSystem.BaseBloodPoolMax +
            attributes.BloodPotency * CharacterCreationSystem.BloodPerPotency) * 0.8f;
        Assert.Equal(expectedMax, blood.Max, 3);
    }

    [Fact]
    public void ApplyToPlayerEntity_WhenPowersExist_PreservesPreviouslyUnlockedPowers()
    {
        var system = CreateSystem();
        using var world = new GameplayWorld();
        var player = world.Entities.Create(
            new PositionComponent(),
            new VampiricPowersComponent { UnlockedPowers = VampiricPowerFlags.MistStep });
        var builder = system.CreateInitialBuilderState();
        var identity = system.CreateInitialIdentity();
        identity.Name = "Vespera";
        var appearance = system.CreateInitialAppearance();

        system.ApplyToPlayerEntity(world.Entities, player, builder, identity, appearance);

        var powers = world.Entities.Get<VampiricPowersComponent>(player);
        Assert.Equal(VampiricPowerFlags.MistStep | VampiricPowerFlags.BloodLance, powers.UnlockedPowers);
    }

    [Fact]
    public void ApplyToPlayerEntity_WhenNameIsInvalid_ThrowsInvalidDataException()
    {
        var system = CreateSystem();
        using var world = new GameplayWorld();
        var player = world.Entities.Create(new PositionComponent());
        var builder = system.CreateInitialBuilderState();
        var identity = system.CreateInitialIdentity();
        var appearance = system.CreateInitialAppearance();

        Assert.Throws<InvalidDataException>(
            () => system.ApplyToPlayerEntity(world.Entities, player, builder, identity, appearance));
    }

    [Fact]
    public void ApplyToPlayerEntity_WhenBloodlineIndexIsOutOfRange_ThrowsInvalidDataException()
    {
        var system = CreateSystem();
        using var world = new GameplayWorld();
        var player = world.Entities.Create(new PositionComponent());
        var builder = system.CreateInitialBuilderState();
        var identity = system.CreateInitialIdentity();
        identity.Name = "Alaric";
        identity.BloodlineIndex = 5;
        var appearance = system.CreateInitialAppearance();

        Assert.Throws<InvalidDataException>(
            () => system.ApplyToPlayerEntity(world.Entities, player, builder, identity, appearance));
    }
}
