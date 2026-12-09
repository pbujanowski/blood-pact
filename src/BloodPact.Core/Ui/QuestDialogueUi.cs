using System.Numerics;
using Arch.Core;
using BloodPact.Core.Ui.Components;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ui;

public static class QuestDialogueUiBuilder
{
    private static readonly UiColor PanelBg = new(18, 14, 24, 236);
    private static readonly UiColor PanelBorder = new(112, 88, 118);
    private static readonly UiColor Text = new(235, 228, 232);
    private static readonly UiColor Muted = new(180, 166, 176);
    private static readonly UiColor Accent = new(220, 170, 120);

    public static QuestLogUi CreateQuestLog(UiWorld uiWorld)
    {
        ArgumentNullException.ThrowIfNull(uiWorld);
        var world = uiWorld.Entities;
        var root = world.Create(
            new UiTransformComponent { Anchor = UiAnchor.TopLeft, Offset = new Vector2(16f, 70f), Size = new Vector2(560f, 250f), ZOrder = 90, IsVisible = false },
            new UiPanelComponent { BackgroundColor = PanelBg, BorderColor = PanelBorder, BorderThickness = 2f },
            new UiScreenTagComponent { Screen = UiScreen.QuestLog, IsRoot = true });

        CreateText(world, UiScreen.QuestLog, "QUESTS", new Vector2(30f, 84f), new Vector2(240f, 24f), 91, Accent, 2f);
        var line1 = CreateText(world, UiScreen.QuestLog, "- none", new Vector2(30f, 120f), new Vector2(520f, 44f), 91, Text, 2f);
        var line2 = CreateText(world, UiScreen.QuestLog, "", new Vector2(30f, 168f), new Vector2(520f, 44f), 91, Text, 2f);
        var line3 = CreateText(world, UiScreen.QuestLog, "", new Vector2(30f, 216f), new Vector2(520f, 44f), 91, Muted, 2f);
        var hint = CreateText(world, UiScreen.QuestLog, "L: CLOSE", new Vector2(30f, 286f), new Vector2(200f, 20f), 91, Muted, 2f);
        return new QuestLogUi(root, line1, line2, line3, hint);
    }

    public static DialogueUi CreateDialogue(UiWorld uiWorld)
    {
        ArgumentNullException.ThrowIfNull(uiWorld);
        var world = uiWorld.Entities;

        // Panel: BottomCenter. y = H - sizeY + offsetY = H - 200 + (-30) = H - 230 (top), bottom = H - 30.
        var root = world.Create(
            new UiTransformComponent { Anchor = UiAnchor.BottomCenter, Offset = new Vector2(0f, -30f), Size = new Vector2(940f, 200f), ZOrder = 120, IsVisible = false },
            new UiPanelComponent { BackgroundColor = PanelBg, BorderColor = PanelBorder, BorderThickness = 2f },
            new UiScreenTagComponent { Screen = UiScreen.Dialogue, IsRoot = true });

        // Speaker: top = panelTop + 14 = H-216. y = H - sizeY + offsetY => H-24+offsetY = H-216 => offsetY = -192.
        var speakerText = CreateAnchoredText(world, UiScreen.Dialogue, "NPC", UiAnchor.BottomCenter, new Vector2(0f, -192f), new Vector2(880f, 24f), 121, Accent, 2f);
        // Line: top = panelTop + 44 = H-186. y = H-96+offsetY = H-186 => offsetY = -90.
        var lineText = CreateAnchoredText(world, UiScreen.Dialogue, "", UiAnchor.BottomCenter, new Vector2(0f, -90f), new Vector2(880f, 96f), 121, Text, 2f);
        // Hint: top = panelTop + 166 = H-64. y = H-18+offsetY = H-64 => offsetY = -46.
        var hintText = CreateAnchoredText(world, UiScreen.Dialogue, "E/ENTER/A: CONTINUE   ESC/B: CLOSE", UiAnchor.BottomCenter, new Vector2(0f, -46f), new Vector2(880f, 18f), 121, Muted, 2f);

        return new DialogueUi(root, speakerText, lineText, hintText);
    }

    private static Entity CreateText(ArchWorld world, UiScreen screen, string text, Vector2 offset, Vector2 size, int z, UiColor color, float scale)
    {
        return world.Create(
            new UiTransformComponent { Anchor = UiAnchor.TopLeft, Offset = offset, Size = size, ZOrder = z, IsVisible = false },
            new UiTextComponent { Text = text, Color = color, Scale = scale, CenterHorizontally = false, CenterVertically = false },
            new UiScreenTagComponent { Screen = screen, IsRoot = false });
    }

    private static Entity CreateAnchoredText(ArchWorld world, UiScreen screen, string text, UiAnchor anchor, Vector2 offset, Vector2 size, int z, UiColor color, float scale)
    {
        return world.Create(
            new UiTransformComponent { Anchor = anchor, Offset = offset, Size = size, ZOrder = z, IsVisible = false },
            new UiTextComponent { Text = text, Color = color, Scale = scale, CenterHorizontally = false, CenterVertically = false },
            new UiScreenTagComponent { Screen = screen, IsRoot = false });
    }
}

public readonly record struct QuestLogUi(Entity Root, Entity Line1, Entity Line2, Entity Line3, Entity Hint);
public readonly record struct DialogueUi(Entity Root, Entity Speaker, Entity Line, Entity Hint);
