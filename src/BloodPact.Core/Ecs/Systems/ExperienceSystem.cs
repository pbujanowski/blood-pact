using System.Numerics;
using System.Threading;
using Arch.Core;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Events;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ecs.Systems;

public sealed class ExperienceSystem
{
    public const int MaxLevel = 50;

    private readonly QueryDescription _rewardQuery =
        new QueryDescription().WithAll<HealthComponent, XpRewardComponent>();
    private readonly QueryDescription _experienceQuery =
        new QueryDescription().WithAll<ExperienceComponent>();
    private readonly QueryDescription _grantQuery =
        new QueryDescription().WithAll<ExperienceComponent, AttributesComponent, VampiricPowersComponent>();
    private readonly ForEach _grantRewards;
    private readonly ForEach _applyExperience;
    private ArchWorld? _world;
    private float _xpMultiplier = 1f;
    private int _updateInProgress;

    public ExperienceSystem()
    {
        _grantRewards = GrantRewards;
        _applyExperience = ApplyExperience;
    }

    public GameplayEventBuffer? GameplayEvents { get; set; }

    public static float CalculateXpToNextLevel(int level)
    {
        if (level < 1 || level > MaxLevel)
        {
            throw new ArgumentOutOfRangeException(nameof(level), level, "Level must be between 1 and the maximum level.");
        }

        // Smooth early curve that ramps into late-game grind without integer overflow.
        return (float)(Math.Round((60d + 40d * level) * Math.Pow(1.12d, level - 1), 2));
    }

    public void Update(ArchWorld world, float xpMultiplier = 1f)
    {
        ArgumentNullException.ThrowIfNull(world);

        if (!float.IsFinite(xpMultiplier) || xpMultiplier < 0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(xpMultiplier),
                xpMultiplier,
                "XP multiplier must be finite and non-negative.");
        }

        if (Interlocked.CompareExchange(ref _updateInProgress, 1, 0) != 0)
        {
            throw new InvalidOperationException("Experience system updates cannot overlap.");
        }

        _world = world;
        _xpMultiplier = xpMultiplier;

        try
        {
            world.Query(in _rewardQuery, _grantRewards);
            world.Query(in _experienceQuery, _applyExperience);
        }
        finally
        {
            _world = null;
            Volatile.Write(ref _updateInProgress, 0);
        }
    }

    private void GrantRewards(Entity entity)
    {
        var world = GetActiveWorld();
        var health = world.Get<HealthComponent>(entity);
        ref var reward = ref world.Get<XpRewardComponent>(entity);

        ValidateHealth(health);
        if (!float.IsFinite(reward.Amount) || reward.Amount < 0f)
        {
            throw new InvalidDataException("XP reward must be finite and non-negative.");
        }

        if (reward.Claimed || health.Current > 0f || reward.Amount <= 0f)
        {
            return;
        }

        var grantedXp = reward.Amount * _xpMultiplier;
        if (!float.IsFinite(grantedXp) || grantedXp < 0f)
        {
            throw new InvalidDataException("Granted XP must be finite and non-negative.");
        }

        world.Query(in _grantQuery, (ref ExperienceComponent experience) =>
        {
            ValidateExperience(experience);
            if (experience.Level >= MaxLevel)
            {
                experience.PendingXp = 0f;
                experience.CurrentXp = 0f;
                experience.XpToNextLevel = 0f;
                return;
            }

            var pending = (double)experience.PendingXp + grantedXp;
            if (!double.IsFinite(pending) || pending > float.MaxValue)
            {
                throw new InvalidDataException("Pending XP exceeds the supported range.");
            }

            experience.PendingXp = (float)pending;
        });

        reward.Claimed = true;
    }

    private void ApplyExperience(Entity entity)
    {
        var world = GetActiveWorld();
        ref var experience = ref world.Get<ExperienceComponent>(entity);
        ValidateExperience(experience);

        if (experience.Level >= MaxLevel)
        {
            experience.Level = MaxLevel;
            experience.CurrentXp = 0f;
            experience.XpToNextLevel = 0f;
            experience.PendingXp = 0f;
            return;
        }

        var xpToNext = experience.XpToNextLevel;
        if (xpToNext <= 0f)
        {
            xpToNext = CalculateXpToNextLevel(experience.Level);
            experience.XpToNextLevel = xpToNext;
        }

        var current = (double)experience.CurrentXp + experience.PendingXp;
        experience.PendingXp = 0f;
        var startingLevel = experience.Level;
        var level = experience.Level;
        var unspentAttributes = world.Has<AttributesComponent>(entity)
            ? world.Get<AttributesComponent>(entity).UnspentPoints
            : 0;
        var skillPoints = world.Has<VampiricPowersComponent>(entity)
            ? world.Get<VampiricPowersComponent>(entity).AvailableSkillPoints
            : 0;

        ValidatePointBudget(unspentAttributes);
        ValidatePointBudget(skillPoints);

        while (level < MaxLevel && current + 0.0001d >= xpToNext)
        {
            current -= xpToNext;
            level++;
            unspentAttributes = checked(unspentAttributes + 1);
            skillPoints = checked(skillPoints + 1);
            xpToNext = level < MaxLevel ? CalculateXpToNextLevel(level) : 0f;
        }

        if (level >= MaxLevel)
        {
            level = MaxLevel;
            current = 0d;
            xpToNext = 0f;
        }

        if (!double.IsFinite(current) || current < 0d || current > float.MaxValue)
        {
            throw new InvalidDataException("Current XP must be finite and within bounds.");
        }

        experience.Level = level;
        experience.CurrentXp = (float)current;
        experience.XpToNextLevel = xpToNext;

        if (level > startingLevel)
        {
            var eventPosition = world.Has<PositionComponent>(entity)
                ? world.Get<PositionComponent>(entity).Value
                : Vector2.Zero;
            GameplayEvents?.Enqueue(
                GameplayEventType.LevelUp,
                eventPosition,
                level,
                entity.Id);
        }

        if (world.Has<AttributesComponent>(entity))
        {
            ref var attributes = ref world.Get<AttributesComponent>(entity);
            ValidateAttributes(attributes);
            attributes.UnspentPoints = unspentAttributes;
        }

        if (world.Has<VampiricPowersComponent>(entity))
        {
            ref var powers = ref world.Get<VampiricPowersComponent>(entity);
            ValidatePowers(powers);
            powers.AvailableSkillPoints = skillPoints;
        }
    }

    private ArchWorld GetActiveWorld()
    {
        return _world ?? throw new InvalidOperationException("The experience query is not active.");
    }

    private static void ValidateExperience(ExperienceComponent experience)
    {
        if (experience.Level < 1 ||
            experience.Level > MaxLevel ||
            !float.IsFinite(experience.CurrentXp) ||
            !float.IsFinite(experience.XpToNextLevel) ||
            !float.IsFinite(experience.PendingXp) ||
            experience.CurrentXp < 0f ||
            experience.XpToNextLevel < 0f ||
            experience.PendingXp < 0f ||
            (experience.Level < MaxLevel && experience.XpToNextLevel <= 0f) ||
            (experience.Level == MaxLevel && (experience.XpToNextLevel != 0f || experience.CurrentXp != 0f)) ||
            (experience.XpToNextLevel > 0f && experience.CurrentXp >= experience.XpToNextLevel + 0.001f))
        {
            throw new InvalidDataException("Experience values must be finite and within configured bounds.");
        }
    }

    private static void ValidateAttributes(AttributesComponent attributes)
    {
        if (attributes.Strength < 0 || attributes.Dexterity < 0 || attributes.Vitality < 0 ||
            attributes.BloodPotency < 0 || attributes.Occultism < 0 || attributes.UnspentPoints < 0)
        {
            throw new InvalidDataException("Attribute values must be non-negative.");
        }
    }

    private static void ValidatePowers(VampiricPowersComponent powers)
    {
        if (powers.AvailableSkillPoints < 0 ||
            !float.IsFinite(powers.ActivePowerCooldownSeconds) ||
            !float.IsFinite(powers.ActivePowerCooldownRemaining) ||
            !float.IsFinite(powers.ActivePowerBloodCost) ||
            !float.IsFinite(powers.ActivePowerRadius) ||
            !float.IsFinite(powers.ActivePowerDamage) ||
            powers.ActivePowerCooldownSeconds < 0f ||
            powers.ActivePowerCooldownRemaining < 0f ||
            powers.ActivePowerBloodCost < 0f ||
            powers.ActivePowerRadius < 0f ||
            powers.ActivePowerDamage < 0f)
        {
            throw new InvalidDataException("Vampiric power values must be finite and non-negative.");
        }
    }

    private static void ValidatePointBudget(int points)
    {
        if (points < 0)
        {
            throw new InvalidDataException("Point budgets must be non-negative.");
        }
    }

    private static void ValidateHealth(HealthComponent health)
    {
        if (!float.IsFinite(health.Current) ||
            !float.IsFinite(health.Max) ||
            health.Max <= 0f ||
            health.Current < 0f ||
            health.Current > health.Max)
        {
            throw new InvalidDataException("Health must have a finite maximum and a current value within its bounds.");
        }
    }
}
