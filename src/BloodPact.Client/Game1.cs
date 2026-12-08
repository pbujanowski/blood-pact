using Microsoft.Xna.Framework;
using BloodPact.Client.Input;
using BloodPact.Client.Rendering;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;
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
    private Entity _player;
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
            new VelocityComponent());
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
        _movementSystem.Update(_gameplayWorld.Entities, elapsedSeconds);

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

        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(new Color(20, 16, 24));
        var playerPosition = _gameplayWorld.Entities.Get<PositionComponent>(_player).Value;
        _mapRenderer?.Draw(_camera, playerPosition, GraphicsDevice.Viewport);
        base.Draw(gameTime);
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
