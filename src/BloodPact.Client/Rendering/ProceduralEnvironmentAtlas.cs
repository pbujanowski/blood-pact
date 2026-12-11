using BloodPact.Core.Content;
using BloodPact.Core.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BloodPact.Client.Rendering;

/// <summary>
/// Packs every 32x32 tile and 32x32/32x48 prop into one procedural HD pixel-art atlas.
/// The palette comes from <see cref="GothicPalette"/>: inked outlines, a 45-degree
/// top-left moonlight rim, carved stone, emerald moss, warm timber and crimson runes.
/// All noise is driven by a fixed <c>1337</c> seed so the generated tiles repeat without
/// edge seams at one world tile per 32 screen pixels.
/// </summary>
public sealed class ProceduralEnvironmentAtlas : IDisposable
{
    private const int Seed = 1337;
    private const int AtlasPadding = 1;
    private const int TileBorder = 1;

    private static readonly Color OutlineColor = GothicPalette.Ink;
    private static readonly Color SlateDark = GothicPalette.ShadowMid;
    private static readonly Color SlateMid = GothicPalette.StoneBase;
    private static readonly Color SlateLight = GothicPalette.StoneLit;
    private static readonly Color CrimsonDark = GothicPalette.BloodDried;
    private static readonly Color CrimsonBright = GothicPalette.BloodGlow;
    private static readonly Color Moonlight = GothicPalette.MoonRim;
    private static readonly Color ShadowColor = GothicPalette.ShadowDeep;
    private static readonly Color MossDark = GothicPalette.MossDeep;
    private static readonly Color MossMid = GothicPalette.MossMid;
    private static readonly Color MossLight = GothicPalette.MossBright;
    private static readonly Color DirtDark = GothicPalette.WoodDark;
    private static readonly Color DirtMid = GothicPalette.WoodMid;
    private static readonly Color DeepWater = GothicPalette.ShadowDeep;
    private static readonly Color WoodDark = GothicPalette.WoodDark;
    private static readonly Color WoodMid = GothicPalette.WoodMid;
    private static readonly Color WoodLight = GothicPalette.WoodHighlight;
    private static readonly Color Gold = GothicPalette.GoldTrim;
    private static readonly Color Ember = GothicPalette.Ember;
    private static readonly Color EmberCore = GothicPalette.EmberCore;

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
        var cellPitch = cellWidth + TileBorder * 2 + AtlasPadding;
        var tileRowHeight = GetMaxHeight(tiles) + TileBorder * 2;
        var propRowHeight = GetMaxHeight(props);

        var atlasWidth = Math.Max(1, columns * cellPitch + AtlasPadding);
        var atlasHeight = AtlasPadding + tileRowHeight + AtlasPadding + propRowHeight + AtlasPadding;
        var pixels = new Color[atlasWidth * atlasHeight];

        for (var index = 0; index < tiles.Length; index++)
        {
            var entry = tiles[index];
            var source = new Rectangle(
                AtlasPadding + index * cellPitch + TileBorder,
                AtlasPadding + TileBorder,
                entry.FrameWidth,
                entry.FrameHeight);
            _sources[entry.Key] = source;
            RenderTile(entry.Key, pixels, atlasWidth, source);
            ExtrudeEdges(pixels, atlasWidth, source, TileBorder);
        }

        var propRowY = AtlasPadding + tileRowHeight + AtlasPadding;
        for (var index = 0; index < props.Length; index++)
        {
            var entry = props[index];
            var source = new Rectangle(
                AtlasPadding + index * cellPitch + TileBorder,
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
            case "tile_roof_slate":
                RenderRoofSlate(pixels, stride, rect);
                break;
            case "tile_roof_thatch":
                RenderRoofThatch(pixels, stride, rect);
                break;
            case "tile_wall_front_facade":
                RenderWallFrontFacade(pixels, stride, rect);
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
        const int cellSize = 16;

        for (var y = 0; y < rect.Height; y++)
        {
            var wrappedY = y & 31;
            var row = wrappedY / cellSize;
            var offset = row * (cellSize / 2);
            for (var x = 0; x < rect.Width; x++)
            {
                var wrappedX = x & 31;
                var shiftedX = (wrappedX + offset) & 31;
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
        // Two-pixel mortar seams keep the bevel readable at 32x32.
        if (localX < 2 || localY < 2)
        {
            return localX == 0 || localY == 0
                ? OutlineColor
                : Mix(OutlineColor, SlateDark, 0.35f);
        }

        var baseColor = (Hash(cellIndex, row, 2) & 1u) == 0 ? SlateDark : SlateMid;
        var color = Shade(baseColor, (int)(Noise01(x, y, 3) * 16f) - 8);
        if (localY == 2 || localX == 2)
        {
            color = Mix(color, Moonlight, 0.38f);
        }
        else if (localY == 3 || localX == 3)
        {
            color = Mix(color, Moonlight, 0.18f);
        }
        else if (localY == 14 || localX == 14)
        {
            color = Mix(color, OutlineColor, 0.42f);
        }
        else if (localY == 13 || localX == 13)
        {
            color = Mix(color, ShadowColor, 0.35f);
        }

        if (Noise01(x, y, 4) > 0.985f)
        {
            color = CrimsonDark;
        }

        return color;
    }

    private static void RenderMossStone(Color[] pixels, int stride, Rectangle rect)
    {
        const int cellSize = 16;

        for (var y = 0; y < rect.Height; y++)
        {
            var wrappedY = y & 31;
            var row = wrappedY / cellSize;
            var offset = row * (cellSize / 2);
            for (var x = 0; x < rect.Width; x++)
            {
                var wrappedX = x & 31;
                var shiftedX = (wrappedX + offset) & 31;
                var localX = shiftedX % cellSize;
                var localY = wrappedY % cellSize;
                var cellIndex = (shiftedX / cellSize) + row * 2;
                var color = GetCobbleColor(wrappedX, wrappedY, localX, localY, cellIndex, row);

                var moss = Noise01(wrappedX, wrappedY, 8);
                if (moss > 0.62f)
                {
                    color = Mix(color, moss > 0.84f ? MossLight : MossDark, 0.62f);
                }
                else if (localX == 2 && moss > 0.46f)
                {
                    color = Mix(color, MossMid, 0.45f);
                }

                // Lush tufts rising from mortar seams.
                if (localX >= 2 && localX <= 5 && moss > 0.74f && localY > 4 && localY < 11)
                {
                    color = localX == 2 ? MossLight : MossMid;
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
                var wrappedX = x & 31;
                var wrappedY = y & 31;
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
                        color = Mix(SlateMid, Moonlight, 0.34f);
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
                var wrappedX = x & 31;
                var wrappedY = y & 31;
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
                var wrappedX = x & 31;
                var wrappedY = y & 31;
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

                // Bone shards half-buried in the soil.
                if ((fragment & 31u) == 0 && wrappedX % 4 < 2 && wrappedY % 4 == 3)
                {
                    color = Mix(SlateLight, Moonlight, 0.3f);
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
            var wrappedY = y & 31;
            var localY = wrappedY % 16;
            for (var x = 0; x < rect.Width; x++)
            {
                var wrappedX = x & 31;
                var localX = wrappedX % 16;
                Color color;

                if (localX < 2 || localY < 2)
                {
                    color = localX == 0 || localY == 0
                        ? OutlineColor
                        : Mix(OutlineColor, SlateDark, 0.3f);
                }
                else
                {
                    var cellHash = Hash(wrappedX / 16, wrappedY / 16, 41);
                    var baseColor = (cellHash & 1u) == 0 ? SlateDark : SlateMid;
                    color = Shade(baseColor, (int)(Noise01(wrappedX, wrappedY, 42) * 14f) - 7);
                    if (localX == 2 || localY == 2)
                    {
                        color = Mix(color, Moonlight, 0.28f);
                    }
                    else if (localX == 15 || localY == 15)
                    {
                        color = Mix(color, OutlineColor, 0.36f);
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
            var wrappedY = y & 31;
            var localY = wrappedY % 16;
            for (var x = 0; x < rect.Width; x++)
            {
                var wrappedX = x & 31;
                var localX = wrappedX % 16;
                Color color;

                if (localX < 2 || localY < 2)
                {
                    color = Mix(OutlineColor, SlateDark, 0.25f);
                }
                else
                {
                    var cellHash = Hash(wrappedX / 16, wrappedY / 16, 51);
                    var baseColor = (cellHash & 1u) == 0 ? SlateDark : SlateMid;
                    color = Shade(baseColor, (int)(Noise01(wrappedX, wrappedY, 52) * 12f) - 6);
                    if (localX == 2 || localY == 2)
                    {
                        color = Mix(color, Moonlight, 0.3f);
                    }

                    var vein = (wrappedX * 5 + wrappedY * 3) & 31;
                    if (vein < 3)
                    {
                        color = vein < 2 ? CrimsonBright : CrimsonDark;
                    }
                    else if (vein == 3 && Noise01(wrappedX, wrappedY, 53) > 0.5f)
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
        const int brickHeight = 8;
        const int brickWidth = 16;

        for (var y = 0; y < rect.Height; y++)
        {
            var wrappedY = y & 31;
            var row = wrappedY / brickHeight;
            var offset = (row & 1) * (brickWidth / 2);
            for (var x = 0; x < rect.Width; x++)
            {
                var wrappedX = x & 31;
                var shiftedX = (wrappedX + offset) & 31;
                var localX = shiftedX % brickWidth;
                var localY = wrappedY % brickHeight;
                Color color;

                if (localX < 2 || localY == 0)
                {
                    color = OutlineColor;
                }
                else
                {
                    var cellHash = Hash(shiftedX / brickWidth, row, 61);
                    var baseColor = (cellHash & 1u) == 0 ? SlateDark : Mix(SlateDark, ShadowColor, 0.3f);
                    color = Shade(baseColor, (int)(Noise01(wrappedX, wrappedY, 62) * 12f) - 6);
                    if (localY == 1)
                    {
                        color = Mix(color, Moonlight, 0.24f);
                    }
                    else if (localY == 7)
                    {
                        color = Mix(color, OutlineColor, 0.4f);
                    }

                    if ((Hash(wrappedX, wrappedY, 63) % 47u) == 0 ||
                        (localX == 6 && localY == 4 && (cellHash & 4u) == 0))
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
                var wrappedX = x & 31;
                var wrappedY = y & 31;
                var noise = Noise01(wrappedX, wrappedY, 71);
                var color = Mix(DeepWater, SlateDark, noise * 0.7f);

                var wave = (wrappedX + wrappedY * 2) & 15;
                if (wave == 0 || (wave == 1 && (Hash(wrappedX, wrappedY, 72) & 1u) == 0))
                {
                    color = Mix(color, Moonlight, 0.38f);
                }
                else if (wave == 8 && noise > 0.7f)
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
            var wrappedY = y & 31;
            var row = wrappedY / 8;
            var localY = wrappedY % 8;
            var plankEnd = (row * 11 + 7) & 31;
            for (var x = 0; x < rect.Width; x++)
            {
                var wrappedX = x & 31;
                var color = Shade(
                    (row & 1) == 0 ? WoodMid : WoodDark,
                    (int)(Noise01(wrappedX, wrappedY, 81) * 14f) - 7);

                if (localY == 0 || wrappedX == plankEnd)
                {
                    color = OutlineColor;
                }
                else if (localY == 1)
                {
                    color = Mix(color, Moonlight, 0.2f);
                }
                else if (localY == 7)
                {
                    color = Mix(color, OutlineColor, 0.34f);
                }
                else if ((Hash(wrappedX, wrappedY, 82) % 17u) == 0)
                {
                    color = Mix(color, DirtDark, 0.5f);
                }

                // Iron nail heads along each plank.
                if (localY == 3 && (wrappedX & 15) == 5)
                {
                    color = SlateLight;
                }

                WritePixel(pixels, stride, rect, x, y, color);
            }
        }
    }

    private static void RenderRoofSlate(Color[] pixels, int stride, Rectangle rect)
    {
        const int shingleWidth = 16;
        const int shingleHeight = 8;

        for (var y = 0; y < rect.Height; y++)
        {
            var wrappedY = y & 31;
            var row = wrappedY / shingleHeight;
            var offset = (row & 1) * (shingleWidth / 2);
            for (var x = 0; x < rect.Width; x++)
            {
                var wrappedX = x & 31;
                var shiftedX = (wrappedX + offset) & 31;
                var localX = shiftedX % shingleWidth;
                var localY = wrappedY % shingleHeight;
                Color color;

                if (localX == 0 || localY == 0)
                {
                    color = OutlineColor;
                }
                else
                {
                    var cellHash = Hash(shiftedX / shingleWidth, row, 91);
                    var baseColor = (cellHash & 1u) == 0 ? SlateDark : Shade(SlateMid, -18);
                    color = Shade(baseColor, (int)(Noise01(wrappedX, wrappedY, 92) * 12f) - 6);
                    if (localY == 1)
                    {
                        color = Mix(color, Moonlight, 0.5f);
                    }
                    else if (localY == shingleHeight - 1)
                    {
                        color = Mix(color, ShadowColor, 0.55f);
                    }
                    else if (localX == shingleWidth - 1)
                    {
                        color = Mix(color, ShadowColor, 0.4f);
                    }
                }

                WritePixel(pixels, stride, rect, x, y, color);
            }
        }
    }

    private static void RenderRoofThatch(Color[] pixels, int stride, Rectangle rect)
    {
        const int strawHeight = 4;

        for (var y = 0; y < rect.Height; y++)
        {
            var wrappedY = y & 31;
            var localY = wrappedY % strawHeight;
            for (var x = 0; x < rect.Width; x++)
            {
                var wrappedX = x & 31;
                var color = Shade(
                    (wrappedY / strawHeight & 1) == 0 ? WoodMid : WoodDark,
                    (int)(Noise01(wrappedX, wrappedY, 101) * 20f) - 10);

                if (localY == 0)
                {
                    color = Mix(color, WoodLight, 0.55f);
                }
                else if (localY == strawHeight - 1)
                {
                    color = Mix(color, OutlineColor, 0.5f);
                }
                else if ((Hash(wrappedX, wrappedY, 102) % 19u) == 0)
                {
                    color = Mix(color, Gold, 0.35f);
                }

                if ((Hash(wrappedX / 2, wrappedY / 2, 103) % 23u) == 0)
                {
                    color = Mix(color, MossDark, 0.45f);
                }

                WritePixel(pixels, stride, rect, x, y, color);
            }
        }
    }

    private static void RenderWallFrontFacade(Color[] pixels, int stride, Rectangle rect)
    {
        const int beamHeight = 8;

        for (var y = 0; y < rect.Height; y++)
        {
            var wrappedY = y & 31;
            for (var x = 0; x < rect.Width; x++)
            {
                var wrappedX = x & 31;
                var color = Shade(SlateMid, (int)(Noise01(wrappedX, wrappedY, 111) * 10f) - 5);

                // Dark timber frame: base beam, top beam and vertical studs.
                if (wrappedY >= 30 || wrappedY < 2 || wrappedX < 2 || wrappedX > 29 ||
                    (wrappedX >= 14 && wrappedX <= 16))
                {
                    color = wrappedX == 0 || wrappedY == 0
                        ? OutlineColor
                        : WoodDark;
                }
                else if (wrappedY == 2 || wrappedX == 2)
                {
                    color = Mix(color, Moonlight, 0.3f);
                }
                else if (wrappedY == beamHeight && wrappedX > 3 && wrappedX < 12)
                {
                    color = WoodMid;
                }

                // Small shuttered window cut into the plaster.
                if (wrappedX >= 6 && wrappedX <= 11 && wrappedY >= 12 && wrappedY <= 22)
                {
                    var pane = (wrappedX & 1) == 0 && (wrappedY & 1) == 0;
                    color = pane ? EmberCore : ShadowColor;
                    if (wrappedX == 6 || wrappedX == 11 || wrappedY == 12 || wrappedY == 22)
                    {
                        color = WoodDark;
                    }
                }

                WritePixel(pixels, stride, rect, x, y, color);
            }
        }
    }

    private static void RenderGravestone(Color[] pixels, int stride, Rectangle rect)
    {
        FillRect(pixels, stride, rect, 3, 41, 26, 4, ShadowColor);
        FillRect(pixels, stride, rect, 12, 8, 8, 2, OutlineColor);
        FillRect(pixels, stride, rect, 8, 10, 16, 2, OutlineColor);
        FillRect(pixels, stride, rect, 6, 12, 20, 4, OutlineColor);
        FillRect(pixels, stride, rect, 6, 16, 20, 25, OutlineColor);
        FillRect(pixels, stride, rect, 7, 13, 18, 3, SlateMid);
        FillRect(pixels, stride, rect, 8, 11, 16, 2, SlateMid);
        FillRect(pixels, stride, rect, 8, 16, 16, 24, SlateMid);
        FillRect(pixels, stride, rect, 10, 18, 12, 20, SlateDark);
        FillRect(pixels, stride, rect, 8, 16, 2, 24, Moonlight);
        FillRect(pixels, stride, rect, 9, 17, 1, 22, SlateLight);
        FillRect(pixels, stride, rect, 22, 16, 2, 24, ShadowColor);
        FillRect(pixels, stride, rect, 10, 12, 12, 2, SlateLight);

        // Carved skull relief with hollow eyes and a cross below.
        FillRect(pixels, stride, rect, 13, 20, 6, 5, SlateLight);
        FillRect(pixels, stride, rect, 12, 25, 8, 4, Moonlight);
        FillRect(pixels, stride, rect, 14, 21, 2, 2, OutlineColor);
        FillRect(pixels, stride, rect, 18, 21, 2, 2, OutlineColor);
        FillRect(pixels, stride, rect, 15, 24, 3, 1, OutlineColor);
        FillRect(pixels, stride, rect, 13, 26, 1, 3, OutlineColor);
        FillRect(pixels, stride, rect, 18, 26, 1, 3, OutlineColor);
        FillRect(pixels, stride, rect, 16, 30, 1, 8, CrimsonDark);
        FillRect(pixels, stride, rect, 15, 32, 3, 1, CrimsonDark);

        FillRect(pixels, stride, rect, 5, 40, 22, 2, OutlineColor);
        FillRect(pixels, stride, rect, 6, 41, 20, 2, SlateDark);
        FillRect(pixels, stride, rect, 8, 43, 16, 2, ShadowColor);
    }

    private static void RenderDeadTree(Color[] pixels, int stride, Rectangle rect)
    {
        FillRect(pixels, stride, rect, 4, 42, 24, 3, ShadowColor);
        FillRect(pixels, stride, rect, 13, 12, 7, 32, OutlineColor);
        FillRect(pixels, stride, rect, 10, 40, 4, 5, OutlineColor);
        FillRect(pixels, stride, rect, 20, 40, 4, 5, OutlineColor);
        FillRect(pixels, stride, rect, 14, 14, 2, 27, WoodDark);
        FillRect(pixels, stride, rect, 16, 16, 2, 24, WoodMid);
        FillRect(pixels, stride, rect, 18, 18, 1, 20, ShadowColor);
        FillRect(pixels, stride, rect, 14, 14, 1, 14, WoodLight);

        // Gnarled branches reaching out from the trunk.
        DrawLine(pixels, stride, rect, 15, 22, 5, 12, OutlineColor);
        DrawLine(pixels, stride, rect, 16, 20, 26, 8, OutlineColor);
        DrawLine(pixels, stride, rect, 14, 15, 7, 5, OutlineColor);
        DrawLine(pixels, stride, rect, 18, 14, 24, 3, OutlineColor);
        DrawLine(pixels, stride, rect, 15, 22, 5, 12, WoodDark);
        DrawLine(pixels, stride, rect, 16, 20, 26, 8, WoodDark);
        DrawLine(pixels, stride, rect, 14, 15, 7, 5, WoodMid);
        DrawLine(pixels, stride, rect, 18, 14, 24, 3, WoodMid);
        DrawLine(pixels, stride, rect, 7, 12, 3, 9, WoodLight);
        DrawLine(pixels, stride, rect, 24, 8, 28, 5, WoodLight);
        DrawLine(pixels, stride, rect, 13, 32, 7, 38, WoodDark);
        DrawLine(pixels, stride, rect, 20, 30, 27, 37, WoodDark);

        SetPixel(pixels, stride, rect, 14, 14, Moonlight);
        SetPixel(pixels, stride, rect, 13, 15, WoodLight);
        SetPixel(pixels, stride, rect, 4, 11, SlateMid);
        SetPixel(pixels, stride, rect, 26, 7, Moonlight);
        SetPixel(pixels, stride, rect, 20, 26, CrimsonDark);
    }

    private static void RenderIronFence(Color[] pixels, int stride, Rectangle rect)
    {
        FillRect(pixels, stride, rect, 2, 27, 28, 3, ShadowColor);
        for (var barX = 5; barX <= 23; barX += 6)
        {
            FillRect(pixels, stride, rect, barX, 5, 3, 23, OutlineColor);
            FillRect(pixels, stride, rect, barX, 6, 2, 20, SlateMid);
            FillRect(pixels, stride, rect, barX + 2, 8, 1, 17, ShadowColor);
            FillRect(pixels, stride, rect, barX - 1, 5, 2, 2, OutlineColor);
            FillRect(pixels, stride, rect, barX + 2, 5, 2, 2, OutlineColor);
            FillRect(pixels, stride, rect, barX, 2, 3, 3, OutlineColor);
            SetPixel(pixels, stride, rect, barX, 2, Moonlight);
            SetPixel(pixels, stride, rect, barX + 1, 6, SlateLight);
        }

        FillRect(pixels, stride, rect, 2, 11, 28, 3, OutlineColor);
        FillRect(pixels, stride, rect, 3, 12, 26, 2, SlateMid);
        FillRect(pixels, stride, rect, 2, 21, 28, 3, OutlineColor);
        FillRect(pixels, stride, rect, 3, 22, 26, 2, SlateMid);
        SetPixel(pixels, stride, rect, 8, 12, Moonlight);
        SetPixel(pixels, stride, rect, 20, 22, Moonlight);
    }

    private static void RenderBrazierLit(Color[] pixels, int stride, Rectangle rect)
    {
        FillRect(pixels, stride, rect, 5, 43, 22, 3, ShadowColor);
        FillRect(pixels, stride, rect, 14, 33, 4, 11, OutlineColor);
        FillRect(pixels, stride, rect, 15, 34, 2, 9, SlateDark);
        FillRect(pixels, stride, rect, 8, 29, 16, 3, OutlineColor);
        FillRect(pixels, stride, rect, 9, 32, 14, 6, OutlineColor);
        FillRect(pixels, stride, rect, 9, 30, 14, 2, SlateLight);
        FillRect(pixels, stride, rect, 11, 32, 10, 5, SlateDark);
        FillRect(pixels, stride, rect, 8, 29, 2, 3, Moonlight);

        // Bright animated-style ember bed.
        FillRect(pixels, stride, rect, 11, 24, 10, 6, CrimsonDark);
        FillRect(pixels, stride, rect, 12, 18, 8, 7, Ember);
        FillRect(pixels, stride, rect, 14, 14, 4, 5, EmberCore);
        FillRect(pixels, stride, rect, 13, 20, 3, 5, EmberCore);
        FillRect(pixels, stride, rect, 18, 21, 2, 3, EmberCore);
        SetPixel(pixels, stride, rect, 15, 12, EmberCore);
        SetPixel(pixels, stride, rect, 16, 13, Moonlight);
        SetPixel(pixels, stride, rect, 11, 23, Ember);
        SetPixel(pixels, stride, rect, 20, 22, Ember);
        SetPixel(pixels, stride, rect, 13, 16, GothicPalette.BloodGlow);
        SetPixel(pixels, stride, rect, 19, 17, GothicPalette.BloodGlow);
        SetPixel(pixels, stride, rect, 10, 26, CrimsonBright);
        SetPixel(pixels, stride, rect, 21, 27, CrimsonBright);
    }

    private static void RenderHunterTent(Color[] pixels, int stride, Rectangle rect)
    {
        FillRect(pixels, stride, rect, 4, 42, 24, 4, ShadowColor);
        FillRect(pixels, stride, rect, 15, 8, 3, 2, OutlineColor);
        FillRect(pixels, stride, rect, 13, 10, 7, 3, OutlineColor);
        FillRect(pixels, stride, rect, 11, 13, 11, 4, OutlineColor);
        FillRect(pixels, stride, rect, 9, 17, 15, 4, OutlineColor);
        FillRect(pixels, stride, rect, 7, 21, 19, 4, OutlineColor);
        FillRect(pixels, stride, rect, 5, 25, 23, 4, OutlineColor);
        FillRect(pixels, stride, rect, 3, 29, 27, 13, OutlineColor);

        FillRect(pixels, stride, rect, 14, 10, 5, 3, SlateDark);
        FillRect(pixels, stride, rect, 12, 13, 9, 4, SlateDark);
        FillRect(pixels, stride, rect, 10, 17, 13, 4, SlateDark);
        FillRect(pixels, stride, rect, 8, 21, 17, 4, SlateMid);
        FillRect(pixels, stride, rect, 6, 25, 21, 4, SlateMid);
        FillRect(pixels, stride, rect, 4, 29, 25, 12, SlateMid);
        FillRect(pixels, stride, rect, 6, 31, 7, 7, SlateDark);
        FillRect(pixels, stride, rect, 19, 33, 8, 6, ShadowColor);
        FillRect(pixels, stride, rect, 4, 29, 2, 12, SlateLight);

        DrawLine(pixels, stride, rect, 15, 10, 4, 40, Mix(SlateMid, Moonlight, 0.3f));
        DrawLine(pixels, stride, rect, 17, 12, 27, 39, ShadowColor);
        FillRect(pixels, stride, rect, 14, 31, 7, 12, OutlineColor);
        FillRect(pixels, stride, rect, 16, 34, 3, 7, ShadowColor);
        FillRect(pixels, stride, rect, 15, 9, 5, 1, Gold);
        FillRect(pixels, stride, rect, 19, 10, 7, 2, CrimsonBright);
        FillRect(pixels, stride, rect, 25, 9, 3, 3, CrimsonDark);
    }

    private static void RenderBarricade(Color[] pixels, int stride, Rectangle rect)
    {
        FillRect(pixels, stride, rect, 2, 27, 28, 3, ShadowColor);
        DrawLine(pixels, stride, rect, 6, 27, 26, 4, OutlineColor);
        DrawLine(pixels, stride, rect, 5, 25, 25, 2, OutlineColor);
        DrawLine(pixels, stride, rect, 4, 5, 26, 27, OutlineColor);
        DrawLine(pixels, stride, rect, 6, 3, 28, 25, OutlineColor);
        DrawLine(pixels, stride, rect, 8, 24, 25, 5, WoodMid);
        DrawLine(pixels, stride, rect, 7, 24, 24, 5, WoodDark);
        DrawLine(pixels, stride, rect, 6, 7, 23, 25, WoodMid);
        DrawLine(pixels, stride, rect, 7, 7, 24, 25, WoodDark);
        FillRect(pixels, stride, rect, 3, 13, 26, 3, OutlineColor);
        FillRect(pixels, stride, rect, 4, 14, 24, 2, WoodMid);
        FillRect(pixels, stride, rect, 4, 14, 8, 1, WoodLight);
        SetPixel(pixels, stride, rect, 9, 14, Moonlight);
        SetPixel(pixels, stride, rect, 12, 25, SlateLight);
        SetPixel(pixels, stride, rect, 22, 24, CrimsonDark);
    }

    private static void RenderBloodAltar(Color[] pixels, int stride, Rectangle rect)
    {
        FillRect(pixels, stride, rect, 3, 43, 26, 4, ShadowColor);
        FillRect(pixels, stride, rect, 4, 30, 24, 13, OutlineColor);
        FillRect(pixels, stride, rect, 6, 31, 20, 11, SlateMid);
        FillRect(pixels, stride, rect, 6, 31, 3, 11, Moonlight);
        FillRect(pixels, stride, rect, 23, 31, 3, 11, ShadowColor);
        FillRect(pixels, stride, rect, 8, 33, 16, 8, SlateDark);
        FillRect(pixels, stride, rect, 3, 27, 26, 4, OutlineColor);
        FillRect(pixels, stride, rect, 5, 28, 22, 3, SlateMid);
        FillRect(pixels, stride, rect, 5, 28, 22, 1, SlateLight);
        FillRect(pixels, stride, rect, 8, 33, 16, 2, Mix(SlateDark, Moonlight, 0.16f));

        // Glowing crimson runes carved into the altar face.
        FillRect(pixels, stride, rect, 15, 36, 2, 5, CrimsonBright);
        FillRect(pixels, stride, rect, 11, 38, 10, 2, CrimsonBright);
        FillRect(pixels, stride, rect, 12, 36, 2, 2, CrimsonDark);
        FillRect(pixels, stride, rect, 18, 36, 2, 2, CrimsonDark);
        SetPixel(pixels, stride, rect, 15, 35, Moonlight);
        SetPixel(pixels, stride, rect, 16, 37, GothicPalette.BloodGlow);

        FillRect(pixels, stride, rect, 12, 22, 8, 5, OutlineColor);
        FillRect(pixels, stride, rect, 14, 18, 4, 5, OutlineColor);
        FillRect(pixels, stride, rect, 15, 18, 2, 4, CrimsonBright);
        FillRect(pixels, stride, rect, 4, 41, 24, 2, CrimsonDark);
        FillRect(pixels, stride, rect, 6, 42, 20, 1, CrimsonBright);
        SetPixel(pixels, stride, rect, 10, 42, Moonlight);
    }

    private static void RenderWoodenCrate(Color[] pixels, int stride, Rectangle rect)
    {
        FillRect(pixels, stride, rect, 4, 4, 24, 24, OutlineColor);
        FillRect(pixels, stride, rect, 6, 6, 20, 20, WoodMid);
        FillRect(pixels, stride, rect, 7, 7, 18, 18, WoodDark);
        FillRect(pixels, stride, rect, 6, 6, 20, 2, WoodLight);
        FillRect(pixels, stride, rect, 6, 7, 2, 18, WoodLight);

        // Iron bands and rivets.
        FillRect(pixels, stride, rect, 6, 12, 20, 2, SlateMid);
        FillRect(pixels, stride, rect, 6, 20, 20, 2, SlateMid);
        FillRect(pixels, stride, rect, 6, 12, 20, 1, SlateLight);
        FillRect(pixels, stride, rect, 6, 20, 20, 1, SlateLight);
        SetPixel(pixels, stride, rect, 9, 12, Moonlight);
        SetPixel(pixels, stride, rect, 22, 13, ShadowColor);
        SetPixel(pixels, stride, rect, 9, 21, Moonlight);
        SetPixel(pixels, stride, rect, 22, 21, ShadowColor);

        DrawLine(pixels, stride, rect, 8, 8, 22, 22, WoodMid);
        DrawLine(pixels, stride, rect, 22, 8, 8, 22, WoodDark);
        FillRect(pixels, stride, rect, 14, 14, 4, 4, Gold);
        FillRect(pixels, stride, rect, 15, 15, 2, 2, GothicPalette.EmberCore);
        SetPixel(pixels, stride, rect, 9, 9, Moonlight);
    }

    private static void ExtrudeEdges(Color[] pixels, int stride, Rectangle rect, int border)
    {
        for (var y = -border; y < rect.Height + border; y++)
        {
            var sourceY = Math.Clamp(y, 0, rect.Height - 1);
            for (var x = -border; x < rect.Width + border; x++)
            {
                var sourceX = Math.Clamp(x, 0, rect.Width - 1);
                pixels[(rect.Y + y) * stride + rect.X + x] =
                    pixels[(rect.Y + sourceY) * stride + rect.X + sourceX];
            }
        }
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
