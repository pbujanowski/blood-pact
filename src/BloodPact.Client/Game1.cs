using Microsoft.Xna.Framework;
using BloodPact.Client.Input;

namespace BloodPact.Client;

public sealed class Game1 : Game
{
    private readonly GraphicsDeviceManager _graphics;
    private readonly MonoGameInputService _inputService = new();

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
        base.Initialize();
    }

    protected override void Update(GameTime gameTime)
    {
        _inputService.Update();
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(new Color(20, 16, 24));
        base.Draw(gameTime);
    }
}
