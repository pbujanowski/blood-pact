using Microsoft.Xna.Framework;
using BloodPact.Client.Input;
using BloodPact.Client.Rendering;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;
using BloodPact.Core.Input;
using BloodPact.Core.TopDown;
using Arch.Core;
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
    private readonly MovementSystem _movementSystem = new();
    private readonly MeleeAttackSystem _meleeAttackSystem = new();
    private readonly DashSystem _dashSystem = new();
    private readonly DamageSystem _damageSystem = new();
    private Entity _player;
    private Entity _enemy;
    private TopDownMapRenderer? _mapRenderer;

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
        _player = _gameplayWorld.Entities.Create(
            new PositionComponent { Value = new NumericsVector2(16f, 16f) },
            new VelocityComponent(),
            new HealthComponent { Current = 100f, Max = 100f },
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
            new InvulnerabilityComponent());
        _enemy = _gameplayWorld.Entities.Create(
            new PositionComponent { Value = new NumericsVector2(18f, 16f) },
            new HealthComponent { Current = 100f, Max = 100f },
            new PendingDamageComponent(),
            new FactionComponent { Value = Faction.Enemy });

        var playerPosition = _gameplayWorld.Entities.Get<PositionComponent>(_player).Value;
        var initialScreenPosition = TopDownMath.WorldToScreen(playerPosition, TileSize) + TileSize * 0.5f;
        _camera.SnapTo(new Vector2(initialScreenPosition.X, initialScreenPosition.Y));
        base.Initialize();
    }

    protected override void LoadContent()
    {
        _mapRenderer = new TopDownMapRenderer(GraphicsDevice);
        base.LoadContent();
    }

    protected override void Update(GameTime gameTime)
    {
        _inputService.Update();
        var elapsedSeconds = (float)gameTime.ElapsedGameTime.TotalSeconds;
        var input = _inputService.Current;

        _gameplayWorld.Entities.Set(
            _player,
            new VelocityComponent { Value = input.Movement * PlayerSpeed });

        var dash = _gameplayWorld.Entities.Get<DashComponent>(_player);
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
                var attackDirection = _gameplayWorld.Entities.Get<MeleeAttackRequestComponent>(_player).Direction;
                dash.Direction = hasMovementDirection
                    ? NumericsVector2.Normalize(input.Movement)
                    : attackDirection;
            }
        }

        _gameplayWorld.Entities.Set(_player, dash);
        var dashMovementApplied = _dashSystem.Update(_gameplayWorld.Entities, elapsedSeconds);
        if (!dashMovementApplied)
        {
            _movementSystem.Update(_gameplayWorld.Entities, elapsedSeconds);
        }

        var playerPosition = NumericsVector2.Clamp(
            _gameplayWorld.Entities.Get<PositionComponent>(_player).Value,
            NumericsVector2.Zero,
            new NumericsVector2(31f, 31f));
        _gameplayWorld.Entities.Set(_player, new PositionComponent { Value = playerPosition });

        _camera.AdjustZoom(
            input.ZoomAxis * elapsedSeconds * 0.8f +
            input.ZoomSteps * 0.12f);
        var cameraTarget = TopDownMath.WorldToScreen(playerPosition, TileSize) + TileSize * 0.5f;
        _camera.Update(new Vector2(cameraTarget.X, cameraTarget.Y), elapsedSeconds);

        if ((input.PressedActions & GameAction.PrimaryAttack) != 0)
        {
            var attackRequest = _gameplayWorld.Entities.Get<MeleeAttackRequestComponent>(_player);
            attackRequest.IsRequested = true;
            attackRequest.Direction = GetAttackDirection(input, playerPosition, attackRequest.Direction);
            _gameplayWorld.Entities.Set(_player, attackRequest);
        }

        _meleeAttackSystem.Update(_gameplayWorld.Entities, elapsedSeconds);
        _damageSystem.Update(_gameplayWorld.Entities);

        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(new Color(20, 16, 24));
        var playerPosition = _gameplayWorld.Entities.Get<PositionComponent>(_player).Value;
        var enemyPosition = _gameplayWorld.Entities.Get<PositionComponent>(_enemy).Value;
        var enemyHealth = _gameplayWorld.Entities.Get<HealthComponent>(_enemy);
        var isDashing = _gameplayWorld.Entities.Get<DashComponent>(_player).RemainingSeconds > 0f;
        var playerAttack = _gameplayWorld.Entities.Get<MeleeAttackComponent>(_player);
        _mapRenderer?.Draw(
            _camera,
            playerPosition,
            enemyPosition,
            enemyHealth.Current,
            enemyHealth.Max,
            isDashing,
            playerAttack,
            GraphicsDevice.Viewport);
        base.Draw(gameTime);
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

    protected override void UnloadContent()
    {
        _mapRenderer?.Dispose();
        base.UnloadContent();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _gameplayWorld.Dispose();
        }

        base.Dispose(disposing);
    }
}
