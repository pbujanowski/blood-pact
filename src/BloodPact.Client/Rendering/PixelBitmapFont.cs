using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BloodPact.Client.Rendering;

public sealed class PixelBitmapFont : IDisposable
{
    public const int GlyphWidth = 5;
    public const int GlyphHeight = 7;
    public const int AdvanceX = 6;
    public const int LineHeight = 9;

    private readonly Texture2D _solidTexture;

    public PixelBitmapFont(GraphicsDevice graphicsDevice)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        _solidTexture = new Texture2D(graphicsDevice, 1, 1);
        _solidTexture.SetData([Color.White]);
    }

    public Vector2 MeasureString(string text, float scale = 1f)
    {
        if (string.IsNullOrEmpty(text))
        {
            return Vector2.Zero;
        }

        var s = GetPixelScale(scale);
        var maxLineChars = 0;
        var currentLineChars = 0;
        var lines = 1;

        foreach (var ch in text)
        {
            if (ch == '\n')
            {
                maxLineChars = Math.Max(maxLineChars, currentLineChars);
                currentLineChars = 0;
                lines++;
            }
            else
            {
                currentLineChars++;
            }
        }

        maxLineChars = Math.Max(maxLineChars, currentLineChars);
        var width = maxLineChars > 0 ? (maxLineChars * AdvanceX - 1) * s : 0;
        var height = (lines * LineHeight - 2) * s;
        return new Vector2(width, height);
    }

    public void DrawString(
        SpriteBatch spriteBatch,
        string text,
        Vector2 position,
        Color color,
        float scale = 1f)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        DrawString(spriteBatch, text.AsSpan(), position, color, scale);
    }

    /// <summary>
    /// Allocation-free glyph draw used by the pre-formatted combat text buffers.
    /// </summary>
    public void DrawString(
        SpriteBatch spriteBatch,
        ReadOnlySpan<char> text,
        Vector2 position,
        Color color,
        float scale = 1f)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        if (text.IsEmpty)
        {
            return;
        }

        var s = GetPixelScale(scale);
        var cursorX = (int)MathF.Round(position.X);
        var cursorY = (int)MathF.Round(position.Y);
        var startX = cursorX;

        for (var index = 0; index < text.Length; index++)
        {
            var ch = text[index];
            if (ch == '\n')
            {
                cursorX = startX;
                cursorY += LineHeight * s;
                continue;
            }

            if (ch != ' ')
            {
                var glyph = GetGlyphRows(char.ToUpperInvariant(ch));
                for (var row = 0; row < GlyphHeight; row++)
                {
                    var rowBits = glyph[row];
                    for (var col = 0; col < GlyphWidth; col++)
                    {
                        if ((rowBits & (1 << (GlyphWidth - 1 - col))) != 0)
                        {
                            spriteBatch.Draw(
                                _solidTexture,
                                new Rectangle(cursorX + col * s, cursorY + row * s, s, s),
                                color);
                        }
                    }
                }
            }

            cursorX += AdvanceX * s;
        }
    }

    public static int GetPixelScale(float scale) => Math.Max(1, (int)MathF.Round(scale));

    public void Dispose()
    {
        _solidTexture.Dispose();
    }

    private static ReadOnlySpan<byte> GetGlyphRows(char ch)
    {
        return ch switch
        {
            'A' => [0b01110, 0b10001, 0b10001, 0b11111, 0b10001, 0b10001, 0b10001],
            'B' => [0b11110, 0b10001, 0b10001, 0b11110, 0b10001, 0b10001, 0b11110],
            'C' => [0b01110, 0b10001, 0b10000, 0b10000, 0b10000, 0b10001, 0b01110],
            'D' => [0b11100, 0b10010, 0b10001, 0b10001, 0b10001, 0b10010, 0b11100],
            'E' => [0b11111, 0b10000, 0b10000, 0b11110, 0b10000, 0b10000, 0b11111],
            'F' => [0b11111, 0b10000, 0b10000, 0b11110, 0b10000, 0b10000, 0b10000],
            'G' => [0b01110, 0b10001, 0b10000, 0b10111, 0b10001, 0b10001, 0b01110],
            'H' => [0b10001, 0b10001, 0b10001, 0b11111, 0b10001, 0b10001, 0b10001],
            'I' => [0b01110, 0b00100, 0b00100, 0b00100, 0b00100, 0b00100, 0b01110],
            'J' => [0b00111, 0b00010, 0b00010, 0b00010, 0b10010, 0b10010, 0b01100],
            'K' => [0b10001, 0b10010, 0b10100, 0b11000, 0b10100, 0b10010, 0b10001],
            'L' => [0b10000, 0b10000, 0b10000, 0b10000, 0b10000, 0b10000, 0b11111],
            'M' => [0b10001, 0b11011, 0b10101, 0b10101, 0b10001, 0b10001, 0b10001],
            'N' => [0b10001, 0b11001, 0b10101, 0b10011, 0b10001, 0b10001, 0b10001],
            'O' => [0b01110, 0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b01110],
            'P' => [0b11110, 0b10001, 0b10001, 0b11110, 0b10000, 0b10000, 0b10000],
            'Q' => [0b01110, 0b10001, 0b10001, 0b10001, 0b10101, 0b10010, 0b01101],
            'R' => [0b11110, 0b10001, 0b10001, 0b11110, 0b10100, 0b10010, 0b10001],
            'S' => [0b01111, 0b10000, 0b10000, 0b01110, 0b00001, 0b00001, 0b11110],
            'T' => [0b11111, 0b00100, 0b00100, 0b00100, 0b00100, 0b00100, 0b00100],
            'U' => [0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b01110],
            'V' => [0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b01010, 0b00100],
            'W' => [0b10001, 0b10001, 0b10001, 0b10101, 0b10101, 0b11011, 0b10001],
            'X' => [0b10001, 0b10001, 0b01010, 0b00100, 0b01010, 0b10001, 0b10001],
            'Y' => [0b10001, 0b10001, 0b01010, 0b00100, 0b00100, 0b00100, 0b00100],
            'Z' => [0b11111, 0b00001, 0b00010, 0b00100, 0b01000, 0b10000, 0b11111],
            '0' => [0b01110, 0b10001, 0b10011, 0b10101, 0b11001, 0b10001, 0b01110],
            '1' => [0b00100, 0b01100, 0b00100, 0b00100, 0b00100, 0b00100, 0b01110],
            '2' => [0b01110, 0b10001, 0b00001, 0b00110, 0b01000, 0b10000, 0b11111],
            '3' => [0b11110, 0b00001, 0b00001, 0b01110, 0b00001, 0b00001, 0b11110],
            '4' => [0b00010, 0b00110, 0b01010, 0b10010, 0b11111, 0b00010, 0b00010],
            '5' => [0b11111, 0b10000, 0b11110, 0b00001, 0b00001, 0b10001, 0b01110],
            '6' => [0b01110, 0b10000, 0b11110, 0b10001, 0b10001, 0b10001, 0b01110],
            '7' => [0b11111, 0b00001, 0b00010, 0b00100, 0b01000, 0b01000, 0b01000],
            '8' => [0b01110, 0b10001, 0b10001, 0b01110, 0b10001, 0b10001, 0b01110],
            '9' => [0b01110, 0b10001, 0b10001, 0b01111, 0b00001, 0b00001, 0b01110],
            '/' => [0b00001, 0b00010, 0b00010, 0b00100, 0b01000, 0b01000, 0b10000],
            ':' => [0b00000, 0b00100, 0b00100, 0b00000, 0b00100, 0b00100, 0b00000],
            '-' => [0b00000, 0b00000, 0b00000, 0b11111, 0b00000, 0b00000, 0b00000],
            '+' => [0b00000, 0b00100, 0b00100, 0b11111, 0b00100, 0b00100, 0b00000],
            '.' => [0b00000, 0b00000, 0b00000, 0b00000, 0b00000, 0b01100, 0b01100],
            ',' => [0b00000, 0b00000, 0b00000, 0b00000, 0b00100, 0b00100, 0b01000],
            '!' => [0b00100, 0b00100, 0b00100, 0b00100, 0b00100, 0b00000, 0b00100],
            '?' => [0b01110, 0b10001, 0b00010, 0b00100, 0b00100, 0b00000, 0b00100],
            '%' => [0b11001, 0b11010, 0b00010, 0b00100, 0b01000, 0b01011, 0b10011],
            '(' => [0b00010, 0b00100, 0b01000, 0b01000, 0b01000, 0b00100, 0b00010],
            ')' => [0b01000, 0b00100, 0b00010, 0b00010, 0b00010, 0b00100, 0b01000],
            '[' => [0b01110, 0b01000, 0b01000, 0b01000, 0b01000, 0b01000, 0b01110],
            ']' => [0b01110, 0b00010, 0b00010, 0b00010, 0b00010, 0b00010, 0b01110],
            _ => [0b11111, 0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b11111]
        };
    }
}
