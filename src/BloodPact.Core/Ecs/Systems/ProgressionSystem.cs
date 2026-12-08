using System.Threading;
using Arch.Core;
using BloodPact.Core.Ecs.Components;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ecs.Systems;

public sealed class ProgressionSystem
{
    public const int AttributePointCap = 99;
    public const float XpPerLevelMultiplier = 0.08f;

    private static readonly VampiricPowerDefinition[] PowerDefinitions =
    [
        new(VampiricPowerFlags.BloodLance, VampiricBranch.Crimson, "Blood Lance", 1, VampiricPowerFlags.None),
        new(VampiricPowerFlags.CrimsonNova, VampiricBranch.Crimson, "Crimson Nova", 2, VampiricPowerFlags.BloodLance),
        new(VampiricPowerFlags.LifeDrainAura, VampiricBranch.Crimson, "Life Drain Aura", 2, VampiricPowerFlags.CrimsonNova),
        new(VampiricPowerFlags.MistStep, VampiricBranch.Shadow, "Mist Step", 1, VampiricPowerFlags.None),
        new(VampiricPowerFlags.BatSwarm, VampiricBranch.Shadow, "Bat Swarm", 2, VampiricPowerFlags.MistStep),
        new(VampiricPowerFlags.ShadowCloak, VampiricBranch.Shadow, "Shadow Cloak", 2, VampiricPowerFlags.BatSwarm),
        new(VampiricPowerFlags.ClawsFrenzy, VampiricBranch.Beast, "Claws Frenzy", 1, VampiricPowerFlags.None),
        new(VampiricPowerFlags.WolfSprint, VampiricBranch.Beast, "Wolf Sprint", 2, VampiricPowerFlags.ClawsFrenzy),
        new(VampiricPowerFlags.FearHowl, VampiricBranch.Beast, "Fear Howl", 2, VampiricPowerFlags.WolfSprint)
    ];

    private readonly QueryDescription _progressionQuery =
        new QueryDescription().WithAll<
            AttributesComponent,
            CombatStatsComponent,
            ExperienceComponent,
            HealthComponent,
            BloodPoolComponent,
            MeleeAttackComponent,
            DashComponent,
            FeedComponent,
            VampiricPowersComponent>();
    private readonly ForEach _applyProgression;
    private ArchWorld? _world;
    private int _updateInProgress;

    public ProgressionSystem()
    {
        _applyProgression = ApplyProgression;
    }

    public static IReadOnlyList<VampiricPowerDefinition> GetPowerDefinitions() => PowerDefinitions;

    public static bool TryGetPowerDefinition(
        VampiricPowerFlags power,
        out VampiricPowerDefinition definition)
    {
        for (var i = 0; i < PowerDefinitions.Length; i++)
        {
            if (PowerDefinitions[i].Flag == power)
            {
                definition = PowerDefinitions[i];
                return true;
            }
        }

        definition = default;
        return false;
    }

    public static int GetPowerCost(VampiricPowerFlags power)
    {
        return TryGetPowerDefinition(power, out var definition)
            ? definition.Cost
            : throw new InvalidDataException("Vampiric power is unknown.");
    }

    public static VampiricPowerFlags GetPrerequisite(VampiricPowerFlags power)
    {
        return TryGetPowerDefinition(power, out var definition)
            ? definition.Prerequisite
            : throw new InvalidDataException("Vampiric power is unknown.");
    }

    public void Update(ArchWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);

        if (Interlocked.CompareExchange(ref _updateInProgress, 1, 0) != 0)
        {
            throw new InvalidOperationException("Progression system updates cannot overlap.");
        }

        _world = world;
        try
        {
            world.Query(in _progressionQuery, _applyProgression);
        }
        finally
        {
            _world = null;
            Volatile.Write(ref _updateInProgress, 0);
        }
    }

    private void ApplyProgression(Entity entity)
    {
        var world = GetActiveWorld();
        ref var attributes = ref world.Get<AttributesComponent>(entity);
        ref var stats = ref world.Get<CombatStatsComponent>(entity);
        ref var experience = ref world.Get<ExperienceComponent>(entity);
        ref var health = ref world.Get<HealthComponent>(entity);
        ref var blood = ref world.Get<BloodPoolComponent>(entity);
        ref var melee = ref world.Get<MeleeAttackComponent>(entity);
        ref var dash = ref world.Get<DashComponent>(entity);
        ref var feed = ref world.Get<FeedComponent>(entity);
        ref var powers = ref world.Get<VampiricPowersComponent>(entity);

        ValidateAttributes(attributes);
        ValidateStats(stats);
        ValidateExperience(experience);
        ValidateHealth(health);
        ValidateBlood(blood);
        ValidateMelee(melee);
        ValidateDash(dash);
        ValidateFeed(feed);
        ValidatePowers(powers);

        ApplyAttributeAllocation(world, entity, ref attributes);
        ApplyPowerUnlock(world, entity, ref powers);

        var maxHealth = stats.BaseMaxHealth + attributes.Vitality * 12f;
        var maxBlood = stats.BaseMaxBlood + attributes.BloodPotency * 8f;
        var moveSpeed = stats.BaseMoveSpeed + attributes.Dexterity * 0.12f;
        var meleeDamage = stats.BaseMeleeDamage + attributes.Strength * 2.5f + attributes.BloodPotency * 0.75f;
        var dashCooldown = MathF.Max(0.15f, stats.BaseDashCooldownSeconds * (1f - Math.Min(0.6f, attributes.Dexterity * 0.03f)));
        var feedBloodRestored = stats.BaseFeedBloodRestored + attributes.BloodPotency * 2f;
        var cooldownReduction = Math.Clamp(attributes.Occultism * 0.02f, 0f, 0.6f);
        var bloodMagicMultiplier = 1f + attributes.BloodPotency * 0.03f + attributes.Occultism * 0.05f;
        var xpToNext = experience.Level >= ExperienceSystem.MaxLevel
            ? 0f
            : (experience.XpToNextLevel > 0f
                ? experience.XpToNextLevel
                : ExperienceSystem.CalculateXpToNextLevel(experience.Level) * (1f + (experience.Level - 1) * XpPerLevelMultiplier));

        maxHealth = MathF.Max(1f, maxHealth);
        maxBlood = MathF.Max(1f, maxBlood);

        health.Max = maxHealth;
        health.Current = Math.Clamp(health.Current, 0f, maxHealth);
        blood.Max = maxBlood;
        blood.Current = Math.Clamp(blood.Current, 0f, maxBlood);
        melee.Damage = MathF.Max(0.1f, meleeDamage);
        dash.CooldownSeconds = dashCooldown;
        dash.CooldownRemaining = MathF.Min(dash.CooldownRemaining, dash.CooldownSeconds);
        feed.BloodRestored = MathF.Max(0f, feedBloodRestored);

        stats.EffectiveMoveSpeed = MathF.Max(0.1f, moveSpeed);
        stats.CooldownReductionFraction = cooldownReduction;
        stats.BloodMagicDamageMultiplier = bloodMagicMultiplier;
        experience.XpToNextLevel = xpToNext;
        if (experience.Level >= ExperienceSystem.MaxLevel)
        {
            experience.CurrentXp = 0f;
            experience.PendingXp = 0f;
        }
        else
        {
            experience.CurrentXp = Math.Clamp(experience.CurrentXp, 0f, MathF.Max(0f, xpToNext - 0.001f));
        }
    }

    private static void ApplyAttributeAllocation(
        ArchWorld world,
        Entity entity,
        ref AttributesComponent attributes)
    {
        if (!world.Has<AttributeAllocationRequestComponent>(entity))
        {
            return;
        }

        ref var request = ref world.Get<AttributeAllocationRequestComponent>(entity);
        if (!request.HasRequest)
        {
            return;
        }

        request.HasRequest = false;
        if (attributes.UnspentPoints <= 0)
        {
            return;
        }

        switch (request.Attribute)
        {
            case AttributeKind.Strength:
                if (attributes.Strength < AttributePointCap) { attributes.Strength++; attributes.UnspentPoints--; }
                break;
            case AttributeKind.Dexterity:
                if (attributes.Dexterity < AttributePointCap) { attributes.Dexterity++; attributes.UnspentPoints--; }
                break;
            case AttributeKind.Vitality:
                if (attributes.Vitality < AttributePointCap) { attributes.Vitality++; attributes.UnspentPoints--; }
                break;
            case AttributeKind.BloodPotency:
                if (attributes.BloodPotency < AttributePointCap) { attributes.BloodPotency++; attributes.UnspentPoints--; }
                break;
            case AttributeKind.Occultism:
                if (attributes.Occultism < AttributePointCap) { attributes.Occultism++; attributes.UnspentPoints--; }
                break;
            default:
                throw new InvalidDataException("Requested attribute is invalid.");
        }
    }

    private static void ApplyPowerUnlock(
        ArchWorld world,
        Entity entity,
        ref VampiricPowersComponent powers)
    {
        if (!world.Has<PowerUnlockRequestComponent>(entity))
        {
            return;
        }

        ref var request = ref world.Get<PowerUnlockRequestComponent>(entity);
        if (!request.HasRequest)
        {
            return;
        }

        request.HasRequest = false;
        if (!TryGetPowerDefinition(request.Power, out var definition))
        {
            throw new InvalidDataException("Requested vampiric power is unknown.");
        }

        if ((powers.UnlockedPowers & definition.Flag) != 0)
        {
            return;
        }

        if (definition.Prerequisite != VampiricPowerFlags.None &&
            (powers.UnlockedPowers & definition.Prerequisite) == 0)
        {
            return;
        }

        if (powers.AvailableSkillPoints < definition.Cost)
        {
            return;
        }

        powers.UnlockedPowers |= definition.Flag;
        powers.AvailableSkillPoints -= definition.Cost;
    }

    private static void ValidateAttributes(AttributesComponent attributes)
    {
        if (attributes.Strength < 0 || attributes.Dexterity < 0 || attributes.Vitality < 0 ||
            attributes.BloodPotency < 0 || attributes.Occultism < 0 || attributes.UnspentPoints < 0)
        {
            throw new InvalidDataException("Attribute values must be non-negative.");
        }
    }

    private static void ValidateStats(CombatStatsComponent stats)
    {
        if (!float.IsFinite(stats.BaseMaxHealth) || !float.IsFinite(stats.BaseMaxBlood) ||
            !float.IsFinite(stats.BaseMeleeDamage) || !float.IsFinite(stats.BaseMoveSpeed) ||
            !float.IsFinite(stats.BaseDashCooldownSeconds) || !float.IsFinite(stats.BaseFeedBloodRestored) ||
            !float.IsFinite(stats.EffectiveMoveSpeed) || !float.IsFinite(stats.CooldownReductionFraction) ||
            !float.IsFinite(stats.BloodMagicDamageMultiplier) ||
            stats.BaseMaxHealth <= 0f || stats.BaseMaxBlood <= 0f || stats.BaseMeleeDamage <= 0f ||
            stats.BaseMoveSpeed <= 0f || stats.BaseDashCooldownSeconds < 0f || stats.BaseFeedBloodRestored < 0f)
        {
            throw new InvalidDataException("Combat stat values must be finite and valid.");
        }
    }

    private static void ValidateExperience(ExperienceComponent experience)
    {
        if (experience.Level < 1 || experience.Level > ExperienceSystem.MaxLevel ||
            !float.IsFinite(experience.CurrentXp) || !float.IsFinite(experience.XpToNextLevel) ||
            !float.IsFinite(experience.PendingXp) || experience.CurrentXp < 0f ||
            experience.XpToNextLevel < 0f || experience.PendingXp < 0f)
        {
            throw new InvalidDataException("Experience values must be finite and non-negative.");
        }
    }

    private static void ValidateHealth(HealthComponent health)
    {
        if (!float.IsFinite(health.Current) || !float.IsFinite(health.Max) || health.Max <= 0f ||
            health.Current < 0f || health.Current > health.Max)
        {
            throw new InvalidDataException("Health must be finite and within bounds.");
        }
    }

    private static void ValidateBlood(BloodPoolComponent blood)
    {
        if (!float.IsFinite(blood.Current) || !float.IsFinite(blood.Max) || !float.IsFinite(blood.DecayRate) ||
            blood.Max <= 0f || blood.DecayRate < 0f || blood.Current < 0f || blood.Current > blood.Max)
        {
            throw new InvalidDataException("Blood pool must be finite and within bounds.");
        }
    }

    private static void ValidateMelee(MeleeAttackComponent attack)
    {
        if (!float.IsFinite(attack.Damage) || attack.Damage <= 0f || !float.IsFinite(attack.Range) || attack.Range <= 0f)
        {
            throw new InvalidDataException("Melee attack values must be finite and valid.");
        }
    }

    private static void ValidateDash(DashComponent dash)
    {
        if (!float.IsFinite(dash.CooldownSeconds) || dash.CooldownSeconds < 0f ||
            !float.IsFinite(dash.CooldownRemaining) || dash.CooldownRemaining < 0f)
        {
            throw new InvalidDataException("Dash cooldown values must be finite and non-negative.");
        }
    }

    private static void ValidateFeed(FeedComponent feed)
    {
        if (!float.IsFinite(feed.BloodRestored) || feed.BloodRestored < 0f)
        {
            throw new InvalidDataException("Feed values must be finite and non-negative.");
        }
    }

    private static void ValidatePowers(VampiricPowersComponent powers)
    {
        if (powers.AvailableSkillPoints < 0)
        {
            throw new InvalidDataException("Skill points must be non-negative.");
        }
    }

    private ArchWorld GetActiveWorld()
    {
        return _world ?? throw new InvalidOperationException("The progression query is not active.");
    }
}
