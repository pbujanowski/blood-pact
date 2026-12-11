using BloodPact.Core.Content;
using BloodPact.Core.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BloodPact.Client.Rendering;

/// <summary>
/// Packs every manifest tile and prop into one procedural pixel-art atlas.
/// The palette is deliberately limited to the Blood Pact gothic set: selective
/// <c>#141018</c> outlines, a 45-degree top-left light source, desaturated
/// slate/stone, crimson accents and pale moonlight. All noise is driven by a
/// fixed <c>1337</c> seed so the generated tiles repeat without edge seams.
/// </summary>
public sealed class ProceduralEnvironmentAtlas : IDisposable
{
    private const int Seed = 1337;
    private const int AtlasPadding = 1;

    private static readonly Color OutlineColor = new(0x14, 0x10, 0x18);
    private static readonly Color SlateDark = new(0x2A, 0x2D, 0x3E);
    private static readonly Color SlateMid = new(0x3F, 0x44, 0x5B);
    private static readonly Color CrimsonDark = new(0x9E, 0x1B, 0x24);
    private static readonly Color CrimsonBright = new(0xD9, 0x26, 0x38);
    private static readonly Color Moonlight = new(0xB8, 0xC8, 0xD8);
    private static readonly Color ShadowColor = new(0x1E, 0x1B, 0x26);
    private static readonly Color MossDark = new(0x35, 0x42, 0x35);
    private static readonly Color MossLight = new(0x55, 0x66, 0x4C);
    private static readonly Color DirtDark = new(0x3A, 0x31, 0x33);
    private static readonly Color DirtMid = new(0x4A, 0x3E, 0x3B);
    private static readonly Color DeepWater = new(0x1D, 0x24, 0x33);
    private static readonly Color WoodDark = new(0x3F, 0x31, 0x2E);
    private static readonly Color WoodMid = new(0x55, 0x43, 0x3A);

    private readonly Texture2D _texture;
    private readonly Dictionary<string, Rectangle> _sources = new(StringComparer.Ordinal);
    private readonly Rectangle[] _tileSources;
    private readonly Rectangle _fallbackTileSource;
    private bool _disposed;

    public ProceduralEnvironmentAtlas(GraphicsDevice graphicsDevice, AssetManifestDefinition manifest)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        ArgumentNullException.ThrowIfNull(manifest);

        var tiles = manifest.Tiles.Values.ToArray();
        var props = manifest.Props.Values.ToArray();
        if (tiles.Length == 0 || props.Length == 0)
        {
            throw new InvalidDataException("Environment atlas requires at least one tile and one prop.");
        }

        var columns = Math.Max(tiles.Length, props.Length);
        var cellWidth = Math.Max(GetMaxWidth(tiles), GetMaxWidth(props));
        var tileRowHeight = GetMaxHeight(tiles);
        var propRowHeight = GetMaxHeight(props);

        var atlasWidth = Math.Max(1, columns * (cellWidth + AtlasPadding));
        var atlasHeight = AtlasPadding + tileRowHeight + AtlasPadding + propRowHeight + AtlasPadding;
        var pixels = new Color[atlasWidth * atlasHeight];

        for (var index = 0; index < tiles.Length; index++)
        {
            var entry = tiles[index];
            var source = new Rectangle(
                AtlasPadding + index * (cellWidth + AtlasPadding),
                AtlasPadding,
                entry.FrameWidth,
                entry.FrameHeight);
            _sources[entry.Key] = source;
            RenderTile(entry.Key, pixels, atlasWidth, source);
        }

        var propRowY = AtlasPadding + tileRowHeight + AtlasPadding;
        for (var index = 0; index < props.Length; index++)
        {
            var entry = props[index];
            var source = new Rectangle(
                AtlasPadding + index * (cellWidth + AtlasPadding),
                propRowY,
                entry.FrameWidth,
                entry.FrameHeight);
            _sources[entry.Key] = source;
            RenderProp(entry.Key, pixels, atlasWidth, source);
        }

        _texture = new Texture2D(graphicsDevice, atlasWidth, atlasHeight);
        _texture.SetData(pixels);

        _fallbackTileSource = _sources.Values.FirstOrDefault();
        _tileSources = new Rectangle[TileCatalog.All.Count];
        for (var tileId = 0; tileId < _tileSources.Length; tileId++)
        {
            _tileSources[tileId] = _sources.TryGetValue(GetTileKey(tileId), out var source)
                ? source
                : _fallbackTileSource;
        }
    }

    public Texture2D Texture => _texture;

    public IReadOnlyDictionary<string, Rectangle> SourceRectangles => _sources;

    public Rectangle GetTileSource(int tileId)
    {
        return (uint)tileId < (uint)_tileSources.Length
            ? _tileSources[tileId]
            : _fallbackTileSource;
    }

    public bool TryGetSource(string assetKey, out Rectangle source)
    {
        ArgumentNullException.ThrowIfNull(assetKey);
        return _sources.TryGetValue(assetKey, out source);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _texture.Dispose();
    }

    private static int GetMaxWidth(SpriteAssetEntry[] entries)
    {
        var width = 1;
        foreach (var entry in entries)
        {
            width = Math.Max(width, entry.FrameWidth);
        }

        return width;
    }

    private static int GetMaxHeight(SpriteAssetEntry[] entries)
    {
        var height = 1;
        foreach (var entry in entries)
        {
            height = Math.Max(height, entry.FrameHeight);
        }

        return height;
    }

    private static string GetTileKey(int tileId)
    {
        return tileId switch
        {
            TileCatalog.Grass => "tile_dead_grass",
            TileCatalog.Path => "tile_dirt_path",
            TileCatalog.StoneFloor => "tile_cobblestone",
            TileCatalog.GraveSoil => "tile_grave_soil",
            TileCatalog.ChapelFloor => "tile_chapel_bloodstone",
            TileCatalog.Wall => "tile_ruined_wall",
            _ => "tile_cobblestone"
        };
    }

    private static void RenderTile(string key, Color[] pixels, int stride, Rectangle rect)
    {
        switch (key)
        {
            case "tile_cobblestone":
                RenderCobblestone(pixels, stride, rect);
                break;
            case "tile_moss_stone":
                RenderMossStone(pixels, stride, rect);
                break;
            case "tile_dirt_path":
                RenderDirtPath(pixels, stride, rect);
                break;
            case "tile_dead_grass":
                RenderDeadGrass(pixels, stride, rect);
                break;
            case "tile_grave_soil":
                RenderGraveSoil(pixels, stride, rect);
                break;
            case "tile_crypt_floor":
                RenderCryptFloor(pixels, stride, rect);
                break;
            case "tile_chapel_bloodstone":
                RenderChapelBloodstone(pixels, stride, rect);
                break;
            case "tile_ruined_wall":
                RenderRuinedWall(pixels, stride, rect);
                break;
            case "tile_water_dark":
                RenderWaterDark(pixels, stride, rect);
                break;
            case "tile_wooden_plank":
                RenderWoodenPlank(pixels, stride, rect);
                break;
            default:
                RenderCobblestone(pixels, stride, rect);
                break;
        }
    }

    private static void RenderProp(string key, Color[] pixels, int stride, Rectangle rect)
    {
        switch (key)
        {
            case "prop_gravestone":
                RenderGravestone(pixels, stride, rect);
                break;
            case "prop_dead_tree":
                RenderDeadTree(pixels, stride, rect);
                break;
            case "prop_iron_fence":
                RenderIronFence(pixels, stride, rect);
                break;
            case "prop_brazier_lit":
                RenderBrazierLit(pixels, stride, rect);
                break;
            case "prop_hunter_tent":
                RenderHunterTent(pixels, stride, rect);
                break;
            case "prop_barricade":
                RenderBarricade(pixels, stride, rect);
                break;
            case "prop_blood_altar":
                RenderBloodAltar(pixels, stride, rect);
                break;
            case "prop_wooden_crate":
                RenderWoodenCrate(pixels, stride, rect);
                break;
            default:
                RenderWoodenCrate(pixels, stride, rect);
                break;
        }
    }

    private static void RenderCobblestone(Color[] pixels, int stride, Rectangle rect)
    {
        const int cellSize = 8;

        for (var y = 0; y < rect.Height; y++)
        {
            var wrappedY = y & 15;
            var row = wrappedY / cellSize;
            var offset = row * (cellSize / 2);
            for (var x = 0; x < rect.Width; x++)
            {
                var wrappedX = x & 15;
                var shiftedX = (wrappedX + offset) & 15;
                var localX = shiftedX % cellSize;
                var localY = wrappedY % cellSize;
                var cellIndex = (shiftedX / cellSize) + row * 2;
                var color = GetCobbleColor(wrappedX, wrappedY, localX, localY, cellIndex, row);
                WritePixel(pixels, stride, rect, x, y, color);
            }
        }
    }

    private static Color GetCobbleColor(int x, int y, int localX, int localY, int cellIndex, int row)
    {
        if (localX == 0 || localY == 0)
        {
            return localX == 0 && localY == 0
                ? OutlineColor
                : Mix(OutlineColor, SlateDark, 0.35f);
        }

        var baseColor = (Hash(cellIndex, row, 2) & 1u) == 0 ? SlateDark : SlateMid;
        var color = Shade(baseColor, (int)(Noise01(x, y, 3) * 14f) - 7);
        if (localY == 1 || localX == 1)
        {
            color = Mix(color, Moonlight, 0.3f);
        }
        else if (localY == 7 || localX == 7)
        {
            color = Mix(color, OutlineColor, 0.35f);
        }

        return Noise01(x, y, 4) > 0.985f ? CrimsonDark : color;
    }

    private static void RenderMossStone(Color[] pixels, int stride, Rectangle rect)
    {
        const int cellSize = 8;

        for (var y = 0; y < rect.Height; y++)
        {
            var wrappedY = y & 15;
            var row = wrappedY / cellSize;
            var offset = row * (cellSize / 2);
            for (var x = 0; x < rect.Width; x++)
            {
                var wrappedX = x & 15;
                var shiftedX = (wrappedX + offset) & 15;
                var localX = shiftedX % cellSize;
                var localY = wrappedY % cellSize;
                var cellIndex = (shiftedX / cellSize) + row * 2;
                var color = GetCobbleColor(wrappedX, wrappedY, localX, localY, cellIndex, row);

                var moss = Noise01(wrappedX, wrappedY, 8);
                if (moss > 0.58f)
                {
                    color = Mix(color, moss > 0.82f ? MossLight : MossDark, 0.55f);
                }
                else if (localX == 1 && moss > 0.42f)
                {
                    color = Mix(color, MossLight, 0.35f);
                }

                WritePixel(pixels, stride, rect, x, y, color);
            }
        }
    }

    private static void RenderDirtPath(Color[] pixels, int stride, Rectangle rect)
    {
        for (var y = 0; y < rect.Height; y++)
        {
            for (var x = 0; x < rect.Width; x++)
            {
                var wrappedX = x & 15;
                var wrappedY = y & 15;
                var noise = Noise01(wrappedX, wrappedY, 11);
                var color = Mix(DirtDark, DirtMid, noise);

                if (Noise01(wrappedX, wrappedY, 12) > 0.9f)
                {
                    color = Mix(color, SlateMid, 0.45f);
                }

                var pebble = Hash(wrappedX / 4, wrappedY / 4, 13);
                if ((pebble & 7u) == 0)
                {
                    var pebbleX = (int)((pebble >> 8) & 3u);
                    var pebbleY = (int)((pebble >> 12) & 3u);
                    if (wrappedX % 4 == pebbleX && wrappedY % 4 == pebbleY)
                    {
                        color = Mix(SlateMid, Moonlight, 0.28f);
                    }
                }

                if (Noise01(wrappedX, wrappedY, 14) > 0.988f)
                {
                    color = CrimsonDark;
                }

                WritePixel(pixels, stride, rect, x, y, color);
            }
        }
    }

    private static void RenderDeadGrass(Color[] pixels, int stride, Rectangle rect)
    {
        for (var y = 0; y < rect.Height; y++)
        {
            for (var x = 0; x < rect.Width; x++)
            {
                var wrappedX = x & 15;
                var wrappedY = y & 15;
                var noise = Noise01(wrappedX, wrappedY, 21);
                var color = Mix(DirtDark, MossDark, noise * 0.7f);

                var cellHash = Hash(wrappedX / 4, wrappedY / 4, 22);
                if ((cellHash & 3u) == 0)
                {
                    var bladeX = (int)((cellHash >> 8) & 3u);
                    var bladeTop = 1 + (int)((cellHash >> 12) & 1u);
                    if (wrappedX % 4 == bladeX && wrappedY % 4 >= bladeTop)
                    {
                        color = wrappedY % 4 == 3 ? MossLight : Moonlight;
                    }
                }

                WritePixel(pixels, stride, rect, x, y, color);
            }
        }
    }

    private static void RenderGraveSoil(Color[] pixels, int stride, Rectangle rect)
    {
        for (var y = 0; y < rect.Height; y++)
        {
            for (var x = 0; x < rect.Width; x++)
            {
                var wrappedX = x & 15;
                var wrappedY = y & 15;
                var noise = Noise01(wrappedX, wrappedY, 31);
                var color = Mix(ShadowColor, DirtDark, noise);

                if (Noise01(wrappedX, wrappedY, 32) > 0.94f)
                {
                    color = Mix(color, Moonlight, 0.35f);
                }

                var fragment = Hash(wrappedX / 4, wrappedY / 4, 33);
                if ((fragment & 15u) == 0 && wrappedX % 4 == 1 && wrappedY % 4 == 2)
                {
                    color = Mix(Moonlight, SlateMid, 0.2f);
                }

                if (Noise01(wrappedX, wrappedY, 34) > 0.987f)
                {
                    color = CrimsonDark;
                }

                WritePixel(pixels, stride, rect, x, y, color);
            }
        }
    }

    private static void RenderCryptFloor(Color[] pixels, int stride, Rectangle rect)
    {
        for (var y = 0; y < rect.Height; y++)
        {
            var wrappedY = y & 15;
            var localY = wrappedY % 8;
            for (var x = 0; x < rect.Width; x++)
            {
                var wrappedX = x & 15;
                var localX = wrappedX % 8;
                Color color;

                if (localX == 0 || localY == 0)
                {
                    color = localX == 0 && localY == 0
                        ? OutlineColor
                        : Mix(OutlineColor, SlateDark, 0.3f);
                }
                else
                {
                    var cellHash = Hash(wrappedX / 8, wrappedY / 8, 41);
                    var baseColor = (cellHash & 1u) == 0 ? SlateDark : SlateMid;
                    color = Shade(baseColor, (int)(Noise01(wrappedX, wrappedY, 42) * 12f) - 6);
                    if (localX == 1 || localY == 1)
                    {
                        color = Mix(color, Moonlight, 0.22f);
                    }
                    else if (localX == 7 || localY == 7)
                    {
                        color = Mix(color, OutlineColor, 0.32f);
                    }

                    if ((Hash(wrappedX, wrappedY, 43) % 61u) == 0)
                    {
                        color = OutlineColor;
                    }
                }

                WritePixel(pixels, stride, rect, x, y, color);
            }
        }
    }

    private static void RenderChapelBloodstone(Color[] pixels, int stride, Rectangle rect)
    {
        for (var y = 0; y < rect.Height; y++)
        {
            var wrappedY = y & 15;
            var localY = wrappedY % 8;
            for (var x = 0; x < rect.Width; x++)
            {
                var wrappedX = x & 15;
                var localX = wrappedX % 8;
                Color color;

                if (localX == 0 || localY == 0)
                {
                    color = Mix(OutlineColor, SlateDark, 0.25f);
                }
                else
                {
                    var cellHash = Hash(wrappedX / 8, wrappedY / 8, 51);
                    var baseColor = (cellHash & 1u) == 0 ? SlateDark : SlateMid;
                    color = Shade(baseColor, (int)(Noise01(wrappedX, wrappedY, 52) * 10f) - 5);
                    if (localX == 1 || localY == 1)
                    {
                        color = Mix(color, Moonlight, 0.25f);
                    }

                    var vein = (wrappedX * 5 + wrappedY * 3) & 15;
                    if (vein < 2)
                    {
                        color = vein == 0 ? CrimsonBright : CrimsonDark;
                    }
                    else if (vein == 2 && Noise01(wrappedX, wrappedY, 53) > 0.5f)
                    {
                        color = Mix(CrimsonDark, SlateDark, 0.4f);
                    }
                }

                WritePixel(pixels, stride, rect, x, y, color);
            }
        }
    }

    private static void RenderRuinedWall(Color[] pixels, int stride, Rectangle rect)
    {
        const int brickHeight = 4;
        const int brickWidth = 8;

        for (var y = 0; y < rect.Height; y++)
        {
            var wrappedY = y & 15;
            var row = wrappedY / brickHeight;
            var offset = (row & 1) * (brickWidth / 2);
            for (var x = 0; x < rect.Width; x++)
            {
                var wrappedX = x & 15;
                var shiftedX = (wrappedX + offset) & 15;
                var localX = shiftedX % brickWidth;
                var localY = wrappedY % brickHeight;
                Color color;

                if (localX == 0 || localY == 0)
                {
                    color = OutlineColor;
                }
                else
                {
                    var cellHash = Hash(shiftedX / brickWidth, row, 61);
                    var baseColor = (cellHash & 1u) == 0 ? SlateDark : Mix(SlateDark, ShadowColor, 0.3f);
                    color = Shade(baseColor, (int)(Noise01(wrappedX, wrappedY, 62) * 10f) - 5);
                    if (localY == 1)
                    {
                        color = Mix(color, Moonlight, 0.18f);
                    }
                    else if (localY == 3)
                    {
                        color = Mix(color, OutlineColor, 0.4f);
                    }

                    if ((Hash(wrappedX, wrappedY, 63) % 47u) == 0 ||
                        (localX == 3 && localY == 2 && (cellHash & 4u) == 0))
                    {
                        color = OutlineColor;
                    }
                }

                WritePixel(pixels, stride, rect, x, y, color);
            }
        }
    }

    private static void RenderWaterDark(Color[] pixels, int stride, Rectangle rect)
    {
        for (var y = 0; y < rect.Height; y++)
        {
            for (var x = 0; x < rect.Width; x++)
            {
                var wrappedX = x & 15;
                var wrappedY = y & 15;
                var noise = Noise01(wrappedX, wrappedY, 71);
                var color = Mix(DeepWater, SlateDark, noise * 0.7f);

                var wave = (wrappedX + wrappedY * 2) & 7;
                if (wave == 0 || (wave == 1 && (Hash(wrappedX, wrappedY, 72) & 1u) == 0))
                {
                    color = Mix(color, Moonlight, 0.32f);
                }
                else if (wave == 4 && noise > 0.7f)
                {
                    color = Mix(color, SlateMid, 0.45f);
                }

                if (Noise01(wrappedX, wrappedY, 73) > 0.988f)
                {
                    color = CrimsonDark;
                }

                WritePixel(pixels, stride, rect, x, y, color);
            }
        }
    }

    private static void RenderWoodenPlank(Color[] pixels, int stride, Rectangle rect)
    {
        for (var y = 0; y < rect.Height; y++)
        {
            var wrappedY = y & 15;
            var row = wrappedY / 4;
            var localY = wrappedY % 4;
            var plankEnd = (row * 5 + 3) & 15;
            for (var x = 0; x < rect.Width; x++)
            {
                var wrappedX = x & 15;
                var color = Shade(
                    (row & 1) == 0 ? WoodMid : WoodDark,
                    (int)(Noise01(wrappedX, wrappedY, 81) * 12f) - 6);

                if (localY == 0 || wrappedX == plankEnd)
                {
                    color = OutlineColor;
                }
                else if (localY == 1)
                {
                    color = Mix(color, Moonlight, 0.16f);
                }
                else if (localY == 3)
                {
                    color = Mix(color, OutlineColor, 0.34f);
                }
                else if ((Hash(wrappedX, wrappedY, 82) % 17u) == 0)
                {
                    color = Mix(color, DirtDark, 0.5f);
                }

                WritePixel(pixels, stride, rect, x, y, color);
            }
        }
    }

    private static void RenderGravestone(Color[] pixels, int stride, Rectangle rect)
    {
        FillRect(pixels, stride, rect, 2, 21, 12, 3, ShadowColor);
        FillRect(pixels, stride, rect, 5, 4, 6, 1, OutlineColor);
        FillRect(pixels, stride, rect, 4, 5, 8, 1, OutlineColor);
        FillRect(pixels, stride, rect, 3, 6, 10, 2, OutlineColor);
        FillRect(pixels, stride, rect, 3, 8, 10, 13, OutlineColor);
        FillRect(pixels, stride, rect, 4, 5, 6, 1, SlateMid);
        FillRect(pixels, stride, rect, 4, 6, 8, 1, SlateMid);
        FillRect(pixels, stride, rect, 4, 7, 8, 12, SlateMid);
        FillRect(pixels, stride, rect, 5, 8, 6, 10, SlateDark);
        FillRect(pixels, stride, rect, 4, 7, 1, 12, Moonlight);
        FillRect(pixels, stride, rect, 11, 8, 1, 12, OutlineColor);

        FillRect(pixels, stride, rect, 7, 9, 2, 8, OutlineColor);
        FillRect(pixels, stride, rect, 5, 12, 6, 2, OutlineColor);
        FillRect(pixels, stride, rect, 8, 10, 1, 6, CrimsonDark);
        FillRect(pixels, stride, rect, 6, 13, 4, 1, CrimsonDark);

        FillRect(pixels, stride, rect, 2, 20, 12, 1, OutlineColor);
        FillRect(pixels, stride, rect, 3, 21, 10, 1, SlateDark);
        FillRect(pixels, stride, rect, 4, 22, 8, 1, ShadowColor);
    }

    private static void RenderDeadTree(Color[] pixels, int stride, Rectangle rect)
    {
        FillRect(pixels, stride, rect, 3, 21, 10, 2, ShadowColor);
        FillRect(pixels, stride, rect, 7, 9, 3, 13, OutlineColor);
        FillRect(pixels, stride, rect, 6, 20, 1, 3, OutlineColor);
        FillRect(pixels, stride, rect, 10, 20, 1, 3, OutlineColor);
        FillRect(pixels, stride, rect, 8, 10, 1, 11, WoodDark);
        FillRect(pixels, stride, rect, 9, 11, 1, 9, ShadowColor);
        FillRect(pixels, stride, rect, 8, 10, 1, 4, Mix(WoodMid, Moonlight, 0.2f));

        DrawLine(pixels, stride, rect, 8, 13, 3, 8, OutlineColor);
        DrawLine(pixels, stride, rect, 9, 12, 13, 6, OutlineColor);
        DrawLine(pixels, stride, rect, 7, 10, 4, 4, OutlineColor);
        DrawLine(pixels, stride, rect, 9, 9, 12, 3, OutlineColor);
        DrawLine(pixels, stride, rect, 8, 13, 3, 8, WoodDark);
        DrawLine(pixels, stride, rect, 9, 12, 13, 6, WoodDark);
        DrawLine(pixels, stride, rect, 7, 10, 4, 4, WoodDark);
        DrawLine(pixels, stride, rect, 9, 9, 12, 3, WoodDark);

        SetPixel(pixels, stride, rect, 7, 9, Moonlight);
        SetPixel(pixels, stride, rect, 7, 10, Mix(WoodMid, Moonlight, 0.25f));
        SetPixel(pixels, stride, rect, 3, 7, SlateMid);
        SetPixel(pixels, stride, rect, 4, 5, Mix(WoodMid, Moonlight, 0.25f));
        SetPixel(pixels, stride, rect, 12, 4, Moonlight);
        SetPixel(pixels, stride, rect, 11, 7, WoodDark);
        SetPixel(pixels, stride, rect, 10, 15, CrimsonDark);
    }

    private static void RenderIronFence(Color[] pixels, int stride, Rectangle rect)
    {
        FillRect(pixels, stride, rect, 1, 14, 14, 2, ShadowColor);
        for (var barX = 2; barX <= 12; barX += 5)
        {
            FillRect(pixels, stride, rect, barX, 3, 2, 12, OutlineColor);
            FillRect(pixels, stride, rect, barX, 4, 1, 10, SlateMid);
            FillRect(pixels, stride, rect, barX + 1, 5, 1, 9, ShadowColor);
            FillRect(pixels, stride, rect, barX - 1, 3, 1, 1, OutlineColor);
            FillRect(pixels, stride, rect, barX + 2, 3, 1, 1, OutlineColor);
            FillRect(pixels, stride, rect, barX, 1, 2, 2, OutlineColor);
            SetPixel(pixels, stride, rect, barX, 1, Moonlight);
        }

        FillRect(pixels, stride, rect, 1, 6, 14, 2, OutlineColor);
        FillRect(pixels, stride, rect, 1, 7, 14, 1, SlateMid);
        FillRect(pixels, stride, rect, 1, 11, 14, 2, OutlineColor);
        FillRect(pixels, stride, rect, 1, 12, 14, 1, SlateMid);
        SetPixel(pixels, stride, rect, 4, 7, Moonlight);
        SetPixel(pixels, stride, rect, 9, 12, Moonlight);
    }

    private static void RenderBrazierLit(Color[] pixels, int stride, Rectangle rect)
    {
        FillRect(pixels, stride, rect, 4, 22, 8, 2, ShadowColor);
        FillRect(pixels, stride, rect, 7, 16, 2, 7, OutlineColor);
        FillRect(pixels, stride, rect, 8, 17, 1, 5, SlateDark);
        FillRect(pixels, stride, rect, 3, 14, 10, 2, OutlineColor);
        FillRect(pixels, stride, rect, 4, 16, 8, 4, OutlineColor);
        FillRect(pixels, stride, rect, 4, 15, 8, 1, SlateMid);
        FillRect(pixels, stride, rect, 5, 16, 6, 3, SlateDark);
        FillRect(pixels, stride, rect, 4, 14, 1, 2, Moonlight);

        FillRect(pixels, stride, rect, 6, 8, 4, 6, CrimsonDark);
        FillRect(pixels, stride, rect, 7, 5, 2, 5, CrimsonBright);
        FillRect(pixels, stride, rect, 6, 9, 2, 4, CrimsonBright);
        SetPixel(pixels, stride, rect, 8, 4, Moonlight);
        SetPixel(pixels, stride, rect, 7, 5, Mix(Moonlight, CrimsonBright, 0.4f));
        SetPixel(pixels, stride, rect, 5, 10, CrimsonBright);
        SetPixel(pixels, stride, rect, 10, 8, CrimsonDark);
        SetPixel(pixels, stride, rect, 10, 11, CrimsonDark);
    }

    private static void RenderHunterTent(Color[] pixels, int stride, Rectangle rect)
    {
        FillRect(pixels, stride, rect, 2, 21, 12, 2, ShadowColor);
        FillRect(pixels, stride, rect, 7, 3, 2, 1, OutlineColor);
        FillRect(pixels, stride, rect, 6, 4, 4, 2, OutlineColor);
        FillRect(pixels, stride, rect, 5, 6, 6, 2, OutlineColor);
        FillRect(pixels, stride, rect, 4, 8, 8, 2, OutlineColor);
        FillRect(pixels, stride, rect, 3, 10, 10, 2, OutlineColor);
        FillRect(pixels, stride, rect, 2, 12, 12, 2, OutlineColor);
        FillRect(pixels, stride, rect, 1, 14, 14, 8, OutlineColor);

        FillRect(pixels, stride, rect, 7, 4, 2, 2, SlateDark);
        FillRect(pixels, stride, rect, 6, 6, 4, 2, SlateDark);
        FillRect(pixels, stride, rect, 5, 8, 6, 2, SlateDark);
        FillRect(pixels, stride, rect, 4, 10, 8, 2, SlateMid);
        FillRect(pixels, stride, rect, 3, 12, 10, 2, SlateMid);
        FillRect(pixels, stride, rect, 2, 14, 12, 6, SlateMid);
        FillRect(pixels, stride, rect, 3, 15, 4, 3, SlateDark);
        FillRect(pixels, stride, rect, 9, 16, 4, 3, ShadowColor);

        DrawLine(pixels, stride, rect, 7, 4, 2, 19, Mix(SlateMid, Moonlight, 0.25f));
        DrawLine(pixels, stride, rect, 8, 5, 13, 18, ShadowColor);
        FillRect(pixels, stride, rect, 7, 15, 3, 6, OutlineColor);
        FillRect(pixels, stride, rect, 8, 17, 2, 3, ShadowColor);
        FillRect(pixels, stride, rect, 8, 4, 2, 1, CrimsonDark);
        FillRect(pixels, stride, rect, 10, 5, 3, 1, CrimsonBright);
        FillRect(pixels, stride, rect, 12, 4, 2, 2, CrimsonDark);
    }

    private static void RenderBarricade(Color[] pixels, int stride, Rectangle rect)
    {
        FillRect(pixels, stride, rect, 1, 14, 14, 2, ShadowColor);
        DrawLine(pixels, stride, rect, 3, 14, 13, 2, OutlineColor);
        DrawLine(pixels, stride, rect, 2, 13, 12, 1, OutlineColor);
        DrawLine(pixels, stride, rect, 2, 2, 13, 14, OutlineColor);
        DrawLine(pixels, stride, rect, 3, 1, 14, 13, OutlineColor);
        DrawLine(pixels, stride, rect, 4, 12, 12, 3, WoodMid);
        DrawLine(pixels, stride, rect, 3, 12, 11, 3, WoodDark);
        DrawLine(pixels, stride, rect, 3, 3, 12, 12, WoodMid);
        DrawLine(pixels, stride, rect, 4, 3, 13, 12, WoodDark);
        FillRect(pixels, stride, rect, 2, 6, 12, 2, OutlineColor);
        FillRect(pixels, stride, rect, 3, 7, 10, 1, WoodMid);
        SetPixel(pixels, stride, rect, 5, 7, Moonlight);
        SetPixel(pixels, stride, rect, 4, 4, Mix(WoodMid, Moonlight, 0.35f));
        SetPixel(pixels, stride, rect, 11, 11, CrimsonDark);
    }

    private static void RenderBloodAltar(Color[] pixels, int stride, Rectangle rect)
    {
        FillRect(pixels, stride, rect, 1, 21, 14, 3, ShadowColor);
        FillRect(pixels, stride, rect, 2, 9, 12, 12, OutlineColor);
        FillRect(pixels, stride, rect, 3, 10, 10, 10, SlateMid);
        FillRect(pixels, stride, rect, 3, 10, 1, 10, Moonlight);
        FillRect(pixels, stride, rect, 12, 10, 1, 10, OutlineColor);
        FillRect(pixels, stride, rect, 4, 11, 8, 8, SlateDark);
        FillRect(pixels, stride, rect, 1, 8, 14, 2, OutlineColor);
        FillRect(pixels, stride, rect, 2, 9, 12, 1, Mix(SlateMid, Moonlight, 0.35f));
        FillRect(pixels, stride, rect, 4, 11, 8, 1, Mix(SlateDark, Moonlight, 0.15f));

        FillRect(pixels, stride, rect, 7, 5, 2, 4, OutlineColor);
        FillRect(pixels, stride, rect, 5, 6, 6, 2, OutlineColor);
        FillRect(pixels, stride, rect, 8, 6, 1, 2, CrimsonBright);
        FillRect(pixels, stride, rect, 6, 7, 4, 1, CrimsonDark);
        SetPixel(pixels, stride, rect, 7, 5, Moonlight);

        FillRect(pixels, stride, rect, 2, 20, 12, 2, CrimsonDark);
        FillRect(pixels, stride, rect, 3, 21, 10, 1, CrimsonBright);
        FillRect(pixels, stride, rect, 5, 22, 6, 1, CrimsonDark);
        SetPixel(pixels, stride, rect, 4, 21, Moonlight);
    }

    private static void RenderWoodenCrate(Color[] pixels, int stride, Rectangle rect)
    {
        FillRect(pixels, stride, rect, 2, 2, 12, 12, OutlineColor);
        FillRect(pixels, stride, rect, 3, 3, 10, 10, WoodMid);
        FillRect(pixels, stride, rect, 4, 4, 8, 8, WoodDark);
        FillRect(pixels, stride, rect, 3, 3, 10, 1, Mix(WoodMid, Moonlight, 0.2f));
        FillRect(pixels, stride, rect, 3, 4, 1, 9, Mix(WoodMid, Moonlight, 0.15f));
        FillRect(pixels, stride, rect, 4, 6, 8, 1, OutlineColor);
        FillRect(pixels, stride, rect, 4, 10, 8, 1, OutlineColor);
        DrawLine(pixels, stride, rect, 4, 4, 11, 11, OutlineColor);
        DrawLine(pixels, stride, rect, 11, 4, 4, 11, OutlineColor);
        SetPixel(pixels, stride, rect, 5, 5, Mix(WoodMid, Moonlight, 0.3f));
        SetPixel(pixels, stride, rect, 10, 10, CrimsonDark);
    }

    private static void WritePixel(Color[] pixels, int stride, Rectangle rect, int x, int y, Color color)
    {
        if ((uint)x >= (uint)rect.Width || (uint)y >= (uint)rect.Height)
        {
            return;
        }

        pixels[(rect.Y + y) * stride + rect.X + x] = color;
    }

    private static void SetPixel(Color[] pixels, int stride, Rectangle rect, int x, int y, Color color)
    {
        WritePixel(pixels, stride, rect, x, y, color);
    }

    private static void FillRect(
        Color[] pixels,
        int stride,
        Rectangle rect,
        int x,
        int y,
        int width,
        int height,
        Color color)
    {
        for (var py = y; py < y + height; py++)
        {
            for (var px = x; px < x + width; px++)
            {
                WritePixel(pixels, stride, rect, px, py, color);
            }
        }
    }

    private static void DrawLine(
        Color[] pixels,
        int stride,
        Rectangle rect,
        int x0,
        int y0,
        int x1,
        int y1,
        Color color)
    {
        var dx = Math.Abs(x1 - x0);
        var sx = x0 < x1 ? 1 : -1;
        var dy = -Math.Abs(y1 - y0);
        var sy = y0 < y1 ? 1 : -1;
        var error = dx + dy;

        while (true)
        {
            WritePixel(pixels, stride, rect, x0, y0, color);
            if (x0 == x1 && y0 == y1)
            {
                break;
            }

            var doubled = 2 * error;
            if (doubled >= dy)
            {
                error += dy;
                x0 += sx;
            }

            if (doubled <= dx)
            {
                error += dx;
                y0 += sy;
            }
        }
    }

    private static uint Hash(int x, int y, int salt)
    {
        unchecked
        {
            var hash = (uint)Seed;
            hash ^= (uint)(x * 374761393);
            hash ^= (uint)(y * 668265263);
            hash ^= (uint)(salt * 2246822519);
            hash ^= hash >> 13;
            hash *= 1274126177u;
            hash ^= hash >> 16;
            return hash;
        }
    }

    private static float Noise01(int x, int y, int salt)
    {
        return (Hash(x, y, salt) & 0xFFFFu) / 65535f;
    }

    private static Color Shade(Color color, int amount)
    {
        return new Color(
            (byte)Math.Clamp(color.R + amount, 0, 255),
            (byte)Math.Clamp(color.G + amount, 0, 255),
            (byte)Math.Clamp(color.B + amount, 0, 255),
            color.A);
    }

    private static Color Mix(Color from, Color to, float amount)
    {
        var t = Math.Clamp(amount, 0f, 1f);
        return new Color(
            (byte)(from.R + (to.R - from.R) * t),
            (byte)(from.G + (to.G - from.G) * t),
            (byte)(from.B + (to.B - from.B) * t),
            (byte)(from.A + (to.A - from.A) * t));
    }
}
