using Arch.Core;
using BloodPact.Client.Input;
using BloodPact.Client.Rendering;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;
using BloodPact.Core.Input;
using BloodPact.Core.TopDown;
using BloodPact.Core.Ui;
using BloodPact.Core.Ui.Systems;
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
    private readonly GameplayWorld _gameplayWorld = new();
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
    private readonly UiLayoutSystem _uiLayoutSystem = new();
    private readonly UiNavigationSystem _uiNavigationSystem = new();
    private readonly HudSyncSystem _hudSyncSystem = new();

    private Entity _player;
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
        HudBuilder.CreateHud(_uiWorld);

        var playerPosition = _gameplayWorld.Entities.Get<PositionComponent>(_player).Value;
        var initialScreenPosition = TopDownMath.WorldToScreen(playerPosition, TileSize) + TileSize * 0.5f;
        _camera.SnapTo(new Vector2(initialScreenPosition.X, initialScreenPosition.Y));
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
        var world = _gameplayWorld.Entities;

        _moonCycleSystem.Update(world, elapsedSeconds);
        _bloodPoolSystem.Update(world, elapsedSeconds);
        _bloodFrenzySystem.Update(world, elapsedSeconds);
        _enemyAiSystem.Update(world, elapsedSeconds);

        UpdatePlayerInput(world, input);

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

        _camera.AdjustZoom(
            input.ZoomAxis * elapsedSeconds * 0.8f +
            input.ZoomSteps * 0.12f);
        var cameraTarget = TopDownMath.WorldToScreen(playerPosition, TileSize) + TileSize * 0.5f;
        _camera.Update(new Vector2(cameraTarget.X, cameraTarget.Y), elapsedSeconds);

        _meleeAttackSystem.Update(world, elapsedSeconds);
        _feedSystem.Update(world, elapsedSeconds);
        _damageSystem.Update(world);
        _staggerSystem.Update(world, elapsedSeconds);

        _hudSyncSystem.Update(_uiWorld.Entities, world, _player);
        _uiLayoutSystem.Update(
            _uiWorld.Entities,
            GraphicsDevice.Viewport.Width,
            GraphicsDevice.Viewport.Height);
        _uiNavigationSystem.Update(_uiWorld.Entities, input);

        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(new Color(20, 16, 24));
        _mapRenderer?.Draw(
            _camera,
            _gameplayWorld.Entities,
            GraphicsDevice.Viewport,
            (float)gameTime.TotalGameTime.TotalSeconds);
        _uiRenderer?.Draw(_uiWorld.Entities);
        base.Draw(gameTime);
    }

    private void UpdatePlayerInput(World world, InputFrame input)
    {
        world.Set(_player, new VelocityComponent { Value = input.Movement * PlayerSpeed });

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

        var playerPosition = world.Get<PositionComponent>(_player).Value;
        if ((input.PressedActions & GameAction.PrimaryAttack) != 0)
        {
            var attackRequest = world.Get<MeleeAttackRequestComponent>(_player);
            attackRequest.IsRequested = true;
            attackRequest.Direction = GetAttackDirection(input, playerPosition, attackRequest.Direction);
            world.Set(_player, attackRequest);
        }

        if ((input.PressedActions & GameAction.FeedOrInteract) != 0)
        {
            var feedRequest = world.Get<FeedRequestComponent>(_player);
            feedRequest.IsRequested = true;
            world.Set(_player, feedRequest);
        }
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
            new FeedRequestComponent());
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

    private NumericsVector2 GetAttackDirection(
        InputFrame input,
        NumericsVector2 playerPosition,
        NumericsVector2 previousDirection)
    {
        var direction = input.AimDirection;
        if (direction.LengthSquared() <= 0.0001f)
        {
            var pointerWorldScreenPosition = _camera.ScreenToWorld(
                new Vector2(input.PointerPosition.X, input.PointerPosition.Y),
                GraphicsDevice.Viewport);
            var pointerWorldPosition = TopDownMath.ScreenToWorld(
                new NumericsVector2(pointerWorldScreenPosition.X, pointerWorldScreenPosition.Y),
                TileSize) - new NumericsVector2(0.5f, 0.5f);
            direction = pointerWorldPosition - playerPosition;
        }

        return direction.LengthSquared() > 0.0001f
            ? direction
            : previousDirection;
    }

    private static NumericsVector2 ClampToMapBounds(NumericsVector2 position)
    {
        return NumericsVector2.Clamp(
            position,
            NumericsVector2.Zero,
            new NumericsVector2(31f, 31f));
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
