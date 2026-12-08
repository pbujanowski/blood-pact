using System.Numerics;
using Arch.Core;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;
using BloodPact.Core.Ui.Components;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ui;

public static class ProgressionMenuBuilder
{
    public const string ActionAllocateStrength = "alloc.str";
    public const string ActionAllocateDexterity = "alloc.dex";
    public const string ActionAllocateVitality = "alloc.vit";
    public const string ActionAllocateBloodPotency = "alloc.bld";
    public const string ActionAllocateOccultism = "alloc.occ";

    private static readonly UiColor PanelBg = new(18, 14, 24, 236);
    private static readonly UiColor PanelBorder = new(112, 88, 118);
    private static readonly UiColor Text = new(235, 228, 232);
    private static readonly UiColor Muted = new(180, 166, 176);
    private static readonly UiColor Accent = new(220, 170, 120);

    public static CharacterSheetUi CreateCharacterSheet(UiWorld uiWorld)
    {
        ArgumentNullException.ThrowIfNull(uiWorld);
        var world = uiWorld.Entities;
        var root = CreatePanel(world, UiScreen.CharacterSheet, isRoot: true,
            new UiTransformComponent
            {
                Anchor = UiAnchor.Center,
                Offset = new Vector2(0f, 0f),
                Size = new Vector2(520f, 360f),
                ZOrder = 100,
                IsVisible = false
            });

        CreateText(world, UiScreen.CharacterSheet, "CHARACTER SHEET", UiAnchor.Center, new Vector2(0f, -150f), new Vector2(420f, 24f), 102, Accent, 2f, true);
        var level = CreateText(world, UiScreen.CharacterSheet, "LEVEL 1", UiAnchor.Center, new Vector2(-150f, -118f), new Vector2(180f, 16f), 102, Text, 1.5f, false);
        var xp = CreateText(world, UiScreen.CharacterSheet, "XP 0/100", UiAnchor.Center, new Vector2(60f, -118f), new Vector2(180f, 16f), 102, Text, 1.5f, false);
        var points = CreateText(world, UiScreen.CharacterSheet, "POINTS 0", UiAnchor.Center, new Vector2(-150f, -96f), new Vector2(180f, 16f), 102, Muted, 1.5f, false);
        var hint = CreateText(world, UiScreen.CharacterSheet, "C CLOSE  ENTER ALLOCATE", UiAnchor.Center, new Vector2(0f, 154f), new Vector2(420f, 16f), 102, Muted, 1f, true);

        var strRow = CreateAttributeRow(world, UiScreen.CharacterSheet, "STR",  -40f, ActionAllocateStrength);
        var dexRow = CreateAttributeRow(world, UiScreen.CharacterSheet, "DEX",   0f, ActionAllocateDexterity);
        var vitRow = CreateAttributeRow(world, UiScreen.CharacterSheet, "VIT",  40f, ActionAllocateVitality);
        var bldRow = CreateAttributeRow(world, UiScreen.CharacterSheet, "BLD",  80f, ActionAllocateBloodPotency);
        var occRow = CreateAttributeRow(world, UiScreen.CharacterSheet, "OCC", 120f, ActionAllocateOccultism);

        // Vertical navigation.
        LinkVertical(world, strRow.Button, dexRow.Button);
        LinkVertical(world, dexRow.Button, vitRow.Button);
        LinkVertical(world, vitRow.Button, bldRow.Button);
        LinkVertical(world, bldRow.Button, occRow.Button);

        return new CharacterSheetUi(root, level, xp, points, hint,
            [strRow, dexRow, vitRow, bldRow, occRow]);
    }

    public static PowerTreeUi CreatePowerTree(UiWorld uiWorld)
    {
        ArgumentNullException.ThrowIfNull(uiWorld);
        var world = uiWorld.Entities;
        var root = CreatePanel(world, UiScreen.PowerTree, isRoot: true,
            new UiTransformComponent
            {
                Anchor = UiAnchor.Center,
                Offset = new Vector2(0f, 0f),
                Size = new Vector2(620f, 400f),
                ZOrder = 100,
                IsVisible = false
            });

        CreateText(world, UiScreen.PowerTree, "VAMPIRIC POWER TREE", UiAnchor.Center, new Vector2(0f, -170f), new Vector2(520f, 24f), 102, Accent, 2f, true);
        var points = CreateText(world, UiScreen.PowerTree, "SKILL POINTS 0", UiAnchor.Center, new Vector2(0f, -140f), new Vector2(240f, 16f), 102, Muted, 1.5f, true);
        var hint = CreateText(world, UiScreen.PowerTree, "K CLOSE  ENTER UNLOCK", UiAnchor.Center, new Vector2(0f, 174f), new Vector2(420f, 16f), 102, Muted, 1f, true);

        // Column headers.
        CreateText(world, UiScreen.PowerTree, "CRIMSON", UiAnchor.Center, new Vector2(-190f, -110f), new Vector2(140f, 16f), 102, new UiColor(200, 90, 100), 1.5f, true);
        CreateText(world, UiScreen.PowerTree, "SHADOW",  UiAnchor.Center, new Vector2(0f, -110f),    new Vector2(140f, 16f), 102, new UiColor(120, 140, 210), 1.5f, true);
        CreateText(world, UiScreen.PowerTree, "BEAST",   UiAnchor.Center, new Vector2(190f, -110f),  new Vector2(140f, 16f), 102, new UiColor(180, 150, 90), 1.5f, true);

        var entries = new List<PowerNodeUi>();
        var byBranch = new Dictionary<VampiricBranch, List<Entity>>
        {
            [VampiricBranch.Crimson] = new(),
            [VampiricBranch.Shadow] = new(),
            [VampiricBranch.Beast] = new()
        };

        var definitions = ProgressionSystem.GetPowerDefinitions();
        var branchIndex = new Dictionary<VampiricBranch, int>
        {
            [VampiricBranch.Crimson] = 0,
            [VampiricBranch.Shadow] = 0,
            [VampiricBranch.Beast] = 0
        };

        foreach (var definition in definitions)
        {
            var column = definition.Branch switch
            {
                VampiricBranch.Crimson => -190f,
                VampiricBranch.Shadow => 0f,
                VampiricBranch.Beast => 190f,
                _ => 0f
            };
            var row = -70f + branchIndex[definition.Branch] * 72f;
            branchIndex[definition.Branch]++;

            var button = CreateButton(world, UiScreen.PowerTree, GetPowerActionId(definition.Flag),
                UiAnchor.Center, new Vector2(column, row), new Vector2(170f, 54f), 101);
            var label = CreateText(world, UiScreen.PowerTree, definition.Name, UiAnchor.Center,
                new Vector2(column, row - 10f), new Vector2(160f, 16f), 102, Text, 1.2f, true);
            var status = CreateText(world, UiScreen.PowerTree, "LOCKED", UiAnchor.Center,
                new Vector2(column, row + 10f), new Vector2(160f, 14f), 102, Muted, 1f, true);
            entries.Add(new PowerNodeUi(definition.Flag, button, label, status));
            byBranch[definition.Branch].Add(button);
        }

        // Vertical links within branch; horizontal links across same row index.
        LinkColumn(world, byBranch[VampiricBranch.Crimson]);
        LinkColumn(world, byBranch[VampiricBranch.Shadow]);
        LinkColumn(world, byBranch[VampiricBranch.Beast]);
        LinkRowsAcross(world, byBranch);

        return new PowerTreeUi(root, points, hint, entries.ToArray());
    }

    public static string GetPowerActionId(VampiricPowerFlags power) => $"power.{(int)power}";

    public static bool TryParsePowerAction(string? actionId, out VampiricPowerFlags power)
    {
        power = VampiricPowerFlags.None;
        const string prefix = "power.";
        if (string.IsNullOrWhiteSpace(actionId) || !actionId.StartsWith(prefix, StringComparison.Ordinal))
        {
            return false;
        }

        if (!int.TryParse(actionId[prefix.Length..], out var value))
        {
            return false;
        }

        var candidate = (VampiricPowerFlags)value;
        if (!ProgressionSystem.TryGetPowerDefinition(candidate, out _))
        {
            return false;
        }

        power = candidate;
        return true;
    }

    private static void LinkColumn(ArchWorld world, List<Entity> buttons)
    {
        for (var i = 0; i < buttons.Count - 1; i++)
        {
            LinkVertical(world, buttons[i], buttons[i + 1]);
        }
    }

    private static void LinkRowsAcross(ArchWorld world, Dictionary<VampiricBranch, List<Entity>> byBranch)
    {
        var crimson = byBranch[VampiricBranch.Crimson];
        var shadow = byBranch[VampiricBranch.Shadow];
        var beast = byBranch[VampiricBranch.Beast];
        var rows = Math.Max(crimson.Count, Math.Max(shadow.Count, beast.Count));
        for (var i = 0; i < rows; i++)
        {
            var c = i < crimson.Count ? crimson[i] : Entity.Null;
            var s = i < shadow.Count ? shadow[i] : Entity.Null;
            var b = i < beast.Count ? beast[i] : Entity.Null;
            LinkHorizontal(world, c, s);
            LinkHorizontal(world, s, b);
        }
    }

    private static void LinkVertical(ArchWorld world, Entity upper, Entity lower)
    {
        if (upper == Entity.Null || lower == Entity.Null) return;
        world.Get<UiFocusableComponent>(upper).Down = lower;
        world.Get<UiFocusableComponent>(lower).Up = upper;
    }

    private static void LinkHorizontal(ArchWorld world, Entity left, Entity right)
    {
        if (left == Entity.Null || right == Entity.Null) return;
        world.Get<UiFocusableComponent>(left).Right = right;
        world.Get<UiFocusableComponent>(right).Left = left;
    }

    private static AttributeRowUi CreateAttributeRow(
        ArchWorld world,
        UiScreen screen,
        string label,
        float yOffset,
        string actionId)
    {
        var name = CreateText(world, screen, label, UiAnchor.Center, new Vector2(-180f, yOffset), new Vector2(60f, 20f), 102, Text, 1.5f, false);
        var value = CreateText(world, screen, "0", UiAnchor.Center, new Vector2(-110f, yOffset), new Vector2(60f, 20f), 102, Accent, 1.5f, false);
        var button = CreateButton(world, screen, actionId, UiAnchor.Center, new Vector2(120f, yOffset - 2f), new Vector2(120f, 28f), 101);
        var buttonLabel = CreateText(world, screen, "+ ALLOCATE", UiAnchor.Center, new Vector2(120f, yOffset - 2f), new Vector2(120f, 28f), 102, Text, 1f, true);
        return new AttributeRowUi(actionId, name, value, button, buttonLabel);
    }

    private static Entity CreatePanel(ArchWorld world, UiScreen screen, bool isRoot, UiTransformComponent transform)
    {
        return world.Create(
            transform,
            new UiPanelComponent
            {
                BackgroundColor = PanelBg,
                BorderColor = PanelBorder,
                BorderThickness = 2f
            },
            new UiScreenTagComponent { Screen = screen, IsRoot = isRoot });
    }

    private static Entity CreateText(
        ArchWorld world,
        UiScreen screen,
        string text,
        UiAnchor anchor,
        Vector2 offset,
        Vector2 size,
        int zOrder,
        UiColor color,
        float scale,
        bool centered)
    {
        return world.Create(
            new UiTransformComponent
            {
                Anchor = anchor,
                Offset = offset,
                Size = size,
                ZOrder = zOrder,
                IsVisible = false
            },
            new UiTextComponent
            {
                Text = text,
                Color = color,
                Scale = scale,
                CenterHorizontally = centered,
                CenterVertically = true
            },
            new UiScreenTagComponent { Screen = screen, IsRoot = false });
    }

    private static Entity CreateButton(
        ArchWorld world,
        UiScreen screen,
        string actionId,
        UiAnchor anchor,
        Vector2 offset,
        Vector2 size,
        int zOrder)
    {
        return world.Create(
            new UiTransformComponent
            {
                Anchor = anchor,
                Offset = offset,
                Size = size,
                ZOrder = zOrder,
                IsVisible = false
            },
            new UiButtonComponent
            {
                ActionId = actionId,
                NormalColor = new UiColor(52, 36, 50),
                FocusedColor = new UiColor(92, 54, 72),
                PressedColor = new UiColor(130, 70, 84),
                DisabledColor = new UiColor(34, 30, 38),
                IsEnabled = true
            },
            new UiFocusableComponent
            {
                Up = Entity.Null,
                Down = Entity.Null,
                Left = Entity.Null,
                Right = Entity.Null,
                IsFocused = false
            },
            new UiScreenTagComponent { Screen = screen, IsRoot = false });
    }
}

public readonly record struct CharacterSheetUi(
    Entity Root,
    Entity LevelText,
    Entity XpText,
    Entity PointsText,
    Entity HintText,
    AttributeRowUi[] Rows);

public readonly record struct AttributeRowUi(
    string ActionId,
    Entity Label,
    Entity Value,
    Entity Button,
    Entity ButtonLabel);

public readonly record struct PowerTreeUi(
    Entity Root,
    Entity PointsText,
    Entity HintText,
    PowerNodeUi[] Nodes);

public readonly record struct PowerNodeUi(
    VampiricPowerFlags Power,
    Entity Button,
    Entity Label,
    Entity Status);
