using System.Collections.Generic;
using Arch.Core;
using BloodPact.Core.Ui;
using BloodPact.Core.Ui.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Client.Rendering;

public sealed class UiRenderer : IDisposable
{
    private readonly QueryDescription _renderQuery =
        new QueryDescription().WithAll<UiTransformComponent>();
    private readonly List<UiRenderItem> _renderItems = new();
    private readonly Comparison<UiRenderItem> _zOrderComparison = (left, right) => left.ZOrder.CompareTo(right.ZOrder);
    private readonly ForEach _collectItem;

    private readonly SpriteBatch _spriteBatch;
    private readonly Texture2D _solidTexture;
    private readonly PixelBitmapFont _font;
    private ArchWorld? _activeWorld;

    public UiRenderer(GraphicsDevice graphicsDevice)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);

        _spriteBatch = new SpriteBatch(graphicsDevice);
        _solidTexture = new Texture2D(graphicsDevice, 1, 1);
        _solidTexture.SetData([Color.White]);
        _font = new PixelBitmapFont(graphicsDevice);
        _collectItem = CollectItem;
    }

    public void Draw(ArchWorld uiWorld, float scale = 1f)
    {
        ArgumentNullException.ThrowIfNull(uiWorld);

        _renderItems.Clear();
        _activeWorld = uiWorld;
        try
        {
            uiWorld.Query(in _renderQuery, _collectItem);
        }
        finally
        {
            _activeWorld = null;
        }

        _renderItems.Sort(_zOrderComparison);

        var uiScale = Math.Clamp(scale, 0.5f, 2f);
        var transform = Matrix.CreateScale(uiScale, uiScale, 1f);
        _spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, transformMatrix: transform);

        foreach (var item in _renderItems)
        {
            if (item.HasPanel)
            {
                DrawBorderedBox(
                    item.Bounds,
                    ToXnaColor(item.Panel.BackgroundColor),
                    ToXnaColor(item.Panel.BorderColor),
                    (int)MathF.Max(1f, MathF.Round(item.Panel.BorderThickness)));
            }

            if (item.HasBar)
            {
                DrawBar(item.Bounds, item.Bar);
            }

            if (item.HasButton)
            {
                DrawButton(item.Bounds, item.Button, item.IsFocused);
            }

            if (item.HasText)
            {
                DrawText(item.Bounds, item.Text);
            }
        }

        _spriteBatch.End();
    }

    public void Dispose()
    {
        _font.Dispose();
        _solidTexture.Dispose();
        _spriteBatch.Dispose();
    }

    private void CollectItem(Entity entity)
    {
        var world = _activeWorld!;
        var transform = world.Get<UiTransformComponent>(entity);
        if (!transform.IsVisible)
        {
            return;
        }

        var item = new UiRenderItem
        {
            Bounds = new Rectangle(
                (int)MathF.Round(transform.ComputedBounds.X),
                (int)MathF.Round(transform.ComputedBounds.Y),
                (int)MathF.Round(transform.ComputedBounds.Width),
                (int)MathF.Round(transform.ComputedBounds.Height)),
            ZOrder = transform.ZOrder
        };

        if (world.Has<UiPanelComponent>(entity))
        {
            item.HasPanel = true;
            item.Panel = world.Get<UiPanelComponent>(entity);
        }

        if (world.Has<UiBarComponent>(entity))
        {
            item.HasBar = true;
            item.Bar = world.Get<UiBarComponent>(entity);
        }

        if (world.Has<UiButtonComponent>(entity))
        {
            item.HasButton = true;
            item.Button = world.Get<UiButtonComponent>(entity);
        }

        if (world.Has<UiFocusableComponent>(entity))
        {
            item.IsFocused = world.Get<UiFocusableComponent>(entity).IsFocused;
        }

        if (world.Has<UiTextComponent>(entity))
        {
            item.HasText = true;
            item.Text = world.Get<UiTextComponent>(entity);
        }

        _renderItems.Add(item);
    }

    private void DrawBar(Rectangle bounds, UiBarComponent bar)
    {
        var fillRatio = Math.Clamp(bar.FillFraction, 0f, 1f);
        var bgColor = ToXnaColor(bar.BackgroundColor);
        var borderColor = ToXnaColor(bar.BorderColor);
        var fillColor = ToXnaColor(bar.FillColor);

        if (bar.IsOrb)
        {
            DrawOrb(bounds, fillRatio, fillColor, bgColor, borderColor);
            return;
        }

        DrawBorderedBox(bounds, bgColor, borderColor, borderThickness: 2);
        var innerLeft = bounds.X + 2;
        var innerTop = bounds.Y + 2;
        var innerWidth = Math.Max(0, bounds.Width - 4);
        var innerHeight = Math.Max(0, bounds.Height - 4);
        if (innerWidth <= 0 || innerHeight <= 0 || fillRatio <= 0f)
        {
            return;
        }

        if (bar.FillFromBottom)
        {
            var fillHeight = (int)MathF.Round(innerHeight * fillRatio);
            if (fillHeight > 0)
            {
                _spriteBatch.Draw(
                    _solidTexture,
                    new Rectangle(innerLeft, innerTop + innerHeight - fillHeight, innerWidth, fillHeight),
                    fillColor);
            }
        }
        else
        {
            var fillWidth = (int)MathF.Round(innerWidth * fillRatio);
            if (fillWidth > 0)
            {
                _spriteBatch.Draw(
                    _solidTexture,
                    new Rectangle(innerLeft, innerTop, fillWidth, innerHeight),
                    fillColor);
            }
        }
    }

    private void DrawOrb(Rectangle bounds, float fillRatio, Color fillColor, Color bgColor, Color borderColor)
    {
        var radius = Math.Min(bounds.Width, bounds.Height) * 0.5f;
        var centerX = bounds.X + bounds.Width * 0.5f;
        var centerY = bounds.Y + bounds.Height * 0.5f;
        var innerRadius = Math.Max(1f, radius - 2f);
        var liquidCutoffY = bounds.Y + 2 + (bounds.Height - 4) * (1f - fillRatio);

        for (var y = bounds.Y; y < bounds.Bottom; y++)
        {
            var dy = y + 0.5f - centerY;
            var outerHalfWidth = MathF.Sqrt(Math.Max(0f, radius * radius - dy * dy));
            if (outerHalfWidth < 0.5f)
            {
                continue;
            }

            var outerLeft = (int)MathF.Round(centerX - outerHalfWidth);
            var outerWidth = Math.Max(1, (int)MathF.Round(outerHalfWidth * 2f));
            _spriteBatch.Draw(_solidTexture, new Rectangle(outerLeft, y, outerWidth, 1), borderColor);

            var innerHalfWidth = MathF.Sqrt(Math.Max(0f, innerRadius * innerRadius - dy * dy));
            if (innerHalfWidth < 0.5f)
            {
                continue;
            }

            var innerLeft = (int)MathF.Round(centerX - innerHalfWidth);
            var innerWidth = Math.Max(1, (int)MathF.Round(innerHalfWidth * 2f));
            var rowColor = y >= liquidCutoffY ? fillColor : bgColor;
            _spriteBatch.Draw(_solidTexture, new Rectangle(innerLeft, y, innerWidth, 1), rowColor);
        }
    }

    private void DrawButton(Rectangle bounds, UiButtonComponent button, bool isFocused)
    {
        var fillColor = !button.IsEnabled
            ? button.DisabledColor
            : button.IsPressed
                ? button.PressedColor
                : isFocused
                    ? button.FocusedColor
                    : button.NormalColor;

        var borderColor = isFocused
            ? new Color(224, 178, 112)
            : new Color(96, 78, 98);

        DrawBorderedBox(bounds, ToXnaColor(fillColor), borderColor, borderThickness: 2);
    }

    private void DrawText(Rectangle bounds, UiTextComponent text)
    {
        if (string.IsNullOrEmpty(text.Text))
        {
            return;
        }

        var scale = Math.Max(1f, text.Scale);
        var maxWidth = Math.Max(1, bounds.Width - 12);
        var wrapped = WrapText(text.Text, maxWidth, scale);
        var measured = _font.MeasureString(wrapped, scale);
        var x = text.CenterHorizontally
            ? bounds.X + (bounds.Width - measured.X) * 0.5f
            : bounds.X + 6f;
        var y = text.CenterVertically
            ? bounds.Y + (bounds.Height - measured.Y) * 0.5f
            : bounds.Y + 6f;

        var shadow = new Color(10, 8, 12, 230);
        _font.DrawString(_spriteBatch, wrapped, new Vector2(x + 1f, y), shadow, scale);
        _font.DrawString(_spriteBatch, wrapped, new Vector2(x - 1f, y), shadow, scale);
        _font.DrawString(_spriteBatch, wrapped, new Vector2(x, y + 1f), shadow, scale);
        _font.DrawString(_spriteBatch, wrapped, new Vector2(x, y - 1f), shadow, scale);
        _font.DrawString(_spriteBatch, wrapped, new Vector2(x + 1f, y + 1f), shadow, scale);
        _font.DrawString(_spriteBatch, wrapped, new Vector2(x, y), ToXnaColor(text.Color), scale);
    }

    private string WrapText(string text, int maxWidthPixels, float scale)
    {
        var pixelScale = PixelBitmapFont.GetPixelScale(scale);
        var maxChars = Math.Max(8, (maxWidthPixels + pixelScale) / (PixelBitmapFont.AdvanceX * pixelScale));
        var paragraphs = text.Replace("\r", string.Empty).Split('\n');
        var lines = new List<string>(paragraphs.Length + 2);

        foreach (var paragraph in paragraphs)
        {
            var words = paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0)
            {
                lines.Add(string.Empty);
                continue;
            }

            var current = words[0];
            for (var i = 1; i < words.Length; i++)
            {
                var word = words[i];
                if (current.Length + 1 + word.Length <= maxChars)
                {
                    current += " " + word;
                    continue;
                }

                lines.Add(current);
                current = word;
            }

            while (current.Length > maxChars)
            {
                lines.Add(current[..maxChars]);
                current = current[maxChars..];
            }
            lines.Add(current);
        }

        return string.Join("\n", lines);
    }

    private void DrawBorderedBox(Rectangle bounds, Color fillColor, Color borderColor, int borderThickness)
    {
        _spriteBatch.Draw(_solidTexture, bounds, borderColor);
        var innerWidth = bounds.Width - borderThickness * 2;
        var innerHeight = bounds.Height - borderThickness * 2;
        if (innerWidth > 0 && innerHeight > 0)
        {
            _spriteBatch.Draw(
                _solidTexture,
                new Rectangle(bounds.X + borderThickness, bounds.Y + borderThickness, innerWidth, innerHeight),
                fillColor);
        }
    }

    private static Color ToXnaColor(UiColor color)
    {
        return new Color(color.R, color.G, color.B, color.A);
    }

    private struct UiRenderItem
    {
        public Rectangle Bounds;
        public int ZOrder;
        public bool HasPanel;
        public UiPanelComponent Panel;
        public bool HasBar;
        public UiBarComponent Bar;
        public bool HasButton;
        public UiButtonComponent Button;
        public bool IsFocused;
        public bool HasText;
        public UiTextComponent Text;
    }
}
