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
            new UiTransformComponent { Anchor = UiAnchor.TopLeft, Offset = new Vector2(16f, 70f), Size = new Vector2(360f, 170f), ZOrder = 90, IsVisible = false },
            new UiPanelComponent { BackgroundColor = PanelBg, BorderColor = PanelBorder, BorderThickness = 2f },
            new UiScreenTagComponent { Screen = UiScreen.QuestLog, IsRoot = true });

        CreateText(world, UiScreen.QuestLog, "QUESTS", new Vector2(28f, 80f), new Vector2(200f, 18f), 91, Accent, 1.5f);
        var line1 = CreateText(world, UiScreen.QuestLog, "- none", new Vector2(28f, 108f), new Vector2(330f, 16f), 91, Text, 1f);
        var line2 = CreateText(world, UiScreen.QuestLog, "", new Vector2(28f, 128f), new Vector2(330f, 16f), 91, Text, 1f);
        var line3 = CreateText(world, UiScreen.QuestLog, "", new Vector2(28f, 148f), new Vector2(330f, 16f), 91, Muted, 1f);
        var hint = CreateText(world, UiScreen.QuestLog, "L CLOSE", new Vector2(28f, 214f), new Vector2(200f, 14f), 91, Muted, 1f);
        return new QuestLogUi(root, line1, line2, line3, hint);
    }

    public static DialogueUi CreateDialogue(UiWorld uiWorld)
    {
        ArgumentNullException.ThrowIfNull(uiWorld);
        var world = uiWorld.Entities;
        var root = world.Create(
            new UiTransformComponent { Anchor = UiAnchor.BottomCenter, Offset = new Vector2(0f, -90f), Size = new Vector2(720f, 120f), ZOrder = 120, IsVisible = false },
            new UiPanelComponent { BackgroundColor = PanelBg, BorderColor = PanelBorder, BorderThickness = 2f },
            new UiScreenTagComponent { Screen = UiScreen.Dialogue, IsRoot = true });

        var speaker = CreateText(world, UiScreen.Dialogue, "NPC", new Vector2(0f, 0f), new Vector2(680f, 18f), 121, Accent, 1.5f);
        // We'll position text via anchor offsets by using BottomCenter anchor entities.
        // Easier: create with BottomCenter anchor.
        // Recreate properly below.
        world.Destroy(root);
        world.Destroy(speaker);

        root = world.Create(
            new UiTransformComponent { Anchor = UiAnchor.BottomCenter, Offset = new Vector2(0f, -90f), Size = new Vector2(720f, 120f), ZOrder = 120, IsVisible = false },
            new UiPanelComponent { BackgroundColor = PanelBg, BorderColor = PanelBorder, BorderThickness = 2f },
            new UiScreenTagComponent { Screen = UiScreen.Dialogue, IsRoot = true });
        var speakerText = CreateAnchoredText(world, UiScreen.Dialogue, "NPC", UiAnchor.BottomCenter, new Vector2(-320f, -182f), new Vector2(640f, 18f), 121, Accent, 1.5f, false);
        var lineText = CreateAnchoredText(world, UiScreen.Dialogue, "", UiAnchor.BottomCenter, new Vector2(-320f, -154f), new Vector2(640f, 40f), 121, Text, 1.2f, false);
        var hintText = CreateAnchoredText(world, UiScreen.Dialogue, "E/ENTER/A: CONTINUE   ESC/B: CLOSE", UiAnchor.BottomCenter, new Vector2(-320f, -108f), new Vector2(640f, 14f), 121, Muted, 1f, false);
        return new DialogueUi(root, speakerText, lineText, hintText);
    }

    private static Entity CreateText(ArchWorld world, UiScreen screen, string text, Vector2 offset, Vector2 size, int z, UiColor color, float scale)
    {
        return world.Create(
            new UiTransformComponent { Anchor = UiAnchor.TopLeft, Offset = offset, Size = size, ZOrder = z, IsVisible = false },
            new UiTextComponent { Text = text, Color = color, Scale = scale, CenterHorizontally = false, CenterVertically = false },
            new UiScreenTagComponent { Screen = screen, IsRoot = false });
    }

    private static Entity CreateAnchoredText(ArchWorld world, UiScreen screen, string text, UiAnchor anchor, Vector2 offset, Vector2 size, int z, UiColor color, float scale, bool center)
    {
        return world.Create(
            new UiTransformComponent { Anchor = anchor, Offset = offset, Size = size, ZOrder = z, IsVisible = false },
            new UiTextComponent { Text = text, Color = color, Scale = scale, CenterHorizontally = center, CenterVertically = false },
            new UiScreenTagComponent { Screen = screen, IsRoot = false });
    }
}

public readonly record struct QuestLogUi(Entity Root, Entity Line1, Entity Line2, Entity Line3, Entity Hint);
public readonly record struct DialogueUi(Entity Root, Entity Speaker, Entity Line, Entity Hint);
