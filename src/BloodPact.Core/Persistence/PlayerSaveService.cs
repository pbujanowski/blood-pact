using System.Text.Json;
using Arch.Core;
using BloodPact.Core.CharacterCreation;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Persistence;

public sealed class PlayerSaveService
{
    public const int CurrentSaveVersion = 1;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    private readonly CharacterCreatorConfig _config;

    public PlayerSaveService(CharacterCreatorConfig config)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
    }

    public WorldSaveDto CaptureWorldSave(ArchWorld gameplayWorld, Entity playerEntity, string scenarioId = "prologue")
    {
        ArgumentNullException.ThrowIfNull(gameplayWorld);
        if (!gameplayWorld.IsAlive(playerEntity))
        {
            throw new ArgumentException("Player entity must be alive.", nameof(playerEntity));
        }

        if (!gameplayWorld.Has<CharacterIdentityComponent>(playerEntity) ||
            !gameplayWorld.Has<CharacterAppearanceComponent>(playerEntity) ||
            !gameplayWorld.Has<AttributesComponent>(playerEntity))
        {
            throw new InvalidOperationException("Player entity is missing required character components.");
        }

        var identity = gameplayWorld.Get<CharacterIdentityComponent>(playerEntity);
        var appearance = gameplayWorld.Get<CharacterAppearanceComponent>(playerEntity);
        var attributes = gameplayWorld.Get<AttributesComponent>(playerEntity);

        var blood = gameplayWorld.Has<BloodPoolComponent>(playerEntity)
            ? gameplayWorld.Get<BloodPoolComponent>(playerEntity)
            : new BloodPoolComponent
            {
                Current = CharacterCreationSystem.BaseBloodPoolMax,
                Max = CharacterCreationSystem.BaseBloodPoolMax,
                DecayRate = CharacterCreationSystem.DefaultBloodDecayRate
            };

        var unlockedPowers = gameplayWorld.Has<VampiricPowersComponent>(playerEntity)
            ? (uint)gameplayWorld.Get<VampiricPowersComponent>(playerEntity).UnlockedPowers
            : 0u;

        var playerDto = new PlayerSaveDto(
            identity.Name,
            identity.BloodlineIndex,
            identity.FlawIndex,
            new CharacterAppearanceSaveDto(
                appearance.SkinColorIndex,
                appearance.HairStyleIndex,
                appearance.HairColorIndex,
                appearance.EyeColorIndex,
                appearance.CloakStyleIndex,
                appearance.CloakColorIndex),
            new PlayerAttributesSaveDto(
                attributes.Strength,
                attributes.Dexterity,
                attributes.Vitality,
                attributes.BloodPotency,
                attributes.Occultism,
                attributes.UnspentPoints),
            blood.Current,
            blood.Max,
            blood.DecayRate,
            unlockedPowers,
            identity.Gender,
            identity.OutfitIndex,
            identity.FacialDetailIndex,
            identity.AccessoryIndex);

        return new WorldSaveDto(
            CurrentSaveVersion,
            string.IsNullOrWhiteSpace(scenarioId) ? "prologue" : scenarioId.Trim(),
            playerDto);
    }

    public void RestorePlayer(ArchWorld gameplayWorld, Entity playerEntity, WorldSaveDto save)
    {
        ArgumentNullException.ThrowIfNull(gameplayWorld);
        ArgumentNullException.ThrowIfNull(save);
        if (!gameplayWorld.IsAlive(playerEntity))
        {
            throw new ArgumentException("Player entity must be alive.", nameof(playerEntity));
        }

        ValidateSave(save);
        var player = save.Player;

        if (!CharacterCreationSystem.TryNormalizeName(player.Name, out var normalizedName))
        {
            throw new InvalidDataException($"Saved character name '{player.Name}' is invalid.");
        }

        var bloodline = _config.Bloodlines[player.BloodlineIndex];
        var startingPower = CharacterCreationSystem.ResolveStartingPowerFlag(bloodline.StartingPowerId);

        SetOrAdd(gameplayWorld, playerEntity, new CharacterIdentityComponent
        {
            Name = normalizedName,
            BloodlineIndex = player.BloodlineIndex,
            FlawIndex = player.FlawIndex,
            Gender = player.Gender == CharacterGender.Female ? CharacterGender.Female : CharacterGender.Male,
            OutfitIndex = (byte)WrapIndex(player.OutfitIndex, _config.AppearanceOptions.OutfitStyleKeys.Count),
            FacialDetailIndex = (byte)WrapIndex(player.FacialDetailIndex, _config.AppearanceOptions.FacialDetailKeys.Count),
            AccessoryIndex = (byte)WrapIndex(player.AccessoryIndex, _config.AppearanceOptions.AccessoryKeys.Count)
        });

        var options = _config.AppearanceOptions;
        SetOrAdd(gameplayWorld, playerEntity, new CharacterAppearanceComponent
        {
            SkinColorIndex = WrapIndex(player.Appearance.SkinColorIndex, options.SkinTones.Count),
            HairStyleIndex = WrapIndex(player.Appearance.HairStyleIndex, options.HairStyleKeys.Count),
            HairColorIndex = WrapIndex(player.Appearance.HairColorIndex, options.HairColors.Count),
            EyeColorIndex = WrapIndex(player.Appearance.EyeColorIndex, options.EyeColors.Count),
            CloakStyleIndex = WrapIndex(player.Appearance.CloakStyleIndex, options.CloakStyleKeys.Count),
            CloakColorIndex = WrapIndex(player.Appearance.CloakColorIndex, options.CloakColors.Count)
        });

        var attributes = new AttributesComponent
        {
            Strength = player.Attributes.Strength,
            Dexterity = player.Attributes.Dexterity,
            Vitality = player.Attributes.Vitality,
            BloodPotency = player.Attributes.BloodPotency,
            Occultism = player.Attributes.Occultism,
            UnspentPoints = Math.Max(0, player.Attributes.UnspentPoints)
        };
        SetOrAdd(gameplayWorld, playerEntity, attributes);

        var flawMultiplier = player.FlawIndex >= 0
            ? CharacterCreationSystem.GetFlawBloodPoolMultiplier(_config.DarkFlaws[player.FlawIndex].PenaltyModifierId)
            : 1f;
        var expectedMaxBlood = MathF.Max(
            1f,
            (CharacterCreationSystem.BaseBloodPoolMax + attributes.BloodPotency * CharacterCreationSystem.BloodPerPotency) * flawMultiplier);

        var restoredMaxBlood = player.MaxBlood > 0f ? player.MaxBlood : expectedMaxBlood;
        var restoredCurrentBlood = Math.Clamp(player.CurrentBlood, 0f, restoredMaxBlood);
        var restoredDecayRate = player.BloodDecayRate > 0f
            ? player.BloodDecayRate
            : CharacterCreationSystem.DefaultBloodDecayRate;

        SetOrAdd(gameplayWorld, playerEntity, new BloodPoolComponent
        {
            Current = restoredCurrentBlood,
            Max = restoredMaxBlood,
            DecayRate = restoredDecayRate
        });

        var combinedPowers = ((VampiricPowerFlags)player.UnlockedPowerFlags) | startingPower;
        if (gameplayWorld.Has<VampiricPowersComponent>(playerEntity))
        {
            gameplayWorld.Get<VampiricPowersComponent>(playerEntity).UnlockedPowers |= combinedPowers;
        }
        else
        {
            SetOrAdd(gameplayWorld, playerEntity, new VampiricPowersComponent
            {
                UnlockedPowers = combinedPowers
            });
        }
    }

    public string Serialize(WorldSaveDto save)
    {
        ArgumentNullException.ThrowIfNull(save);
        ValidateSave(save);
        return JsonSerializer.Serialize(save, SerializerOptions);
    }

    public WorldSaveDto Deserialize(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        var save = JsonSerializer.Deserialize<WorldSaveDto>(json, SerializerOptions)
            ?? throw new JsonException("Save JSON must contain a valid save object.");

        try
        {
            ValidateSave(save);
        }
        catch (InvalidDataException ex)
        {
            throw new JsonException("Save JSON contains invalid save data.", ex);
        }

        return save;
    }

    private void ValidateSave(WorldSaveDto save)
    {
        if (save.Version < 1)
        {
            throw new InvalidDataException($"Unsupported save version {save.Version}.");
        }

        if (save.Player is null)
        {
            throw new InvalidDataException("Save data must contain a Player object.");
        }

        if (save.Player.Appearance is null)
        {
            throw new InvalidDataException("Save data must contain Player.Appearance.");
        }

        if (save.Player.Attributes is null)
        {
            throw new InvalidDataException("Save data must contain Player.Attributes.");
        }

        if (save.Player.BloodlineIndex < 0 || save.Player.BloodlineIndex >= _config.Bloodlines.Count)
        {
            throw new InvalidDataException($"Saved bloodline index {save.Player.BloodlineIndex} is out of range.");
        }

        if (save.Player.FlawIndex < -1 || save.Player.FlawIndex >= _config.DarkFlaws.Count)
        {
            throw new InvalidDataException($"Saved dark flaw index {save.Player.FlawIndex} is out of range.");
        }

        if (!CharacterCreationSystem.IsValidName(save.Player.Name))
        {
            throw new InvalidDataException($"Saved character name '{save.Player.Name}' is invalid.");
        }
    }

    private static int WrapIndex(int index, int count)
    {
        if (count <= 0) return 0;
        var wrapped = index % count;
        return wrapped < 0 ? wrapped + count : wrapped;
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
}
