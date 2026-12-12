using Arch.Core;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;
using BloodPact.Core.Quests;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Content;

public static class ScenarioBootstrapper
{
    private const string WitchHunterArchetype = "witch_hunter";
    private const string BrazierPropKind = "prop_brazier_lit";
    private const string BloodAltarPropKind = "prop_blood_altar";
    private const float BrazierLightRadius = 3.4f;
    private const float BrazierLightIntensity = 0.55f;
    private const float BloodAltarLightRadius = 2.8f;
    private const float BloodAltarLightIntensity = 0.45f;
    private const float TorchLightRadius = 2.6f;
    private const float TorchLightIntensity = 0.5f;
    private const uint WarmAmberRgba = 0xFFA63BFFu;
    private const uint CrimsonRgba = 0xC71C30FFu;

    public static BootstrapResult CreateSession(ScenarioDefinition scenario)
    {
        ArgumentNullException.ThrowIfNull(scenario);

        var world = new GameplayWorld();
        var entities = world.Entities;

        entities.Create(new MoonCycleComponent
        {
            Phase = scenario.MoonPhase,
            PhaseDurationSeconds = scenario.MoonPhaseDurationSeconds,
            ElapsedInPhaseSeconds = scenario.MoonElapsedInPhaseSeconds
        });

        foreach (var obstacle in scenario.Obstacles)
        {
            entities.Create(
                new PositionComponent { Value = obstacle.Position },
                new AabbColliderComponent { HalfExtents = obstacle.HalfExtents });
        }

        foreach (var prop in scenario.Props)
        {
            var propEntity = entities.Create(
                new PositionComponent { Value = prop.Position },
                new SpriteComponent { TextureKey = prop.Kind },
                new PropComponent { Kind = prop.Kind });

            if (TryGetPropLight(prop.Kind, out var propLight))
            {
                entities.Add(propEntity, propLight);
            }

            if (prop.BlocksMovement)
            {
                entities.Add(propEntity, new AabbColliderComponent { HalfExtents = prop.HalfExtents });
            }
        }

        foreach (var roofZone in scenario.BuildingRoofZones ?? [])
        {
            entities.Create(new BuildingRoofZoneComponent
            {
                BuildingId = roofZone.BuildingId,
                MinX = MathF.Min(roofZone.Min.X, roofZone.Max.X),
                MinY = MathF.Min(roofZone.Min.Y, roofZone.Max.Y),
                MaxX = MathF.Max(roofZone.Min.X, roofZone.Max.X),
                MaxY = MathF.Max(roofZone.Min.Y, roofZone.Max.Y),
                RevealMargin = roofZone.RevealMargin,
                CurrentAlpha = 1f,
                TargetAlpha = 1f,
                Initialized = true
            });
        }

        foreach (var quest in scenario.Quests)
        {
            entities.Create(new QuestComponent
            {
                QuestId = quest.QuestId,
                Title = quest.Title,
                Description = quest.Description,
                ObjectiveType = quest.ObjectiveType,
                State = quest.AutoActivate ? QuestState.Active : QuestState.NotStarted,
                RequiredCount = quest.RequiredCount,
                CurrentCount = 0,
                TargetPosition = quest.TargetPosition,
                TargetRadius = quest.TargetRadius,
                TargetFaction = quest.TargetFaction,
                TargetItemId = quest.TargetId,
                RewardXp = quest.RewardXp,
                RewardGranted = false,
                PrerequisiteQuestId = quest.PrerequisiteQuestId,
                AutoActivate = quest.AutoActivate
            });
        }

        foreach (var npc in scenario.Npcs)
        {
            CreateNpc(entities, npc);
        }

        foreach (var pickup in scenario.Pickups)
        {
            entities.Create(
                new PositionComponent { Value = pickup.Position },
                new SpriteComponent { TextureKey = EntityTextureKeys.ForPickupItem(pickup.ItemId) },
                new QuestItemPickupComponent { ItemId = pickup.ItemId, Collected = false });
        }

        foreach (var enemy in scenario.Enemies)
        {
            CreateEnemy(entities, enemy);
        }

        var player = CreatePlayer(entities, scenario.PlayerSpawn);
        var dialogueSystem = new DialogueSystem(scenario.Dialogues);
        return new BootstrapResult(world, player, dialogueSystem);
    }

    private static Entity CreatePlayer(ArchWorld world, System.Numerics.Vector2 position)
    {
        const float playerSpeed = 4f;
        var entity = world.Create(
            new PositionComponent { Value = position },
            new VelocityComponent(),
            new CircleColliderComponent { Radius = 0.35f },
            new AnimationComponent { State = AnimationState.Idle, Direction = Direction8.South },
            new AnimationClipComponent
            {
                IdleFrameCount = 1,
                WalkFrameCount = 4,
                FrameDuration = 0.14f
            },
            new AttributesComponent
            {
                Strength = 5,
                Dexterity = 4,
                Vitality = 5,
                BloodPotency = 4,
                Occultism = 3,
                UnspentPoints = 0
            },
            new CombatStatsComponent
            {
                BaseMaxHealth = 100f,
                BaseMaxBlood = 100f,
                BaseMeleeDamage = 20f,
                BaseMoveSpeed = playerSpeed,
                BaseDashCooldownSeconds = 0.8f,
                BaseFeedBloodRestored = 35f
            },
            new ExperienceComponent
            {
                Level = 1,
                CurrentXp = 0f,
                XpToNextLevel = ExperienceSystem.CalculateXpToNextLevel(1),
                PendingXp = 0f
            },
            new HealthComponent { Current = 100f, Max = 100f },
            new BloodPoolComponent { Current = 80f, Max = 100f, DecayRate = 0.75f },
            new EquippedPowerComponent
            {
                ActivePower = VampiricPowerId.BloodLance,
                CooldownRemaining = 0f,
                BaseCooldown = 6f,
                BloodCost = 20f
            },
            new BloodFrenzyComponent
            {
                MeleeDamageMultiplier = 1.35f,
                HealthDrainPerSecond = 2f,
                MinimumHealth = 1f
            },
            new PendingDamageComponent(),
            new FactionComponent { Value = Faction.Player },
            new MeleeAttackComponent
            {
                Damage = 20f,
                Range = 2.5f,
                HalfAngleRadians = MathF.PI / 4f,
                CooldownSeconds = 0.45f,
                WindupSeconds = 0.08f,
                ActiveSeconds = 0.12f,
                RecoverySeconds = 0.18f
            },
            new MeleeAttackRequestComponent { Direction = System.Numerics.Vector2.UnitX },
            new DashComponent
            {
                Direction = System.Numerics.Vector2.UnitX,
                Speed = 18f,
                DurationSeconds = 0.16f,
                CooldownSeconds = 0.8f,
                InvulnerabilitySeconds = 0.16f
            },
            new InvulnerabilityComponent(),
            new FeedComponent
            {
                Range = 2.2f,
                BloodRestored = 35f,
                HealthRestored = 20f,
                InvulnerabilitySeconds = 0.4f,
                RecoverySeconds = 0.35f
            },
            new FeedRequestComponent(),
            new VampiricPowersComponent
            {
                AvailableSkillPoints = 0,
                UnlockedPowers = VampiricPowerFlags.None,
                ActivePowerCooldownSeconds = 8f,
                ActivePowerCooldownRemaining = 0f,
                ActivePowerBloodCost = 20f,
                ActivePowerRadius = 2.5f,
                ActivePowerDamage = 30f
            },
            new AttributeAllocationRequestComponent(),
            new PowerUnlockRequestComponent(),
            new DialogueSessionComponent());

        world.Add(entity, new SuspicionComponent
        {
            Current = 0f,
            DecayRatePerSecond = SuspicionSystem.DefaultDecayRatePerSecond,
            HunterSpawnCooldown = SuspicionSystem.HunterSpawnIntervalSeconds,
            AlertTier = 0
        });

        world.Add(entity, new ShadowStealthComponent
        {
            IsInShadows = false,
            StealthDamageMultiplier = ShadowStealthSystem.ShadowDamageMultiplier,
            AggroRadiusMultiplier = ShadowStealthSystem.ShadowAggroRadiusMultiplier
        });

        return entity;
    }

    private static void CreateEnemy(ArchWorld world, EnemySpawnDefinition enemy)
    {
        var entity = world.Create(
            new PositionComponent { Value = enemy.Position },
            new VelocityComponent(),
            new CircleColliderComponent { Radius = 0.35f },
            new SpriteComponent { TextureKey = EntityTextureKeys.ForEnemyArchetype(enemy.Archetype) },
            new AnimationComponent { State = AnimationState.Idle, Direction = Direction8.South },
            new AnimationClipComponent
            {
                IdleFrameCount = 1,
                WalkFrameCount = 4,
                FrameDuration = 0.16f
            },
            new HealthComponent { Current = enemy.MaxHealth, Max = enemy.MaxHealth },
            new PendingDamageComponent(),
            new FactionComponent { Value = enemy.Faction },
            new QuestKillTargetComponent { Faction = enemy.Faction, TargetId = enemy.Id, Archetype = enemy.Archetype, Counted = false },
            new MeleeAttackComponent
            {
                Damage = enemy.MeleeDamage,
                Range = enemy.MeleeRange,
                HalfAngleRadians = enemy.MeleeHalfAngleRadians,
                CooldownSeconds = enemy.MeleeCooldownSeconds,
                WindupSeconds = enemy.MeleeWindupSeconds,
                ActiveSeconds = enemy.MeleeActiveSeconds,
                RecoverySeconds = enemy.MeleeRecoverySeconds
            },
            new MeleeAttackRequestComponent { Direction = -System.Numerics.Vector2.UnitX },
            new StaggerComponent
            {
                HealthThresholdFraction = enemy.StaggerHealthThresholdFraction,
                DurationSeconds = enemy.StaggerDurationSeconds
            },
            new XpRewardComponent { Amount = enemy.XpReward },
            new AiStateComponent
            {
                State = AiState.Patrol,
                HomePosition = enemy.Position,
                PatrolOffset = enemy.PatrolOffset,
                PatrolSpeed = enemy.PatrolSpeed,
                ChaseSpeed = enemy.ChaseSpeed,
                AggroRange = enemy.AggroRange,
                LeashRange = enemy.LeashRange,
                AttackRange = enemy.AttackRange,
                PatrolForward = true
            });

        if (IsHumanoidArchetype(enemy.Archetype))
        {
            world.Add(entity, CreateHumanoidIdentity(
                HumanizeArchetype(enemy.Archetype),
                enemy.Archetype,
                enemy.Gender));
            world.Add(entity, CreateHumanoidAppearance(enemy.Archetype));
        }

        if (IsWitchHunterArchetype(enemy.Archetype))
        {
            world.Add(entity, CreateTorchLight());
        }
    }

    private static bool IsWitchHunterArchetype(string? archetype)
    {
        return archetype is not null &&
               archetype.Contains(WitchHunterArchetype, StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryGetPropLight(string kind, out LightSourceComponent light)
    {
        switch (kind)
        {
            case BrazierPropKind:
                light = new LightSourceComponent
                {
                    Radius = BrazierLightRadius,
                    Intensity = BrazierLightIntensity,
                    ColorRgba = WarmAmberRgba,
                    IsActive = true
                };
                return true;
            case BloodAltarPropKind:
                light = new LightSourceComponent
                {
                    Radius = BloodAltarLightRadius,
                    Intensity = BloodAltarLightIntensity,
                    ColorRgba = CrimsonRgba,
                    IsActive = true
                };
                return true;
            default:
                light = default;
                return false;
        }
    }

    private static LightSourceComponent CreateTorchLight()
    {
        return new LightSourceComponent
        {
            Radius = TorchLightRadius,
            Intensity = TorchLightIntensity,
            ColorRgba = WarmAmberRgba,
            IsActive = true
        };
    }

    private static void CreateNpc(ArchWorld world, NpcSpawnDefinition npc)
    {
        world.Create(
            new PositionComponent { Value = npc.Position },
            new VelocityComponent(),
            new CircleColliderComponent { Radius = 0.35f },
            new AnimationComponent { State = AnimationState.Idle, Direction = Direction8.South },
            new AnimationClipComponent
            {
                IdleFrameCount = 1,
                WalkFrameCount = 4,
                FrameDuration = 0.18f
            },
            new HealthComponent { Current = 100f, Max = 100f },
            new FactionComponent { Value = Faction.Neutral },
            new NpcDialogueComponent
            {
                DialogueId = npc.DialogueId,
                Name = npc.Name,
                InteractRadius = npc.InteractRadius,
                GrantsQuestId = npc.GrantsQuestId
            },
            CreateHumanoidIdentity(npc.Name, npc.Id, npc.Gender),
            CreateHumanoidAppearance(npc.Id));
    }

    /// <summary>
    /// Selects the identity indices for a named humanoid so the shared 32x48
    /// layered look matches the character's role.
    /// </summary>
    private static CharacterIdentityComponent CreateHumanoidIdentity(
        string name,
        string id,
        CharacterGender gender)
    {
        var look = ResolveHumanoidLook(id);
        return new CharacterIdentityComponent
        {
            Name = name,
            BloodlineIndex = 0,
            FlawIndex = -1,
            Gender = gender,
            OutfitIndex = look.Outfit,
            FacialDetailIndex = look.FacialDetail,
            AccessoryIndex = look.Accessory
        };
    }

    private static CharacterAppearanceComponent CreateHumanoidAppearance(string id)
    {
        var look = ResolveHumanoidLook(id);
        return new CharacterAppearanceComponent
        {
            SkinColorIndex = look.SkinColor,
            HairStyleIndex = look.HairStyle,
            HairColorIndex = look.HairColor,
            EyeColorIndex = 0,
            CloakStyleIndex = look.CloakStyle,
            CloakColorIndex = look.CloakColor
        };
    }

    private static HumanoidLook ResolveHumanoidLook(string id)
    {
        // Indices match the configured lists in character_creator.json.
        return id switch
        {
            // trimmed_beard + bone_white hair + covenant_robes
            "elder_marek" => new HumanoidLook(1, 0, 1, 5, 0, 5, 1),
            // braided_crown + silver_circlet on the female silhouette
            "sister_lyra" => new HumanoidLook(0, 4, 1, 2, 1, 1, 3),
            // hunter_attire + inquisitor_hat
            "witch_hunter" => new HumanoidLook(1, 5, 0, 4, 4, 0, 5),
            // high_collar_cape + trimmed_beard captain
            "huntmaster_varr" => new HumanoidLook(2, 1, 0, 3, 3, 1, 0),
            _ => new HumanoidLook(0, 1, 0, 1, 0, 0, 0)
        };
    }

    private readonly record struct HumanoidLook(
        int SkinColor,
        int HairStyle,
        int HairColor,
        byte Outfit,
        byte FacialDetail,
        byte Accessory,
        int CloakStyle,
        int CloakColor = 0);

    private static bool IsHumanoidArchetype(string? archetype)
    {
        return archetype is not null &&
            (archetype.Contains("hunter", StringComparison.OrdinalIgnoreCase) ||
             archetype.Contains("huntmaster", StringComparison.OrdinalIgnoreCase) ||
             archetype.Contains("knight", StringComparison.OrdinalIgnoreCase) ||
             archetype.Contains("guard", StringComparison.OrdinalIgnoreCase));
    }

    private static string HumanizeArchetype(string archetype)
    {
        var buffer = new char[archetype.Length];
        var length = 0;
        var capitalize = true;
        foreach (var character in archetype)
        {
            if (character is '_' or '-')
            {
                if (length > 0 && buffer[length - 1] != ' ')
                {
                    buffer[length++] = ' ';
                }

                capitalize = true;
                continue;
            }

            buffer[length++] = capitalize ? char.ToUpperInvariant(character) : character;
            capitalize = false;
        }

        return new string(buffer, 0, length);
    }
}

public readonly record struct BootstrapResult(GameplayWorld World, Entity Player, DialogueSystem DialogueSystem);
