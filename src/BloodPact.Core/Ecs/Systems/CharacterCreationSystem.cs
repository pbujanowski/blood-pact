using Arch.Core;
using BloodPact.Core.CharacterCreation;
using BloodPact.Core.Ecs.Components;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ecs.Systems;

public enum CharacterAttributeSlot
{
    Strength,
    Dexterity,
    Vitality,
    BloodPotency,
    Occultism
}

public enum CharacterAppearanceSlot
{
    SkinColor,
    HairStyle,
    HairColor,
    EyeColor,
    CloakStyle,
    CloakColor,
    Outfit,
    FacialDetail,
    Accessory
}

/// <summary>
/// Owns the character creator rules: point budgeting, bloodline/flaw selection,
/// appearance cycling, name validation and applying the finished build to a player entity.
/// </summary>
public sealed class CharacterCreationSystem
{
    public const int MinStartingAttribute = 1;
    public const int MinNameLength = 2;
    public const int MaxNameLength = 18;
    public const int TabCount = 4;
    public const float BaseBloodPoolMax = 100f;
    public const float BloodPerPotency = 8f;
    public const float DefaultBloodDecayRate = 0.75f;

    private const int NoFlawIndex = -1;

    // Harmonious gender-leaning option sets. Indices are wrapped, so shorter
    // configuration lists still resolve to a valid option.
    private static readonly byte[] SharedHairStyles = [0, 1, 5, 6];
    private static readonly byte[] FemaleHairStyles = [2, 3, 4, 7];
    private static readonly byte[] SharedFacialDetails = [0, 1, 5];
    private static readonly byte[] MaleFacialDetails = [2, 3];
    private static readonly byte[] FemaleFacialDetails = [4];
    private static readonly byte[] SharedOutfits = [0, 1, 3, 4, 5];
    private static readonly byte[] FemaleOutfits = [2];
    private static readonly byte[] SharedAccessories = [0, 1, 2, 5];
    private static readonly byte[] MaleAccessories = [3, 4];
    private static readonly byte[] FemaleAccessories = [1, 2];

    private readonly CharacterCreatorConfig _config;
    private readonly Random _random;

    public CharacterCreationSystem(CharacterCreatorConfig config, Random? random = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        _config = config;
        _random = random ?? new Random();
    }

    public CharacterCreatorConfig Config => _config;
    public int MaxStartingAttribute => _config.MaxStartingAttribute;
    public int BloodlineCount => _config.Bloodlines.Count;
    public int DarkFlawCount => _config.DarkFlaws.Count;

    public CharacterBuilderStateComponent CreateInitialBuilderState()
    {
        return new CharacterBuilderStateComponent
        {
            UnspentPoints = _config.BaseUnspentPoints,
            BaseStrength = MinStartingAttribute,
            BaseDexterity = MinStartingAttribute,
            BaseVitality = MinStartingAttribute,
            BaseBloodPotency = MinStartingAttribute,
            BaseOccultism = MinStartingAttribute,
            ActiveTabIndex = 0,
            IsNameValid = false
        };
    }

    public CharacterIdentityComponent CreateInitialIdentity()
    {
        return new CharacterIdentityComponent
        {
            Name = string.Empty,
            BloodlineIndex = 0,
            FlawIndex = NoFlawIndex,
            Gender = CharacterGender.Male,
            OutfitIndex = 0,
            FacialDetailIndex = 0,
            AccessoryIndex = 0
        };
    }

    public CharacterAppearanceComponent CreateInitialAppearance()
    {
        return new CharacterAppearanceComponent
        {
            SkinColorIndex = 0,
            HairStyleIndex = 0,
            HairColorIndex = 0,
            EyeColorIndex = 0,
            CloakStyleIndex = 0,
            CloakColorIndex = 0
        };
    }

    public void CycleBloodline(ref CharacterIdentityComponent identity, int direction)
    {
        identity.BloodlineIndex = Wrap(identity.BloodlineIndex + direction, _config.Bloodlines.Count);
    }

    /// <summary>
    /// Cycles through "no flaw" and the configured flaws. Selecting a flaw grants its bonus
    /// points; removing a flaw withdraws them and clamps allocated attributes when necessary.
    /// </summary>
    public void CycleFlaw(
        ref CharacterBuilderStateComponent builder,
        ref CharacterIdentityComponent identity,
        int direction)
    {
        var optionCount = _config.DarkFlaws.Count + 1;
        var currentOption = identity.FlawIndex + 1;
        var nextOption = Wrap(currentOption + direction, optionCount);
        var nextFlawIndex = nextOption - 1;

        var previousBonus = identity.FlawIndex >= 0
            ? _config.DarkFlaws[identity.FlawIndex].BonusPoints
            : 0;
        var nextBonus = nextFlawIndex >= 0
            ? _config.DarkFlaws[nextFlawIndex].BonusPoints
            : 0;

        identity.FlawIndex = nextFlawIndex;
        builder.UnspentPoints += nextBonus - previousBonus;

        if (builder.UnspentPoints < 0)
        {
            ClampAllocatedPoints(ref builder, -builder.UnspentPoints);
            builder.UnspentPoints = 0;
        }
    }

    public bool TryAllocateAttribute(
        ref CharacterBuilderStateComponent builder,
        CharacterAttributeSlot slot,
        int amount = 1)
    {
        if (amount <= 0)
        {
            return false;
        }

        ref var value = ref GetAttribute(ref builder, slot);
        var room = MaxStartingAttribute - value;
        if (room <= 0 || builder.UnspentPoints <= 0)
        {
            return false;
        }

        var granted = Math.Min(Math.Min(amount, room), builder.UnspentPoints);
        value += granted;
        builder.UnspentPoints -= granted;
        return true;
    }

    public bool TryDeallocateAttribute(
        ref CharacterBuilderStateComponent builder,
        CharacterAttributeSlot slot,
        int amount = 1)
    {
        if (amount <= 0)
        {
            return false;
        }

        ref var value = ref GetAttribute(ref builder, slot);
        var removable = Math.Min(amount, value - MinStartingAttribute);
        if (removable <= 0)
        {
            return false;
        }

        value -= removable;
        builder.UnspentPoints += removable;
        return true;
    }

    public int GetAttributeValue(in CharacterBuilderStateComponent builder, CharacterAttributeSlot slot)
    {
        return slot switch
        {
            CharacterAttributeSlot.Strength => builder.BaseStrength,
            CharacterAttributeSlot.Dexterity => builder.BaseDexterity,
            CharacterAttributeSlot.Vitality => builder.BaseVitality,
            CharacterAttributeSlot.BloodPotency => builder.BaseBloodPotency,
            CharacterAttributeSlot.Occultism => builder.BaseOccultism,
            _ => throw new ArgumentOutOfRangeException(nameof(slot))
        };
    }

    public void CycleAppearance(
        ref CharacterAppearanceComponent appearance,
        CharacterAppearanceSlot slot,
        int direction)
    {
        ref var index = ref GetAppearanceIndex(ref appearance, slot);
        index = Wrap(index + direction, GetAppearanceOptionCount(slot));
    }

    /// <summary>
    /// Routes an appearance selection to the palette component or to the identity
    /// byte selectors (outfit, facial detail, accessory) that own the newer options.
    /// </summary>
    public void CycleAppearance(
        ref CharacterAppearanceComponent appearance,
        ref CharacterIdentityComponent identity,
        CharacterAppearanceSlot slot,
        int direction)
    {
        var options = _config.AppearanceOptions;
        switch (slot)
        {
            case CharacterAppearanceSlot.Outfit:
                identity.OutfitIndex = CycleByte(identity.OutfitIndex, direction, options.OutfitStyleKeys.Count);
                return;
            case CharacterAppearanceSlot.FacialDetail:
                identity.FacialDetailIndex = CycleByte(identity.FacialDetailIndex, direction, options.FacialDetailKeys.Count);
                return;
            case CharacterAppearanceSlot.Accessory:
                identity.AccessoryIndex = CycleByte(identity.AccessoryIndex, direction, options.AccessoryKeys.Count);
                return;
            default:
                CycleAppearance(ref appearance, slot, direction);
                return;
        }
    }

    /// <summary>
    /// Randomizes the full appearance, leaning each selector toward choices that
    /// suit the selected gender so the result reads as a deliberate noble look.
    /// </summary>
    public void RandomizeAppearance(
        ref CharacterAppearanceComponent appearance,
        ref CharacterIdentityComponent identity)
    {
        RandomizeAppearance(ref appearance);

        var female = identity.Gender == CharacterGender.Female;
        identity.OutfitIndex = Pick(RandomizeOutfitCandidates(female), _config.AppearanceOptions.OutfitStyleKeys.Count);
        identity.FacialDetailIndex = Pick(RandomizeFacialDetailCandidates(female), _config.AppearanceOptions.FacialDetailKeys.Count);
        identity.AccessoryIndex = Pick(RandomizeAccessoryCandidates(female), _config.AppearanceOptions.AccessoryKeys.Count);

        appearance.HairStyleIndex = Pick(
            female ? Merge(SharedHairStyles, FemaleHairStyles) : SharedHairStyles,
            _config.AppearanceOptions.HairStyleKeys.Count);
    }

    private static byte[] RandomizeOutfitCandidates(bool female)
    {
        return female ? Merge(SharedOutfits, FemaleOutfits) : SharedOutfits;
    }

    private static byte[] RandomizeFacialDetailCandidates(bool female)
    {
        return female
            ? Merge(SharedFacialDetails, FemaleFacialDetails)
            : Merge(SharedFacialDetails, MaleFacialDetails);
    }

    private static byte[] RandomizeAccessoryCandidates(bool female)
    {
        return female
            ? Merge(SharedAccessories, FemaleAccessories)
            : Merge(SharedAccessories, MaleAccessories);
    }

    private byte Pick(byte[] candidates, int optionCount)
    {
        if (optionCount <= 0 || candidates.Length == 0)
        {
            return 0;
        }

        return (byte)(candidates[_random.Next(candidates.Length)] % optionCount);
    }

    private static byte[] Merge(byte[] primary, byte[] secondary)
    {
        var result = new byte[primary.Length + secondary.Length];
        primary.CopyTo(result, 0);
        secondary.CopyTo(result, primary.Length);
        return result;
    }

    private static byte CycleByte(byte current, int direction, int optionCount)
    {
        return (byte)Wrap(current + direction, optionCount);
    }

    public void RandomizeAppearance(ref CharacterAppearanceComponent appearance)
    {
        appearance.SkinColorIndex = _random.Next(_config.AppearanceOptions.SkinTones.Count);
        appearance.HairStyleIndex = _random.Next(_config.AppearanceOptions.HairStyleKeys.Count);
        appearance.HairColorIndex = _random.Next(_config.AppearanceOptions.HairColors.Count);
        appearance.EyeColorIndex = _random.Next(_config.AppearanceOptions.EyeColors.Count);
        appearance.CloakStyleIndex = _random.Next(_config.AppearanceOptions.CloakStyleKeys.Count);
        appearance.CloakColorIndex = _random.Next(_config.AppearanceOptions.CloakColors.Count);
    }

    public void RandomizeName(ref CharacterIdentityComponent identity)
    {
        var names = GetNamesForGender(identity.Gender);
        identity.Name = names[_random.Next(names.Count)];
    }

    public void SetGender(ref CharacterIdentityComponent identity, CharacterGender gender)
    {
        identity.Gender = gender;
    }

    public void ToggleGender(ref CharacterIdentityComponent identity, int direction)
    {
        if (direction == 0)
        {
            return;
        }

        identity.Gender = identity.Gender == CharacterGender.Male
            ? CharacterGender.Female
            : CharacterGender.Male;
    }

    public IReadOnlyList<string> GetNamesForGender(CharacterGender gender)
    {
        return gender == CharacterGender.Female ? _config.FemaleNames : _config.MaleNames;
    }

    public void Randomize(
        ref CharacterAppearanceComponent appearance,
        ref CharacterIdentityComponent identity)
    {
        RandomizeAppearance(ref appearance, ref identity);
        RandomizeName(ref identity);
    }

    public void RandomizeAll(
        ref CharacterAppearanceComponent appearance,
        ref CharacterIdentityComponent identity)
    {
        Randomize(ref appearance, ref identity);
    }

    /// <summary>Normalizes a typed name and marks the builder name validity.</summary>
    public bool TrySetName(
        ref CharacterBuilderStateComponent builder,
        ref CharacterIdentityComponent identity,
        string? rawName)
    {
        var isValid = TryNormalizeName(rawName, out var normalized);
        identity.Name = normalized;
        builder.IsNameValid = isValid;
        return isValid;
    }

    public void SetActiveTab(ref CharacterBuilderStateComponent builder, int tabIndex)
    {
        builder.ActiveTabIndex = Math.Clamp(tabIndex, 0, TabCount - 1);
    }

    public static bool TryNormalizeName(string? rawName, out string normalized)
    {
        normalized = rawName?.Trim() ?? string.Empty;
        if (normalized.Length < MinNameLength || normalized.Length > MaxNameLength)
        {
            return false;
        }

        for (var i = 0; i < normalized.Length; i++)
        {
            var character = normalized[i];
            if (!char.IsLetterOrDigit(character) && character != ' ' && character != '\'')
            {
                return false;
            }
        }

        return true;
    }

    public static bool IsValidName(string? rawName)
    {
        return TryNormalizeName(rawName, out _);
    }

    /// <summary>
    /// Blood pool multiplier contributed by a flaw. Currently only blood-hunger flaws
    /// shrink the pool; modifiers without a blood penalty leave it unchanged.
    /// </summary>
    public static float GetFlawBloodPoolMultiplier(string? penaltyModifierId)
    {
        return penaltyModifierId switch
        {
            "flaw_insatiable_thirst" => 0.8f,
            "flaw_lunar_curse" => 0.9f,
            _ => 1f
        };
    }

    public static VampiricPowerFlags ResolveStartingPowerFlag(string startingPowerId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(startingPowerId);

        var normalized = startingPowerId
            .Replace("_", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal)
            .Replace(" ", string.Empty, StringComparison.Ordinal);

        if (!Enum.TryParse<VampiricPowerFlags>(normalized, ignoreCase: true, out var flag) ||
            flag == VampiricPowerFlags.None)
        {
            throw new InvalidDataException($"Unknown starting power id '{startingPowerId}'.");
        }

        return flag;
    }

    public void ApplyToPlayerEntity(
        ArchWorld gameplayWorld,
        Entity playerEntity,
        in CharacterBuilderStateComponent builder,
        in CharacterIdentityComponent identity,
        in CharacterAppearanceComponent appearance)
    {
        ArgumentNullException.ThrowIfNull(gameplayWorld);
        if (!gameplayWorld.IsAlive(playerEntity))
        {
            throw new ArgumentException("Player entity must be alive.", nameof(playerEntity));
        }

        ValidateBuilder(builder);
        if (identity.BloodlineIndex < 0 || identity.BloodlineIndex >= _config.Bloodlines.Count)
        {
            throw new InvalidDataException($"Bloodline index {identity.BloodlineIndex} is out of range.");
        }

        if (identity.FlawIndex < NoFlawIndex || identity.FlawIndex >= _config.DarkFlaws.Count)
        {
            throw new InvalidDataException($"Dark flaw index {identity.FlawIndex} is out of range.");
        }

        if (!TryNormalizeName(identity.Name, out var normalizedName))
        {
            throw new InvalidDataException("Character name is invalid.");
        }

        var bloodline = _config.Bloodlines[identity.BloodlineIndex];
        var bonuses = bloodline.AttributeBonuses;
        var attributes = new AttributesComponent
        {
            Strength = builder.BaseStrength + bonuses.Strength,
            Dexterity = builder.BaseDexterity + bonuses.Dexterity,
            Vitality = builder.BaseVitality + bonuses.Vitality,
            BloodPotency = builder.BaseBloodPotency + bonuses.BloodPotency,
            Occultism = builder.BaseOccultism + bonuses.Occultism,
            UnspentPoints = builder.UnspentPoints
        };
        SetOrAdd(gameplayWorld, playerEntity, attributes);

        var flawMultiplier = identity.FlawIndex >= 0
            ? GetFlawBloodPoolMultiplier(_config.DarkFlaws[identity.FlawIndex].PenaltyModifierId)
            : 1f;
        var maxBlood = MathF.Max(1f, (BaseBloodPoolMax + attributes.BloodPotency * BloodPerPotency) * flawMultiplier);
        var decayRate = gameplayWorld.Has<BloodPoolComponent>(playerEntity)
            ? gameplayWorld.Get<BloodPoolComponent>(playerEntity).DecayRate
            : DefaultBloodDecayRate;
        SetOrAdd(gameplayWorld, playerEntity, new BloodPoolComponent
        {
            Current = maxBlood,
            Max = maxBlood,
            DecayRate = decayRate
        });

        var startingPower = ResolveStartingPowerFlag(bloodline.StartingPowerId);
        if (gameplayWorld.Has<VampiricPowersComponent>(playerEntity))
        {
            gameplayWorld.Get<VampiricPowersComponent>(playerEntity).UnlockedPowers |= startingPower;
        }
        else
        {
            SetOrAdd(gameplayWorld, playerEntity, new VampiricPowersComponent
            {
                UnlockedPowers = startingPower
            });
        }

        SetOrAdd(gameplayWorld, playerEntity, new CharacterIdentityComponent
        {
            Name = normalizedName,
            BloodlineIndex = identity.BloodlineIndex,
            FlawIndex = identity.FlawIndex,
            Gender = identity.Gender,
            OutfitIndex = identity.OutfitIndex,
            FacialDetailIndex = identity.FacialDetailIndex,
            AccessoryIndex = identity.AccessoryIndex
        });
        SetOrAdd(gameplayWorld, playerEntity, appearance);
    }

    private int GetAppearanceOptionCount(CharacterAppearanceSlot slot)
    {
        var options = _config.AppearanceOptions;
        return slot switch
        {
            CharacterAppearanceSlot.SkinColor => options.SkinTones.Count,
            CharacterAppearanceSlot.HairStyle => options.HairStyleKeys.Count,
            CharacterAppearanceSlot.HairColor => options.HairColors.Count,
            CharacterAppearanceSlot.EyeColor => options.EyeColors.Count,
            CharacterAppearanceSlot.CloakStyle => options.CloakStyleKeys.Count,
            CharacterAppearanceSlot.CloakColor => options.CloakColors.Count,
            CharacterAppearanceSlot.Outfit => options.OutfitStyleKeys.Count,
            CharacterAppearanceSlot.FacialDetail => options.FacialDetailKeys.Count,
            CharacterAppearanceSlot.Accessory => options.AccessoryKeys.Count,
            _ => throw new ArgumentOutOfRangeException(nameof(slot))
        };
    }

    private void ValidateBuilder(in CharacterBuilderStateComponent builder)
    {
        if (builder.UnspentPoints < 0)
        {
            throw new InvalidDataException("Unspent points must not be negative.");
        }

        if (!IsBaseAttributeValid(builder.BaseStrength) ||
            !IsBaseAttributeValid(builder.BaseDexterity) ||
            !IsBaseAttributeValid(builder.BaseVitality) ||
            !IsBaseAttributeValid(builder.BaseBloodPotency) ||
            !IsBaseAttributeValid(builder.BaseOccultism))
        {
            throw new InvalidDataException("Base attributes are outside the allowed range.");
        }
    }

    private bool IsBaseAttributeValid(int value)
    {
        return value >= MinStartingAttribute && value <= _config.MaxStartingAttribute;
    }

    private static void ClampAllocatedPoints(ref CharacterBuilderStateComponent builder, int pointsToRemove)
    {
        pointsToRemove -= RemovePoints(ref builder.BaseOccultism, pointsToRemove);
        pointsToRemove -= RemovePoints(ref builder.BaseBloodPotency, pointsToRemove);
        pointsToRemove -= RemovePoints(ref builder.BaseVitality, pointsToRemove);
        pointsToRemove -= RemovePoints(ref builder.BaseDexterity, pointsToRemove);
        RemovePoints(ref builder.BaseStrength, pointsToRemove);
    }

    private static int RemovePoints(ref int value, int pointsToRemove)
    {
        var removable = Math.Min(pointsToRemove, value - MinStartingAttribute);
        if (removable <= 0)
        {
            return 0;
        }

        value -= removable;
        return removable;
    }

    private static ref int GetAttribute(
        ref CharacterBuilderStateComponent builder,
        CharacterAttributeSlot slot)
    {
        switch (slot)
        {
            case CharacterAttributeSlot.Strength:
                return ref builder.BaseStrength;
            case CharacterAttributeSlot.Dexterity:
                return ref builder.BaseDexterity;
            case CharacterAttributeSlot.Vitality:
                return ref builder.BaseVitality;
            case CharacterAttributeSlot.BloodPotency:
                return ref builder.BaseBloodPotency;
            case CharacterAttributeSlot.Occultism:
                return ref builder.BaseOccultism;
            default:
                throw new ArgumentOutOfRangeException(nameof(slot));
        }
    }

    private static ref int GetAppearanceIndex(
        ref CharacterAppearanceComponent appearance,
        CharacterAppearanceSlot slot)
    {
        switch (slot)
        {
            case CharacterAppearanceSlot.SkinColor:
                return ref appearance.SkinColorIndex;
            case CharacterAppearanceSlot.HairStyle:
                return ref appearance.HairStyleIndex;
            case CharacterAppearanceSlot.HairColor:
                return ref appearance.HairColorIndex;
            case CharacterAppearanceSlot.EyeColor:
                return ref appearance.EyeColorIndex;
            case CharacterAppearanceSlot.CloakStyle:
                return ref appearance.CloakStyleIndex;
            case CharacterAppearanceSlot.CloakColor:
                return ref appearance.CloakColorIndex;
            default:
                throw new ArgumentOutOfRangeException(nameof(slot));
        }
    }

    private static void SetOrAdd<T>(ArchWorld world, Entity entity, in T component)
        where T : struct
    {
        if (world.Has<T>(entity))
        {
            world.Get<T>(entity) = component;
        }
        else
        {
            world.Add(entity, component);
        }
    }

    private static int Wrap(int value, int modulus)
    {
        if (modulus <= 0)
        {
            throw new InvalidOperationException("Cannot wrap against an empty option set.");
        }

        var result = value % modulus;
        return result < 0 ? result + modulus : result;
    }
}
