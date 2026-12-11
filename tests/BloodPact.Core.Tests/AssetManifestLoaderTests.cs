using BloodPact.Core.Content;

namespace BloodPact.Core.Tests;

public sealed class AssetManifestLoaderTests
{
    private const string ValidManifest = """
{
"Tiles": { "tile_cobblestone": { "frameWidth": 32, "frameHeight": 32 } },
"Props": { "prop_gravestone": { "frameWidth": 32, "frameHeight": 48 } },
"Enemies": { "enemy_feral_ghoul": { "frameWidth": 32, "frameHeight": 40, "directionCount": 8, "framesPerDirection": 4 } },
"Pickups": { "item_blood_vial": { "frameWidth": 32, "frameHeight": 32 } },
"Sfx": { "sfx_melee_slash": { "loop": false } },
"Music": { "bgm_vesper_night": { "loop": true } }
}
""";

    [Fact]
    public void Deserialize_WhenManifestIsValid_ReturnsPopulatedSections()
    {
        var manifest = AssetManifestLoader.Deserialize(ValidManifest);

        var tile = Assert.Single(manifest.Tiles).Value;
        Assert.Equal("tile_cobblestone", tile.Key);
        Assert.Equal(32, tile.FrameWidth);
        Assert.Equal(32, tile.FrameHeight);

        var enemy = Assert.Single(manifest.Enemies).Value;
        Assert.Equal(8, enemy.DirectionCount);
        Assert.Equal(4, enemy.FramesPerDirection);
        Assert.Equal(40, enemy.FrameHeight);

        Assert.False(Assert.Single(manifest.Sfx).Value.Loop);
        Assert.True(Assert.Single(manifest.Music).Value.Loop);
    }

    [Fact]
    public void Deserialize_WhenSectionContainsDuplicateKey_ThrowsInvalidDataException()
    {
        var json = ValidManifest.Replace(
            "\"Tiles\": { \"tile_cobblestone\": { \"frameWidth\": 32, \"frameHeight\": 32 } }",
            "\"Tiles\": {" +
            " \"tile_cobblestone\": { \"frameWidth\": 32, \"frameHeight\": 32 }," +
            " \"tile_cobblestone\": { \"frameWidth\": 32, \"frameHeight\": 32 } }");

        Assert.Throws<InvalidDataException>(() => AssetManifestLoader.Deserialize(json));
    }

    [Fact]
    public void Deserialize_WhenFrameWidthIsNotPositive_ThrowsInvalidDataException()
    {
        var json = ValidManifest.Replace(
            "\"item_blood_vial\": { \"frameWidth\": 32, \"frameHeight\": 32 }",
            "\"item_blood_vial\": { \"frameWidth\": 0, \"frameHeight\": 32 }");

        Assert.Throws<InvalidDataException>(() => AssetManifestLoader.Deserialize(json));
    }

    [Fact]
    public void Deserialize_WhenFrameSizeIsUnsupported_ThrowsInvalidDataException()
    {
        var json = ValidManifest.Replace(
            "\"tile_cobblestone\": { \"frameWidth\": 32, \"frameHeight\": 32 }",
            "\"tile_cobblestone\": { \"frameWidth\": 48, \"frameHeight\": 48 }");

        Assert.Throws<InvalidDataException>(() => AssetManifestLoader.Deserialize(json));
    }

    [Fact]
    public void Deserialize_WhenRequiredSectionIsMissing_ThrowsInvalidDataException()
    {
        var json = ValidManifest.Replace(",\n\"Music\": { \"bgm_vesper_night\": { \"loop\": true } }", string.Empty);

        Assert.Throws<InvalidDataException>(() => AssetManifestLoader.Deserialize(json));
    }

    [Fact]
    public void Load_WhenShippedManifestIsLoaded_ContainsExpectedAssetCounts()
    {
        var manifest = AssetManifestLoader.Load(LocateShippedManifest());

        Assert.Equal(13, manifest.Tiles.Count);
        Assert.Equal(8, manifest.Props.Count);
        Assert.Equal(4, manifest.Enemies.Count);
        Assert.Equal(3, manifest.Pickups.Count);
        Assert.Equal(12, manifest.Sfx.Count);
        Assert.Equal(3, manifest.Music.Count);
    }

    private static string LocateShippedManifest()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(
                directory.FullName,
                "src",
                "BloodPact.Data",
                "Content",
                "assets_manifest.json");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate assets_manifest.json.");
    }
}
