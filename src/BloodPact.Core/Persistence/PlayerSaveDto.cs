namespace BloodPact.Core.Persistence;

public sealed record PlayerSaveDto(
    string Name,
    int BloodlineIndex,
    int FlawIndex,
    CharacterAppearanceSaveDto Appearance,
    PlayerAttributesSaveDto Attributes,
    float CurrentBlood,
    float MaxBlood,
    float BloodDecayRate,
    uint UnlockedPowerFlags);

public sealed record CharacterAppearanceSaveDto(
    int SkinColorIndex,
    int HairStyleIndex,
    int HairColorIndex,
    int EyeColorIndex,
    int CloakStyleIndex,
    int CloakColorIndex);

public sealed record PlayerAttributesSaveDto(
    int Strength,
    int Dexterity,
    int Vitality,
    int BloodPotency,
    int Occultism,
    int UnspentPoints);

public sealed record WorldSaveDto(
    int Version,
    string ScenarioId,
    PlayerSaveDto Player);
