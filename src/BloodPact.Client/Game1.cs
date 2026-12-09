using Arch.Core;
using BloodPact.Client.Input;
using BloodPact.Client.Rendering;
using BloodPact.Client.Settings;
using BloodPact.Core.App;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;
using BloodPact.Core.Input;
using BloodPact.Core.Quests;
using BloodPact.Core.Settings;
using BloodPact.Core.TopDown;
using BloodPact.Core.Ui;
using BloodPact.Core.Ui.Components;
using BloodPact.Core.Ui.Systems;
using BloodPact.Data;
using Microsoft.Xna.Framework;
using NumericsVector2 = System.Numerics.Vector2;

namespace BloodPact.Client;

public sealed class Game1 : Game
{
    private static readonly NumericsVector2 TileSize = new(32f, 32f);
    private const float PlayerSpeed = 4f;

    private readonly GraphicsDeviceManager _graphics;
    private readonly MonoGameInputService _inputService = new();
    private readonly FollowCamera _camera = new();
    private readonly JsonSettingsStore _settingsStore = new(JsonSettingsStore.GetDefaultPath());
    private GameplayWorld _gameplayWorld = new();
    private readonly UiWorld _uiWorld = new();

    private readonly MoonCycleSystem _moonCycleSystem = new();
    private readonly BloodPoolSystem _bloodPoolSystem = new();
    private readonly BloodFrenzySystem _bloodFrenzySystem = new();
    private readonly EnemyAiSystem _enemyAiSystem = new();
    private readonly DashSystem _dashSystem = new();
    private readonly AnimationSystem _animationSystem = new();
    private readonly CollisionSystem _collisionSystem = new();
    private readonly MovementSystem _movementSystem = new();
    private readonly MeleeAttackSystem _meleeAttackSystem = new();
    private readonly FeedSystem _feedSystem = new();
    private readonly DamageSystem _damageSystem = new();
    private readonly StaggerSystem _staggerSystem = new();
    private readonly ExperienceSystem _experienceSystem = new();
    private readonly ProgressionSystem _progressionSystem = new();
    private readonly QuestSystem _questSystem = new();
    private DialogueSystem? _dialogueSystem;
    private readonly UiLayoutSystem _uiLayoutSystem = new();
    private readonly UiNavigationSystem _uiNavigationSystem = new();
    private readonly HudSyncSystem _hudSyncSystem = new();
    private ProgressionMenuSystem? _progressionMenuSystem;
    private QuestDialogueUiSystem? _questDialogueUiSystem;
    private FlowMenuSystem? _flowMenuSystem;
    private GameFlowStateMachine _flow = new();

    private Entity _player;
    private bool _hasSession;
    private TopDownMapRenderer? _mapRenderer;
    private UiRenderer? _uiRenderer;

    public Game1()
    {
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = 1280,
            PreferredBackBufferHeight = 720
        };

        Content.RootDirectory = "Content";
        IsMouseVisible = true;
    }

    protected override void Initialize()
    {
        Window.Title = "Blood Pact";

        var settings = _settingsStore.Load();
        _flow = new GameFlowStateMachine(settings);
        ApplySettings(settings, applyWindowMode: true);

        HudBuilder.CreateHud(_uiWorld);
        SetHudVisible(false);
        var characterSheet = ProgressionMenuBuilder.CreateCharacterSheet(_uiWorld);
        var powerTree = ProgressionMenuBuilder.CreatePowerTree(_uiWorld);
        _progressionMenuSystem = new ProgressionMenuSystem(characterSheet, powerTree);
        _questDialogueUiSystem = new QuestDialogueUiSystem(
            QuestDialogueUiBuilder.CreateQuestLog(_uiWorld),
            QuestDialogueUiBuilder.CreateDialogue(_uiWorld));
        _flowMenuSystem = new FlowMenuSystem(
            FlowMenuBuilder.CreateMainMenu(_uiWorld),
            FlowMenuBuilder.CreatePauseMenu(_uiWorld),
            FlowMenuBuilder.CreateOptionsMenu(_uiWorld));

        base.Initialize();
    }

    protected override void LoadContent()
    {
        _mapRenderer = new TopDownMapRenderer(GraphicsDevice);
        _uiRenderer = new UiRenderer(GraphicsDevice);
        base.LoadContent();
    }

    protected override void Update(GameTime gameTime)
    {
        _inputService.Update();
        var elapsedSeconds = (float)gameTime.ElapsedGameTime.TotalSeconds;
        var input = _inputService.Current;

        var pausePressed = (input.PressedActions & GameAction.Pause) != 0;
        var uiCancelPressed = (input.PressedActions & GameAction.UiCancel) != 0;
        var inGameMenuOpen = _progressionMenuSystem?.VisibleScreen != UiScreen.None;
        var dialogueActive = _hasSession && IsDialogueActive(_gameplayWorld.Entities);

        if (_flow.State == GameFlowState.Playing && pausePressed && !inGameMenuOpen && !dialogueActive)
        {
            _flow.Pause();
        }
        else if (_flow.State == GameFlowState.Paused && _flow.ActiveMenu == MenuScreen.PauseMenu &&
                 (pausePressed || uiCancelPressed))
        {
            _flow.Resume();
        }

        if (_flow.IsGameplayActive && _hasSession)
        {
            UpdateGameplay(elapsedSeconds, input);
        }
        else if (_hasSession)
        {
            // Keep camera/zoom/progression responsive when paused in-game menus.
            UpdatePausedSession(elapsedSeconds, input);
        }

        _flowMenuSystem?.Update(_uiWorld.Entities, _flow, input);
        var uiScale = _flow.Settings.Video.UiScalePercent / 100f;
        var layoutWidth = GraphicsDevice.Viewport.Width / uiScale;
        var layoutHeight = GraphicsDevice.Viewport.Height / uiScale;
        _uiLayoutSystem.Update(_uiWorld.Entities, layoutWidth, layoutHeight);

        var scaledInput = ScaleInputForUi(input, uiScale);
        _uiNavigationSystem.Update(_uiWorld.Entities, scaledInput);

        if (_flow.IsGameplayActive && _hasSession)
        {
            _progressionMenuSystem?.ConsumeClicks(_uiWorld.Entities, _gameplayWorld.Entities, _player);
        }

        var before = _flow.Settings;
        var updated = _flowMenuSystem?.ConsumeClicks(_uiWorld.Entities, _flow) ?? before;
        if (!ReferenceEquals(before, updated) && before != updated)
        {
            ApplySettings(updated, applyWindowMode: true);
            SaveSettings(updated);
        }

        HandleFlowRequests();

        base.Update(gameTime);
    }

    private void UpdateGameplay(float elapsedSeconds, InputFrame input)
    {
        var world = _gameplayWorld.Entities;
        var menuOpen = _progressionMenuSystem?.VisibleScreen != UiScreen.None;
        var dialogueActive = IsDialogueActive(world);
        var dialogueConsumedInput = false;

        if (!menuOpen)
        {
            dialogueConsumedInput = HandleDialogueInput(world, input, dialogueActive);
            dialogueActive = IsDialogueActive(world);
        }

        var gameplayPaused = menuOpen || dialogueActive;
        if (!gameplayPaused)
        {
            _moonCycleSystem.Update(world, elapsedSeconds);
            _bloodPoolSystem.Update(world, elapsedSeconds);
            _bloodFrenzySystem.Update(world, elapsedSeconds);
            _enemyAiSystem.Update(world, elapsedSeconds);

            if (!dialogueConsumedInput)
            {
                UpdatePlayerInput(world, input);
            }
            else
            {
                world.Set(_player, new VelocityComponent());
            }

            _dashSystem.Update(world, elapsedSeconds);

            var playerDash = world.Get<DashComponent>(_player);
            var playerIsDashing = playerDash.RemainingSeconds > 0f;
            if (playerIsDashing)
            {
                world.Set(_player, new VelocityComponent { Value = playerDash.Direction * playerDash.Speed });
            }

            _animationSystem.Update(world, elapsedSeconds);

            if (playerIsDashing)
            {
                world.Set(_player, new VelocityComponent());
            }

            _collisionSystem.Update(world, elapsedSeconds);
            _movementSystem.Update(world, elapsedSeconds);

            var playerPosition = ClampToMapBounds(world.Get<PositionComponent>(_player).Value);
            world.Set(_player, new PositionComponent { Value = playerPosition });

            UpdateCamera(playerPosition, input, elapsedSeconds);

            _meleeAttackSystem.Update(world, elapsedSeconds);
            _feedSystem.Update(world, elapsedSeconds);
            _damageSystem.Update(world);
            _staggerSystem.Update(world, elapsedSeconds);
            _experienceSystem.Update(world, MoonCycleSystem.GetActiveModifiers(world).XpGainMultiplier);
            _questSystem.Update(world, _player);
            _progressionSystem.Update(world);
        }
        else
        {
            var playerPosition = ClampToMapBounds(world.Get<PositionComponent>(_player).Value);
            UpdateCamera(playerPosition, input, elapsedSeconds);
            _progressionSystem.Update(world);
        }

        _hudSyncSystem.Update(_uiWorld.Entities, world, _player);
        if (!dialogueActive)
        {
            _progressionMenuSystem?.Update(_uiWorld.Entities, world, _player, input);
        }
        _questDialogueUiSystem?.Update(
            _uiWorld.Entities,
            world,
            _player,
            !menuOpen && !dialogueActive && (input.PressedActions & GameAction.ToggleQuestLog) != 0,
            !menuOpen && !dialogueActive && (input.PressedActions & GameAction.UiCancel) != 0);
    }

    private void UpdatePausedSession(float elapsedSeconds, InputFrame input)
    {
        if (!_hasSession)
        {
            SetHudVisible(false);
            return;
        }

        var world = _gameplayWorld.Entities;
        if (!world.IsAlive(_player) || !world.Has<PositionComponent>(_player))
        {
            return;
        }

        var playerPosition = ClampToMapBounds(world.Get<PositionComponent>(_player).Value);
        UpdateCamera(playerPosition, input, elapsedSeconds);
        _hudSyncSystem.Update(_uiWorld.Entities, world, _player);
    }

    private void UpdateCamera(NumericsVector2 playerPosition, InputFrame input, float elapsedSeconds)
    {
        _camera.AdjustZoom(input.ZoomAxis * elapsedSeconds * 0.8f + input.ZoomSteps * 0.12f);
        var cameraTarget = TopDownMath.WorldToScreen(playerPosition, TileSize) + TileSize * 0.5f;
        _camera.Update(new Vector2(cameraTarget.X, cameraTarget.Y), elapsedSeconds);
    }

    private void HandleFlowRequests()
    {
        if (_flow.NewGameRequested)
        {
            _flow.ClearTransientRequests();
            StartNewSession();
        }

        if (_flow.ReturnToMainMenuRequested)
        {
            _flow.ClearTransientRequests();
            EndSessionToMainMenu();
        }

        if (_flow.ExitRequested)
        {
            Exit();
        }
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(new Color(20, 16, 24));

        if (_hasSession)
        {
            _mapRenderer?.Draw(
                _camera,
                _gameplayWorld.Entities,
                GraphicsDevice.Viewport,
                (float)gameTime.TotalGameTime.TotalSeconds);
        }

        _uiRenderer?.Draw(_uiWorld.Entities, _flow.Settings.Video.UiScalePercent / 100f);
        base.Draw(gameTime);
    }

    private void StartNewSession()
    {
        ResetGameplayWorld();
        _progressionMenuSystem?.Hide();
        _questDialogueUiSystem?.Hide();
        _hasSession = true;
        SetHudVisible(true);

        _gameplayWorld.Entities.Create(new MoonCycleComponent
        {
            Phase = MoonPhase.Waxing,
            PhaseDurationSeconds = 30f,
            ElapsedInPhaseSeconds = 0f
        });

        SpawnStonePillars();
        _player = CreatePlayer(new NumericsVector2(16f, 16f));
        CreateEnemy(new NumericsVector2(19.5f, 16f), new NumericsVector2(0f, 2.5f));
        CreateEnemy(new NumericsVector2(13f, 12f), new NumericsVector2(2.5f, 0f));
        CreateNpc(new NumericsVector2(15.5f, 14.5f));
        CreateQuests();

        var dialogues = DialogueJsonLoader.Deserialize(SampleContent.DialoguesJson);
        _dialogueSystem = new DialogueSystem(dialogues);

        var playerPosition = _gameplayWorld.Entities.Get<PositionComponent>(_player).Value;
        var initialScreenPosition = TopDownMath.WorldToScreen(playerPosition, TileSize) + TileSize * 0.5f;
        _camera.SnapTo(new Vector2(initialScreenPosition.X, initialScreenPosition.Y));
        _camera.SetZoom(1.5f);
    }

    private void EndSessionToMainMenu()
    {
        ResetGameplayWorld();
        _dialogueSystem = null;
        _player = default;
        _hasSession = false;
        SetHudVisible(false);
        _progressionMenuSystem?.Hide();
        _questDialogueUiSystem?.Hide();
    }

    private void SetHudVisible(bool visible)
    {
        var query = new QueryDescription().WithAll<UiTransformComponent, UiHudElementComponent>();
        _uiWorld.Entities.Query(in query, (Entity _, ref UiTransformComponent transform, ref UiHudElementComponent __) =>
        {
            transform.IsVisible = visible;
        });
    }

    private void ResetGameplayWorld()
    {
        _gameplayWorld.Dispose();
        _gameplayWorld = new GameplayWorld();
    }

    private void ApplySettings(GameSettings settings, bool applyWindowMode)
    {
        var normalized = settings.Normalized();
        _graphics.SynchronizeWithVerticalRetrace = normalized.Video.VSync;
        _graphics.IsFullScreen = normalized.Video.Fullscreen;
        var (width, height) = normalized.Video.ResolveSize();
        _graphics.PreferredBackBufferWidth = width;
        _graphics.PreferredBackBufferHeight = height;
        if (applyWindowMode)
        {
            _graphics.ApplyChanges();
        }

        _inputService.InvertAimY = normalized.Controls.InvertAimY;

        // Audio pipeline is not implemented yet; master volume is applied to MonoGame's global mixer.
        Microsoft.Xna.Framework.Audio.SoundEffect.MasterVolume = normalized.Audio.Muted
            ? 0f
            : Math.Clamp(normalized.Audio.MasterVolume / 100f, 0f, 1f);
    }

    private void SaveSettings(GameSettings settings)
    {
        try
        {
            _settingsStore.Save(settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            // Keep running with in-memory settings if persistence fails.
        }
    }

    private void UpdatePlayerInput(World world, InputFrame input)
    {
        var moveSpeed = world.Has<CombatStatsComponent>(_player)
            ? world.Get<CombatStatsComponent>(_player).EffectiveMoveSpeed
            : PlayerSpeed;
        if (moveSpeed <= 0f)
        {
            moveSpeed = PlayerSpeed;
        }

        world.Set(_player, new VelocityComponent { Value = input.Movement * moveSpeed });

        var dash = world.Get<DashComponent>(_player);
        var dashIsActive = dash.RemainingSeconds > 0f;
        var hasMovementDirection = input.Movement.LengthSquared() > 0.0001f;
        if (!dashIsActive && hasMovementDirection)
        {
            dash.Direction = NumericsVector2.Normalize(input.Movement);
        }

        if ((input.PressedActions & GameAction.Dash) != 0)
        {
            dash.IsRequested = true;
            if (!dashIsActive)
            {
                var attackDirection = world.Get<MeleeAttackRequestComponent>(_player).Direction;
                dash.Direction = hasMovementDirection
                    ? NumericsVector2.Normalize(input.Movement)
                    : attackDirection;
            }
        }

        world.Set(_player, dash);

        var attackRequest = world.Get<MeleeAttackRequestComponent>(_player);
        var resolvedDirection = GetAttackDirection(input, attackRequest.Direction);
        if ((input.PressedActions & GameAction.PrimaryAttack) != 0)
        {
            attackRequest.IsRequested = true;
        }

        attackRequest.Direction = resolvedDirection;
        world.Set(_player, attackRequest);

        if ((input.PressedActions & GameAction.FeedOrInteract) != 0)
        {
            var feedRequest = world.Get<FeedRequestComponent>(_player);
            feedRequest.IsRequested = true;
            world.Set(_player, feedRequest);
        }

    }

    private bool IsDialogueActive(World world)
    {
        return world.IsAlive(_player)
            && world.Has<DialogueSessionComponent>(_player)
            && world.Get<DialogueSessionComponent>(_player).IsActive;
    }

    private bool HandleDialogueInput(World world, InputFrame input, bool dialogueActive)
    {
        if (_dialogueSystem is null || !world.IsAlive(_player) || !world.Has<DialogueSessionComponent>(_player))
        {
            return false;
        }

        ref var session = ref world.Get<DialogueSessionComponent>(_player);
        if (dialogueActive)
        {
            if ((input.PressedActions & GameAction.UiCancel) != 0)
            {
                session.CloseRequested = true;
            }
            else if ((input.PressedActions & (GameAction.FeedOrInteract | GameAction.UiConfirm)) != 0)
            {
                session.AdvanceRequested = true;
            }
            else
            {
                return false;
            }

            _dialogueSystem.Update(world, _player);
            return true;
        }

        if ((input.PressedActions & GameAction.FeedOrInteract) == 0)
        {
            return false;
        }

        if (!IsNearDialogueNpc(world))
        {
            return false;
        }

        session.AdvanceRequested = true;
        var opened = _dialogueSystem.Update(world, _player);
        if (opened && world.Has<FeedRequestComponent>(_player))
        {
            // Prevent feeding when the same key is used to start dialogue.
            ref var feedRequest = ref world.Get<FeedRequestComponent>(_player);
            feedRequest.IsRequested = false;
        }

        return opened;
    }

    private bool IsNearDialogueNpc(World world)
    {
        if (!world.Has<PositionComponent>(_player))
        {
            return false;
        }

        var playerPos = world.Get<PositionComponent>(_player).Value;
        var query = new QueryDescription().WithAll<PositionComponent, NpcDialogueComponent>();
        var near = false;
        world.Query(in query, (Entity _, ref PositionComponent pos, ref NpcDialogueComponent npc) =>
        {
            if (near || npc.InteractRadius <= 0f)
            {
                return;
            }

            var dx = (double)pos.Value.X - playerPos.X;
            var dy = (double)pos.Value.Y - playerPos.Y;
            var radius = (double)npc.InteractRadius;
            if (dx * dx + dy * dy <= radius * radius)
            {
                near = true;
            }
        });
        return near;
    }

    private Entity CreatePlayer(NumericsVector2 position)
    {
        return _gameplayWorld.Entities.Create(
            new PositionComponent { Value = position },
            new VelocityComponent(),
            new CircleColliderComponent { Radius = 0.35f },
            new AnimationComponent { State = AnimationState.Idle, Direction = Direction8.South },
            new AnimationClipComponent
            {
                IdleFrameCount = CharacterSpriteAtlas.IdleFrameCount,
                WalkFrameCount = CharacterSpriteAtlas.WalkFrameCount,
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
                BaseMoveSpeed = PlayerSpeed,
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
            new MeleeAttackRequestComponent { Direction = NumericsVector2.UnitX },
            new DashComponent
            {
                Direction = NumericsVector2.UnitX,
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
    }

    private void CreateEnemy(NumericsVector2 homePosition, NumericsVector2 patrolOffset)
    {
        _gameplayWorld.Entities.Create(
            new PositionComponent { Value = homePosition },
            new VelocityComponent(),
            new CircleColliderComponent { Radius = 0.35f },
            new AnimationComponent { State = AnimationState.Idle, Direction = Direction8.South },
            new AnimationClipComponent
            {
                IdleFrameCount = CharacterSpriteAtlas.IdleFrameCount,
                WalkFrameCount = CharacterSpriteAtlas.WalkFrameCount,
                FrameDuration = 0.16f
            },
            new HealthComponent { Current = 100f, Max = 100f },
            new PendingDamageComponent(),
            new FactionComponent { Value = Faction.Enemy },
            new QuestKillTargetComponent { Faction = Faction.Enemy, Counted = false },
            new MeleeAttackComponent
            {
                Damage = 10f,
                Range = 1.6f,
                HalfAngleRadians = MathF.PI / 3f,
                CooldownSeconds = 1.2f,
                WindupSeconds = 0.25f,
                ActiveSeconds = 0.12f,
                RecoverySeconds = 0.25f
            },
            new MeleeAttackRequestComponent { Direction = -NumericsVector2.UnitX },
            new StaggerComponent
            {
                HealthThresholdFraction = 0.2f,
                DurationSeconds = 5f
            },
            new XpRewardComponent { Amount = 60f },
            new AiStateComponent
            {
                State = AiState.Patrol,
                HomePosition = homePosition,
                PatrolOffset = patrolOffset,
                PatrolSpeed = 1.6f,
                ChaseSpeed = 3.1f,
                AggroRange = 6f,
                LeashRange = 9f,
                AttackRange = 1.3f,
                PatrolForward = true
            });
    }

    private void CreateNpc(NumericsVector2 position)
    {
        _gameplayWorld.Entities.Create(
            new PositionComponent { Value = position },
            new VelocityComponent(),
            new CircleColliderComponent { Radius = 0.35f },
            new AnimationComponent { State = AnimationState.Idle, Direction = Direction8.South },
            new AnimationClipComponent
            {
                IdleFrameCount = CharacterSpriteAtlas.IdleFrameCount,
                WalkFrameCount = CharacterSpriteAtlas.WalkFrameCount,
                FrameDuration = 0.18f
            },
            new HealthComponent { Current = 100f, Max = 100f },
            new FactionComponent { Value = Faction.Neutral },
            new NpcDialogueComponent
            {
                DialogueId = "elder_intro",
                Name = "Elder",
                InteractRadius = 2.2f,
                GrantsQuestId = "cull_hunters"
            });
    }

    private void CreateQuests()
    {
        var quests = QuestJsonLoader.Deserialize(SampleContent.QuestsJson);
        foreach (var quest in quests)
        {
            _gameplayWorld.Entities.Create(new QuestComponent
            {
                QuestId = quest.QuestId,
                Title = quest.Title,
                ObjectiveType = quest.ObjectiveType,
                State = QuestState.NotStarted,
                RequiredCount = quest.RequiredCount,
                CurrentCount = 0,
                TargetPosition = quest.TargetPosition,
                TargetRadius = quest.TargetRadius,
                TargetFaction = quest.TargetFaction,
                TargetItemId = quest.TargetId,
                RewardXp = quest.RewardXp,
                RewardGranted = false
            });
        }
    }

    private void SpawnStonePillars()
    {
        var halfExtents = new NumericsVector2(0.5f, 0.5f);
        _gameplayWorld.Entities.Create(
            new PositionComponent { Value = new NumericsVector2(12f, 15f) },
            new AabbColliderComponent { HalfExtents = halfExtents });
        _gameplayWorld.Entities.Create(
            new PositionComponent { Value = new NumericsVector2(21f, 13f) },
            new AabbColliderComponent { HalfExtents = halfExtents });
        _gameplayWorld.Entities.Create(
            new PositionComponent { Value = new NumericsVector2(16f, 20f) },
            new AabbColliderComponent { HalfExtents = halfExtents });
    }

    private static NumericsVector2 GetAttackDirection(
        InputFrame input,
        NumericsVector2 previousDirection)
    {
        if (input.AimDirection.LengthSquared() > 0.0001f)
        {
            return NumericsVector2.Normalize(input.AimDirection);
        }

        if (input.Movement.LengthSquared() > 0.0001f)
        {
            return NumericsVector2.Normalize(input.Movement);
        }

        return previousDirection;
    }

    private static NumericsVector2 ClampToMapBounds(NumericsVector2 position)
    {
        return NumericsVector2.Clamp(
            position,
            NumericsVector2.Zero,
            new NumericsVector2(31f, 31f));
    }

    private static InputFrame ScaleInputForUi(InputFrame input, float uiScale)
    {
        if (MathF.Abs(uiScale - 1f) < 0.0001f)
        {
            return input;
        }

        return input with
        {
            PointerPosition = new NumericsVector2(input.PointerPosition.X / uiScale, input.PointerPosition.Y / uiScale)
        };
    }

    protected override void UnloadContent()
    {
        _uiRenderer?.Dispose();
        _mapRenderer?.Dispose();
        base.UnloadContent();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _uiWorld.Dispose();
            _gameplayWorld.Dispose();
        }

        base.Dispose(disposing);
    }
}
