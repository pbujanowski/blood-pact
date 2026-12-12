using Arch.Core;
using BloodPact.Client.Audio;
using BloodPact.Client.Input;
using BloodPact.Client.Rendering;
using BloodPact.Client.Settings;
using BloodPact.Core.App;
using BloodPact.Core.Audio;
using BloodPact.Core.CharacterCreation;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;
using BloodPact.Core.Input;
using BloodPact.Core.Quests;
using BloodPact.Core.Content;
using BloodPact.Core.Settings;
using BloodPact.Core.TopDown;
using BloodPact.Core.Ui;
using BloodPact.Core.Ui.Components;
using BloodPact.Core.Ui.Systems;
using BloodPact.Core.World;
using BloodPact.Data;
using Microsoft.Xna.Framework;
using NumericsVector2 = System.Numerics.Vector2;
using BloodPact.Core.Persistence;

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
    private readonly ShadowStealthSystem _shadowStealthSystem = new();
    private readonly DashSystem _dashSystem = new();
    private readonly AnimationSystem _animationSystem = new();
    private readonly AnimationStateSystem _animationStateSystem = new();
    private readonly CollisionSystem _collisionSystem = new();
    private readonly MovementSystem _movementSystem = new();
    private readonly MeleeAttackSystem _meleeAttackSystem = new();
    private readonly VampiricPowerSystem _vampiricPowerSystem = new();
    private readonly ProjectileSystem _projectileSystem = new();
    private readonly FeedSystem _feedSystem = new();
    private readonly SuspicionSystem _suspicionSystem = new();
    private readonly DamageSystem _damageSystem = new();
    private readonly StaggerSystem _staggerSystem = new();
    private readonly ExperienceSystem _experienceSystem = new();
    private readonly ProgressionSystem _progressionSystem = new();
    private readonly QuestSystem _questSystem = new();
    private readonly PickupSystem _pickupSystem = new();
    private readonly RoofVisibilitySystem _roofVisibilitySystem = new();
    private DialogueSystem? _dialogueSystem;
    private readonly UiLayoutSystem _uiLayoutSystem = new();
    private readonly UiNavigationSystem _uiNavigationSystem = new();
    private readonly HudSyncSystem _hudSyncSystem = new();
    private ProgressionMenuSystem? _progressionMenuSystem;
    private QuestDialogueUiSystem? _questDialogueUiSystem;
    private FlowMenuSystem? _flowMenuSystem;
    private CharacterCreatorUiSystem? _characterCreatorUiSystem;
    private GameFlowStateMachine _flow = new();

    private Entity _player;
    private bool _hasSession;
    private WorldMapDefinition? _worldMap;
    private TopDownMapRenderer? _mapRenderer;
    private NocturnalLightingRenderer? _lightingRenderer;
    private ProceduralEnvironmentAtlas? _environmentAtlas;
    private UiRenderer? _uiRenderer;
    private ProceduralCharacterTextures? _characterTextures;
    private ProceduralEntityTextures? _entityTextures;
    private LayeredCharacterRenderer? _layeredCharacterRenderer;
    private BloodEffectsRenderer? _bloodEffects;
    private FloatingCombatTextRenderer? _combatText;
    private CameraFeedbackController? _cameraFeedback;
    private CharacterCreatorConfig? _creatorConfig;
    private JsonWorldSaveStore? _worldSaveStore;
    private ProceduralAudioBank? _audioBank;
    private AudioSettings _audioSettings = new();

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

        var creatorConfig = CharacterCreatorConfigStore.Load();
        _creatorConfig = creatorConfig;
        var creationSystem = new CharacterCreationSystem(creatorConfig);
        _characterCreatorUiSystem = new CharacterCreatorUiSystem(
            CharacterCreatorUiBuilder.Create(_uiWorld, creatorConfig),
            creationSystem,
            _flow);

        var saveService = new PlayerSaveService(creatorConfig);
        var savePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BloodPact",
            "savegame.json");
        _worldSaveStore = new JsonWorldSaveStore(savePath, saveService);

        _inputService.AttachToWindow(Window);
        BindAudioEvents();

        base.Initialize();
    }

    protected override void LoadContent()
    {
        var appearanceOptions = _creatorConfig?.AppearanceOptions
            ?? throw new InvalidOperationException("Character creator configuration was not loaded.");
        _characterTextures = new ProceduralCharacterTextures(GraphicsDevice, appearanceOptions);
        _layeredCharacterRenderer = new LayeredCharacterRenderer(
            GraphicsDevice,
            _characterTextures,
            appearanceOptions);
        var manifest = AssetManifestLoader.Load(
            Path.Combine(AppContext.BaseDirectory, "Content", "assets_manifest.json"));
        _environmentAtlas = new ProceduralEnvironmentAtlas(GraphicsDevice, manifest);
        _entityTextures = new ProceduralEntityTextures(GraphicsDevice);
        _mapRenderer = new TopDownMapRenderer(
            GraphicsDevice,
            _layeredCharacterRenderer,
            _environmentAtlas,
            _entityTextures);
        _bloodEffects = new BloodEffectsRenderer(GraphicsDevice);
        _combatText = new FloatingCombatTextRenderer(GraphicsDevice);
        _cameraFeedback = new CameraFeedbackController(_bloodEffects, _combatText);
        _mapRenderer.BloodEffects = _bloodEffects;
        _uiRenderer = new UiRenderer(GraphicsDevice);
        _lightingRenderer = new NocturnalLightingRenderer(GraphicsDevice);
        _audioBank = new ProceduralAudioBank();
        _audioBank.ApplySettings(_audioSettings);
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
        _characterCreatorUiSystem?.Update(_uiWorld.Entities, scaledInput);
        _uiNavigationSystem.Update(_uiWorld.Entities, scaledInput);

        if (_flow.IsGameplayActive && _hasSession)
        {
            _progressionMenuSystem?.ConsumeClicks(_uiWorld.Entities, _gameplayWorld.Entities, _player);
        }

        _characterCreatorUiSystem?.ConsumeClicks(_uiWorld.Entities);

        var before = _flow.Settings;
        var updated = _flowMenuSystem?.ConsumeClicks(_uiWorld.Entities, _flow) ?? before;
        if (!ReferenceEquals(before, updated) && before != updated)
        {
            ApplySettings(updated, applyWindowMode: true);
            SaveSettings(updated);
        }

        HandleFlowRequests();
        DrainAudioEvents();

        base.Update(gameTime);
    }

    private void DrainAudioEvents()
    {
        while (_gameplayWorld.AudioEvents.TryDequeue(out var key, out var pitchOffset))
        {
            _audioBank?.PlaySfx(key, pitchOffset);
        }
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

        var gameplayPaused = menuOpen || dialogueActive || (_cameraFeedback?.IsSimulationFrozen ?? false);
        if (!gameplayPaused)
        {
            _moonCycleSystem.Update(world, elapsedSeconds);
            if (_moonCycleSystem.HasActivePhase)
            {
                _audioBank?.SetBgmTrack(
                    _moonCycleSystem.LastPhase == MoonPhase.BloodMoon
                        ? BgmTrack.BloodMoon
                        : BgmTrack.VesperNight);
            }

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
            _animationStateSystem.Update(world, elapsedSeconds);

            if (playerIsDashing)
            {
                world.Set(_player, new VelocityComponent());
            }

            _collisionSystem.Update(world, elapsedSeconds, _worldMap, TileCatalog.IsBlockedPredicate);
            _movementSystem.Update(world, elapsedSeconds);

            var playerPosition = ClampToMapBounds(world.Get<PositionComponent>(_player).Value);
            world.Set(_player, new PositionComponent { Value = playerPosition });

            _shadowStealthSystem.Update(world);

            UpdateCamera(playerPosition, input, elapsedSeconds);
            _roofVisibilitySystem.Update(world, playerPosition, elapsedSeconds);

            _meleeAttackSystem.Update(world, elapsedSeconds);
            _vampiricPowerSystem.Update(world, elapsedSeconds, input);
            _projectileSystem.Update(world, elapsedSeconds);
            _feedSystem.Update(world, elapsedSeconds);
            _suspicionSystem.Update(world, elapsedSeconds);
            _damageSystem.Update(world);
            _staggerSystem.Update(world, elapsedSeconds);
            _experienceSystem.Update(world, MoonCycleSystem.GetActiveModifiers(world).XpGainMultiplier);
            _questSystem.Update(world, _player);
            _pickupSystem.Update(world, _player);
            _progressionSystem.Update(world);
        }
        else
        {
            var playerPosition = ClampToMapBounds(world.Get<PositionComponent>(_player).Value);
            UpdateCamera(playerPosition, input, elapsedSeconds);
            _progressionSystem.Update(world);
        }

        UpdateCombatFeedback(elapsedSeconds);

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

    private void UpdateCombatFeedback(float elapsedSeconds)
    {
        if (_cameraFeedback is null)
        {
            return;
        }

        var world = _gameplayWorld.Entities;
        if (world.IsAlive(_player) && world.Has<PositionComponent>(_player))
        {
            _cameraFeedback.SetFocus(world.Get<PositionComponent>(_player).Value);
        }

        _cameraFeedback.Consume(_gameplayWorld.GameplayEvents);
        _cameraFeedback.Update(elapsedSeconds);
        _camera.ScreenOffset = _cameraFeedback.ScreenOffset;
        _bloodEffects?.Update(elapsedSeconds);
        _combatText?.Update(elapsedSeconds);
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
        GraphicsDevice.Clear(new Color(16, 12, 24));

        if (_hasSession)
        {
            _mapRenderer?.Draw(
                _camera,
                _gameplayWorld.Entities,
                GraphicsDevice.Viewport,
                (float)gameTime.TotalGameTime.TotalSeconds);

            _combatText?.Draw(_camera, GraphicsDevice.Viewport);

            _lightingRenderer?.Draw(
                _camera,
                _gameplayWorld.Entities,
                _player,
                _moonCycleSystem.HasActivePhase ? _moonCycleSystem.LastPhase : MoonPhase.Waxing,
                GraphicsDevice.Viewport,
                (float)gameTime.TotalGameTime.TotalSeconds);
        }

        _uiRenderer?.Draw(_uiWorld.Entities, _flow.Settings.Video.UiScalePercent / 100f);
        DrawCharacterPreview((float)gameTime.TotalGameTime.TotalSeconds);
        base.Draw(gameTime);
    }

    private void DrawCharacterPreview(float totalSeconds)
    {
        if (_flow.State != GameFlowState.CharacterCreator ||
            _layeredCharacterRenderer is null ||
            _characterCreatorUiSystem is null)
        {
            return;
        }

        var world = _uiWorld.Entities;
        var previewEntity = _characterCreatorUiSystem.Ui.PreviewAnchor;
        if (previewEntity == Entity.Null ||
            !world.IsAlive(previewEntity) ||
            !world.Has<UiTransformComponent>(previewEntity))
        {
            return;
        }

        var transform = world.Get<UiTransformComponent>(previewEntity);
        if (!transform.IsVisible)
        {
            return;
        }

        var uiScale = Math.Clamp(_flow.Settings.Video.UiScalePercent / 100f, 0.5f, 2f);
        var bounds = transform.ComputedBounds;
        var screenBounds = new Rectangle(
            (int)MathF.Round(bounds.X * uiScale),
            (int)MathF.Round(bounds.Y * uiScale),
            (int)MathF.Round(bounds.Width * uiScale),
            (int)MathF.Round(bounds.Height * uiScale));

        _layeredCharacterRenderer.DrawPreview(
            screenBounds,
            _characterCreatorUiSystem.PreviewDirection,
            _characterCreatorUiSystem.Appearance,
            _characterCreatorUiSystem.Identity,
            _characterCreatorUiSystem.Identity.Gender,
            totalSeconds,
            integerScale: 3);
    }

    private void SaveActivePlayer()
    {
        if (_hasSession && _worldSaveStore is not null && _gameplayWorld.Entities.IsAlive(_player))
        {
            var save = new PlayerSaveService(_creatorConfig!).CaptureWorldSave(_gameplayWorld.Entities, _player);
            _worldSaveStore.SaveAsync(save).AsTask().GetAwaiter().GetResult();
        }
    }

    private void StartNewSession()
    {
        _gameplayWorld.Dispose();
        _progressionMenuSystem?.Hide();
        _questDialogueUiSystem?.Hide();
        _hasSession = true;
        SetHudVisible(true);

        var scenario = ScenarioContentStore.LoadPrologueOrFallback();
        var session = ScenarioBootstrapper.CreateSession(scenario);
        _gameplayWorld = session.World;
        _player = session.Player;
        _dialogueSystem = session.DialogueSystem;
        _worldMap = scenario.World;
        _mapRenderer?.SetWorldMap(scenario.World);
        BindAudioEvents();
        _audioBank?.SetBgmTrack(BgmTrack.VesperNight);

        _characterCreatorUiSystem?.TryApplyCompletedBuild(_gameplayWorld.Entities, _player);
        _characterCreatorUiSystem?.RefreshVisibility(_uiWorld.Entities);

        var playerPosition = _gameplayWorld.Entities.Get<PositionComponent>(_player).Value;
        _bloodEffects?.Clear();
        _combatText?.Clear();
        _cameraFeedback?.Reset();
        _camera.ScreenOffset = Vector2.Zero;

        var initialScreenPosition = TopDownMath.WorldToScreen(playerPosition, TileSize) + TileSize * 0.5f;
        _camera.SnapTo(new Vector2(initialScreenPosition.X, initialScreenPosition.Y));
        _camera.SetZoom(1.5f);
    }

    private void EndSessionToMainMenu()
    {
        SaveActivePlayer();

        ResetGameplayWorld();
        _dialogueSystem = null;
        _worldMap = null;
        _mapRenderer?.SetWorldMap(null);
        _audioBank?.SetBgmTrack(BgmTrack.VesperNight);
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
        BindAudioEvents();
    }

    private void BindAudioEvents()
    {
        _meleeAttackSystem.AudioEvents = _gameplayWorld.AudioEvents;
        _vampiricPowerSystem.AudioEvents = _gameplayWorld.AudioEvents;
        _vampiricPowerSystem.GameplayEvents = _gameplayWorld.GameplayEvents;
        _dashSystem.AudioEvents = _gameplayWorld.AudioEvents;
        _feedSystem.AudioEvents = _gameplayWorld.AudioEvents;
        _feedSystem.GameplayEvents = _gameplayWorld.GameplayEvents;
        _feedSystem.Suspicion = _suspicionSystem;
        _vampiricPowerSystem.Suspicion = _suspicionSystem;
        _suspicionSystem.GameplayEvents = _gameplayWorld.GameplayEvents;
        _bloodFrenzySystem.AudioEvents = _gameplayWorld.AudioEvents;
        _questSystem.AudioEvents = _gameplayWorld.AudioEvents;
        _enemyAiSystem.AudioEvents = _gameplayWorld.AudioEvents;
        _pickupSystem.AudioEvents = _gameplayWorld.AudioEvents;
        _uiNavigationSystem.AudioEvents = _gameplayWorld.AudioEvents;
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

        _audioSettings = normalized.Audio;
        _audioBank?.ApplySettings(_audioSettings);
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

    private NumericsVector2 ClampToMapBounds(NumericsVector2 position)
    {
        var bounds = _mapRenderer?.GetWorldBounds() ?? (0f, 0f, 32f, 32f);
        var min = new NumericsVector2(bounds.MinX + 0.5f, bounds.MinY + 0.5f);
        var max = new NumericsVector2(bounds.MaxX - 0.5f, bounds.MaxY - 0.5f);
        if (max.X < min.X) max.X = min.X;
        if (max.Y < min.Y) max.Y = min.Y;
        return NumericsVector2.Clamp(position, min, max);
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
        SaveActivePlayer();

        _uiRenderer?.Dispose();
        _combatText?.Dispose();
        _bloodEffects?.Dispose();
        _lightingRenderer?.Dispose();
        _audioBank?.Dispose();
        _layeredCharacterRenderer?.Dispose();
        _characterTextures?.Dispose();
        _mapRenderer?.Dispose();
        _entityTextures?.Dispose();
        _environmentAtlas?.Dispose();
        _inputService.DetachFromWindow();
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
