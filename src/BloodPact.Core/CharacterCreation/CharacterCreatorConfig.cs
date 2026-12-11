using BloodPact.Core.Ecs.Components;

namespace BloodPact.Core.CharacterCreation;

/// <summary>Permanent attribute bonuses granted by a bloodline.</summary>
public sealed record CharacterAttributeBonuses(
    int Strength,
    int Dexterity,
    int Vitality,
    int BloodPotency,
    int Occultism);

/// <summary>A selectable bloodline and its starting pact profile.</summary>
public sealed record BloodlineDefinition(
    int Index,
    string Id,
    string NameKey,
    string DescriptionKey,
    VampiricBranch StartingPowerBranch,
    string StartingPowerId,
    CharacterAttributeBonuses AttributeBonuses,
    string PassiveModifierId);

/// <summary>A selectable dark flaw that grants bonus creation points at a cost.</summary>
public sealed record DarkFlawDefinition(
    int Index,
    string Id,
    string NameKey,
    int BonusPoints,
    string PenaltyModifierId);

/// <summary>Integer-indexed appearance palettes consumed by the creator UI.</summary>
public sealed record AppearanceOptions(
    IReadOnlyList<uint> SkinTones,
    IReadOnlyList<uint> HairColors,
    IReadOnlyList<uint> EyeColors,
    IReadOnlyList<uint> CloakColors,
    IReadOnlyList<string> HairStyleKeys,
    IReadOnlyList<string> CloakStyleKeys,
    IReadOnlyList<string> OutfitStyleKeys,
    IReadOnlyList<string> FacialDetailKeys,
    IReadOnlyList<string> AccessoryKeys);

/// <summary>Validated configuration for the character creation flow.</summary>
public sealed record CharacterCreatorConfig(
    int BaseUnspentPoints,
    int MaxStartingAttribute,
    IReadOnlyList<BloodlineDefinition> Bloodlines,
    IReadOnlyList<DarkFlawDefinition> DarkFlaws,
    AppearanceOptions AppearanceOptions,
    IReadOnlyList<string> MaleNames,
    IReadOnlyList<string> FemaleNames);
