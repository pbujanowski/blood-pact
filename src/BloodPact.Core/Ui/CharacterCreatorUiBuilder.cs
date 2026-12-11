using System.Numerics;
using Arch.Core;
using BloodPact.Core.CharacterCreation;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;
using BloodPact.Core.Ui.Components;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ui;

/// <summary>
/// Builds the ECS-backed character creator screen (tabs, dynamic rows, preview and action buttons).
/// Labels and enable states are synced at runtime by <see cref="Systems.CharacterCreatorUiSystem"/>.
/// </summary>
public static class CharacterCreatorUiBuilder
{
    public const string ActionTabPrefix = "cc.tab.";
    public const string ActionAttributeDecreasePrefix = "cc.attr.down.";
    public const string ActionAttributeIncreasePrefix = "cc.attr.up.";
    public const string ActionAppearancePreviousPrefix = "cc.app.prev.";
    public const string ActionAppearanceNextPrefix = "cc.app.next.";
    public const string ActionBloodlinePrevious = "cc.bloodline.prev";
    public const string ActionBloodlineNext = "cc.bloodline.next";
    public const string ActionFlawPrevious = "cc.flaw.prev";
    public const string ActionFlawNext = "cc.flaw.next";
    public const string ActionRandomizeAppearance = "cc.random.appearance";
    public const string ActionRandomName = "cc.random.name";
    public const string ActionGenderPrevious = "cc.gender.prev";
    public const string ActionGenderNext = "cc.gender.next";
    public const string ActionConfirmPact = "cc.confirm";
    public const string ActionBack = "cc.back";
    public const string ActionNameField = "cc.namefield";
    public const string ActionPreviewDirectionPrevious = "cc.preview.prev";
    public const string ActionPreviewDirectionNext = "cc.preview.next";

    private static readonly string[] TabTitles =
    [
        "1. BLOODLINE & PACT",
        "2. ATTRIBUTES",
        "3. APPEARANCE",
        "4. IDENTITY"
    ];

    private static readonly CharacterAttributeSlot[] AttributeSlots =
    [
        CharacterAttributeSlot.Strength,
        CharacterAttributeSlot.Dexterity,
        CharacterAttributeSlot.Vitality,
        CharacterAttributeSlot.BloodPotency,
        CharacterAttributeSlot.Occultism
    ];

    private static readonly string[] AttributeLabels = ["STR", "DEX", "VIT", "BLD", "OCC"];

    private static readonly CharacterAppearanceSlot[] AppearanceSlots =
    [
        CharacterAppearanceSlot.SkinColor,
        CharacterAppearanceSlot.HairStyle,
        CharacterAppearanceSlot.HairColor,
        CharacterAppearanceSlot.EyeColor,
        CharacterAppearanceSlot.CloakStyle,
        CharacterAppearanceSlot.CloakColor,
        CharacterAppearanceSlot.Outfit,
        CharacterAppearanceSlot.FacialDetail,
        CharacterAppearanceSlot.Accessory
    ];

    private static readonly string[] AppearanceLabels =
    [
        "SKIN TONE",
        "HAIR STYLE",
        "HAIR COLOR",
        "EYE COLOR",
        "CLOAK STYLE",
        "CLOAK COLOR",
        "OUTFIT",
        "FACIAL DETAIL",
        "ACCESSORY"
    ];

    private const int TabContentWidth = 560;
    private const float RowLabelX = -460f;
    private const float RowPreviousX = -330f;
    private const float RowValueX = -176f;
    private const float RowNextX = -22f;

    private static readonly UiColor PanelBg = new(16, 12, 22, 248);
    private static readonly UiColor PreviewBg = new(26, 20, 32, 255);
    private static readonly UiColor PanelBorder = new(112, 88, 118);
    private static readonly UiColor Text = new(235, 228, 232);
    private static readonly UiColor Muted = new(180, 166, 176);
    private static readonly UiColor Accent = new(220, 170, 120);
    private static readonly UiColor Invalid = new(220, 110, 110);

    public static CharacterCreatorUi Create(UiWorld uiWorld, CharacterCreatorConfig config)
    {
        ArgumentNullException.ThrowIfNull(uiWorld);
        ArgumentNullException.ThrowIfNull(config);

        var world = uiWorld.Entities;
        var root = CreatePanel(world, isRoot: true, new UiTransformComponent
        {
            Anchor = UiAnchor.Center,
            Offset = Vector2.Zero,
            Size = new Vector2(1120f, 680f),
            ZOrder = 300,
            IsVisible = false
        });

        CreateText(world, "VAMPIRIC PACT", UiAnchor.Center, new Vector2(0f, -300f),
            new Vector2(620f, 32f), 306, Accent, 2.5f, true);

        // --- Top tabs -------------------------------------------------------------
        var tabButtons = new Entity[CharacterCreationSystem.TabCount];
        var tabLabels = new Entity[CharacterCreationSystem.TabCount];
        var tabContents = new List<Entity>[CharacterCreationSystem.TabCount];
        for (var i = 0; i < CharacterCreationSystem.TabCount; i++)
        {
            tabContents[i] = new List<Entity>(48);
            var x = -390f + i * 260f;
            tabButtons[i] = CreateButton(world, GetTabActionId(i), UiAnchor.Center,
                new Vector2(x, -258f), new Vector2(240f, 34f), 305);
            tabLabels[i] = CreateText(world, TabTitles[i], UiAnchor.Center,
                new Vector2(x, -258f), new Vector2(236f, 20f), 306, Text, 1.15f, true);
        }

        // --- Tab 1: Bloodline & pact ---------------------------------------------
        var bloodlineValue = CreateText(world, "BLOODLINE", UiAnchor.Center,
            new Vector2(-176f, -170f), new Vector2(240f, 22f), 306, Accent, 1.4f, true);
        tabContents[0].Add(bloodlineValue);

        var bloodlineDecrease = CreateButton(world, ActionBloodlinePrevious, UiAnchor.Center,
            new Vector2(-330f, -170f), new Vector2(44f, 28f), 305);
        var bloodlineIncrease = CreateButton(world, ActionBloodlineNext, UiAnchor.Center,
            new Vector2(-22f, -170f), new Vector2(44f, 28f), 305);
        AddRowLabel(world, tabContents[0], "BLOODLINE", -170f);
        tabContents[0].Add(bloodlineDecrease);
        tabContents[0].Add(bloodlineIncrease);
        tabContents[0].Add(CreateText(world, "<", UiAnchor.Center,
            new Vector2(-330f, -170f), new Vector2(44f, 20f), 306, Text, 1.2f, true));
        tabContents[0].Add(CreateText(world, ">", UiAnchor.Center,
            new Vector2(-22f, -170f), new Vector2(44f, 20f), 306, Text, 1.2f, true));

        var flawValue = CreateText(world, "NONE", UiAnchor.Center,
            new Vector2(-176f, -110f), new Vector2(240f, 22f), 306, Accent, 1.4f, true);
        tabContents[0].Add(flawValue);

        var flawDecrease = CreateButton(world, ActionFlawPrevious, UiAnchor.Center,
            new Vector2(-330f, -110f), new Vector2(44f, 28f), 305);
        var flawIncrease = CreateButton(world, ActionFlawNext, UiAnchor.Center,
            new Vector2(-22f, -110f), new Vector2(44f, 28f), 305);
        AddRowLabel(world, tabContents[0], "DARK FLAW", -110f);
        tabContents[0].Add(flawDecrease);
        tabContents[0].Add(flawIncrease);
        tabContents[0].Add(CreateText(world, "<", UiAnchor.Center,
            new Vector2(-330f, -110f), new Vector2(44f, 20f), 306, Text, 1.2f, true));
        tabContents[0].Add(CreateText(world, ">", UiAnchor.Center,
            new Vector2(-22f, -110f), new Vector2(44f, 20f), 306, Text, 1.2f, true));

        var bloodlineDetail = CreateText(world, string.Empty, UiAnchor.Center,
            new Vector2(-240f, -30f), new Vector2(TabContentWidth, 100f), 306, Muted, 1.1f, true);
        tabContents[0].Add(bloodlineDetail);

        var flawDetail = CreateText(world, string.Empty, UiAnchor.Center,
            new Vector2(-240f, 50f), new Vector2(TabContentWidth, 60f), 306, Muted, 1f, true);
        tabContents[0].Add(flawDetail);

        LinkHorizontal(world, bloodlineDecrease, bloodlineIncrease);
        LinkHorizontal(world, flawDecrease, flawIncrease);
        LinkVertical(world, bloodlineDecrease, flawDecrease);
        LinkVertical(world, bloodlineIncrease, flawIncrease);

        // --- Tab 2: Attributes ----------------------------------------------------
        var pointsText = CreateText(world, "POINTS: 0", UiAnchor.Center,
            new Vector2(-240f, -200f), new Vector2(360f, 22f), 306, Accent, 1.4f, true);
        tabContents[1].Add(pointsText);

        var attributeRows = new CharacterCreatorAttributeRowUi[AttributeSlots.Length];
        for (var i = 0; i < AttributeSlots.Length; i++)
        {
            var slot = AttributeSlots[i];
            var y = -150f + i * 55f;
            AddRowLabel(world, tabContents[1], AttributeLabels[i], y);

            var decrease = CreateButton(world, GetAttributeActionId(slot, increase: false),
                UiAnchor.Center, new Vector2(RowPreviousX, y), new Vector2(44f, 28f), 305);
            var value = CreateText(world, "0", UiAnchor.Center,
                new Vector2(RowValueX, y), new Vector2(200f, 22f), 306, Text, 1.4f, true);
            var increase = CreateButton(world, GetAttributeActionId(slot, increase: true),
                UiAnchor.Center, new Vector2(RowNextX, y), new Vector2(44f, 28f), 305);

            tabContents[1].Add(decrease);
            tabContents[1].Add(value);
            tabContents[1].Add(increase);
            tabContents[1].Add(CreateText(world, "-", UiAnchor.Center,
                new Vector2(RowPreviousX, y), new Vector2(44f, 20f), 306, Text, 1.3f, true));
            tabContents[1].Add(CreateText(world, "+", UiAnchor.Center,
                new Vector2(RowNextX, y), new Vector2(44f, 20f), 306, Text, 1.3f, true));

            attributeRows[i] = new CharacterCreatorAttributeRowUi(slot, decrease, increase, value);
            LinkHorizontal(world, decrease, increase);
            if (i > 0)
            {
                LinkVertical(world, attributeRows[i - 1].DecreaseButton, decrease);
                LinkVertical(world, attributeRows[i - 1].IncreaseButton, increase);
            }
        }

        // --- Tab 3: Appearance ----------------------------------------------------
        var appearanceRows = new CharacterCreatorAppearanceRowUi[AppearanceSlots.Length];
        for (var i = 0; i < AppearanceSlots.Length; i++)
        {
            var slot = AppearanceSlots[i];
            var y = -200f + i * 42f;
            AddRowLabel(world, tabContents[2], AppearanceLabels[i], y);

            var previous = CreateButton(world, GetAppearanceActionId(slot, next: false),
                UiAnchor.Center, new Vector2(RowPreviousX, y), new Vector2(44f, 26f), 305);
            var value = CreateText(world, "0/0", UiAnchor.Center,
                new Vector2(RowValueX, y), new Vector2(200f, 20f), 306, Text, 1.2f, true);
            var next = CreateButton(world, GetAppearanceActionId(slot, next: true),
                UiAnchor.Center, new Vector2(RowNextX, y), new Vector2(44f, 26f), 305);

            tabContents[2].Add(previous);
            tabContents[2].Add(value);
            tabContents[2].Add(next);
            tabContents[2].Add(CreateText(world, "<", UiAnchor.Center,
                new Vector2(RowPreviousX, y), new Vector2(44f, 20f), 306, Text, 1.2f, true));
            tabContents[2].Add(CreateText(world, ">", UiAnchor.Center,
                new Vector2(RowNextX, y), new Vector2(44f, 20f), 306, Text, 1.2f, true));

            appearanceRows[i] = new CharacterCreatorAppearanceRowUi(slot, previous, next, value);
            LinkHorizontal(world, previous, next);
            if (i > 0)
            {
                LinkVertical(world, appearanceRows[i - 1].PreviousButton, previous);
                LinkVertical(world, appearanceRows[i - 1].NextButton, next);
            }
        }

        var randomizeAppearance = CreateButton(world, ActionRandomizeAppearance, UiAnchor.Center,
            new Vector2(-240f, 186f), new Vector2(380f, 36f), 305);
        tabContents[2].Add(randomizeAppearance);
        tabContents[2].Add(CreateText(world, "[ RANDOMIZE APPEARANCE ]", UiAnchor.Center,
            new Vector2(-240f, 186f), new Vector2(380f, 20f), 306, Text, 1.1f, true));
        LinkVertical(world, appearanceRows[^1].PreviousButton, randomizeAppearance);
        LinkVertical(world, appearanceRows[^1].NextButton, randomizeAppearance);

        // --- Tab 4: Identity ------------------------------------------------------
        AddRowLabel(world, tabContents[3], "NAME", -170f);
        var nameField = CreateButton(world, ActionNameField, UiAnchor.Center,
            new Vector2(-150f, -120f), new Vector2(420f, 42f), 305);
        var nameFieldText = CreateText(world, "NAME: ", UiAnchor.Center,
            new Vector2(-150f, -120f), new Vector2(412f, 24f), 306, Text, 1.4f, false);
        var nameHint = CreateText(world, "TYPE WITH KEYBOARD - BACKSPACE DELETES", UiAnchor.Center,
            new Vector2(-150f, -86f), new Vector2(420f, 18f), 306, Muted, 1f, true);
        var randomName = CreateButton(world, ActionRandomName, UiAnchor.Center,
            new Vector2(-150f, -30f), new Vector2(300f, 36f), 305);
        tabContents[3].Add(nameField);
        tabContents[3].Add(nameFieldText);
        tabContents[3].Add(nameHint);
        tabContents[3].Add(randomName);
        tabContents[3].Add(CreateText(world, "[ RANDOM NAME ]", UiAnchor.Center,
            new Vector2(-150f, -30f), new Vector2(300f, 20f), 306, Text, 1.1f, true));

        var genderLabelY = 30f;
        AddRowLabel(world, tabContents[3], "GENDER", genderLabelY);
        var genderPrevious = CreateButton(world, ActionGenderPrevious, UiAnchor.Center,
            new Vector2(RowPreviousX, genderLabelY), new Vector2(44f, 28f), 305);
        var genderValue = CreateText(world, "MALE", UiAnchor.Center,
            new Vector2(-176f, genderLabelY), new Vector2(150f, 22f), 306, Accent, 1.4f, true);
        var genderNext = CreateButton(world, ActionGenderNext, UiAnchor.Center,
            new Vector2(RowNextX, genderLabelY), new Vector2(44f, 28f), 305);
        tabContents[3].Add(genderPrevious);
        tabContents[3].Add(genderValue);
        tabContents[3].Add(genderNext);
        tabContents[3].Add(CreateText(world, "<", UiAnchor.Center,
            new Vector2(RowPreviousX, genderLabelY), new Vector2(44f, 20f), 306, Text, 1.2f, true));
        tabContents[3].Add(CreateText(world, ">", UiAnchor.Center,
            new Vector2(RowNextX, genderLabelY), new Vector2(44f, 20f), 306, Text, 1.2f, true));

        LinkHorizontal(world, genderPrevious, genderNext);
        LinkVertical(world, nameField, genderPrevious);
        LinkVertical(world, nameField, genderNext);
        LinkVertical(world, genderPrevious, randomName);
        LinkVertical(world, genderNext, randomName);

        // --- Right panel: preview, summary, actions -------------------------------
        var previewAnchor = CreatePanel(world, isRoot: false, new UiTransformComponent
        {
            Anchor = UiAnchor.Center,
            Offset = new Vector2(380f, -150f),
            Size = new Vector2(280f, 220f),
            ZOrder = 302,
            IsVisible = false
        });
        world.Get<UiPanelComponent>(previewAnchor).BackgroundColor = PreviewBg;
        // Panel spans -260..-40 vertically; the title sits 8px below the top border.
        var previewLabel = CreateText(world, "CHARACTER PREVIEW", UiAnchor.Center,
            new Vector2(380f, -244f), new Vector2(260f, 18f), 306, Muted, 1f, true);

        var previewPrevious = CreateButton(world, ActionPreviewDirectionPrevious, UiAnchor.Center,
            new Vector2(220f, -150f), new Vector2(28f, 32f), 305);
        var previewNext = CreateButton(world, ActionPreviewDirectionNext, UiAnchor.Center,
            new Vector2(540f, -150f), new Vector2(28f, 32f), 305);
        var previewPreviousLabel = CreateText(world, "<", UiAnchor.Center,
            new Vector2(220f, -150f), new Vector2(28f, 20f), 306, Text, 1.2f, true);
        var previewNextLabel = CreateText(world, ">", UiAnchor.Center,
            new Vector2(540f, -150f), new Vector2(28f, 20f), 306, Text, 1.2f, true);

        var summaryText = CreateText(world, string.Empty, UiAnchor.Center,
            new Vector2(380f, 75f), new Vector2(320f, 200f), 306, Text, 1.1f, false);

        var confirmButton = CreateButton(world, ActionConfirmPact, UiAnchor.Center,
            new Vector2(380f, 205f), new Vector2(300f, 40f), 305);
        var confirmLabel = CreateText(world, "BEGIN HUNT", UiAnchor.Center,
            new Vector2(380f, 205f), new Vector2(300f, 22f), 306, Text, 1.3f, true);
        var backButton = CreateButton(world, ActionBack, UiAnchor.Center,
            new Vector2(380f, 255f), new Vector2(300f, 34f), 305);
        var backLabel = CreateText(world, "BACK", UiAnchor.Center,
            new Vector2(380f, 255f), new Vector2(300f, 20f), 306, Text, 1.2f, true);

        LinkVertical(world, confirmButton, backButton);
        LinkVertical(world, backButton, confirmButton);
        LinkHorizontal(world, previewPrevious, previewNext);
        LinkVertical(world, previewNext, confirmButton);

        // --- Navigation: tabs <-> their contents, right panel actions -------------
        var firstFocusablePerTab = new[]
        {
            bloodlineDecrease,
            attributeRows[0].DecreaseButton,
            appearanceRows[0].PreviousButton,
            nameField
        };

        for (var i = 0; i < CharacterCreationSystem.TabCount; i++)
        {
            if (i > 0)
            {
                LinkHorizontal(world, tabButtons[i - 1], tabButtons[i]);
            }

            world.Get<UiFocusableComponent>(tabButtons[i]).Down = firstFocusablePerTab[i];
            world.Get<UiFocusableComponent>(firstFocusablePerTab[i]).Up = tabButtons[i];
        }

        // Wrap the tab row for gamepad convenience.
        LinkHorizontal(world, tabButtons[^1], tabButtons[0]);

        var tabs = new CharacterCreatorTabUi[CharacterCreationSystem.TabCount];
        for (var i = 0; i < CharacterCreationSystem.TabCount; i++)
        {
            tabs[i] = new CharacterCreatorTabUi(i, tabButtons[i], tabLabels[i], firstFocusablePerTab[i], tabContents[i].ToArray());
        }

        return new CharacterCreatorUi(
            root,
            pointsText,
            bloodlineValue,
            bloodlineDetail,
            flawValue,
            flawDetail,
            nameField,
            nameFieldText,
            previewAnchor,
            summaryText,
            confirmButton,
            confirmLabel,
            backButton,
            backLabel,
            randomizeAppearance,
            randomName,
            tabs,
            attributeRows,
            appearanceRows,
            previewLabel,
            previewPrevious,
            previewNext,
            previewPreviousLabel,
            previewNextLabel,
            genderValue,
            genderPrevious,
            genderNext);
    }

    public static string GetTabActionId(int tabIndex) => $"{ActionTabPrefix}{tabIndex}";

    public static string GetAttributeActionId(CharacterAttributeSlot slot, bool increase)
    {
        return $"{(increase ? ActionAttributeIncreasePrefix : ActionAttributeDecreasePrefix)}{(int)slot}";
    }

    public static string GetAppearanceActionId(CharacterAppearanceSlot slot, bool next)
    {
        return $"{(next ? ActionAppearanceNextPrefix : ActionAppearancePreviousPrefix)}{(int)slot}";
    }

    public static bool TryParseTabAction(string? actionId, out int tabIndex)
    {
        tabIndex = 0;
        return TryParseIndexedAction(actionId, ActionTabPrefix, out tabIndex) &&
               tabIndex >= 0 &&
               tabIndex < CharacterCreationSystem.TabCount;
    }

    public static bool TryParseAttributeAction(
        string? actionId,
        out CharacterAttributeSlot slot,
        out int direction)
    {
        if (TryParseIndexedAction(actionId, ActionAttributeIncreasePrefix, out var index))
        {
            direction = 1;
        }
        else if (TryParseIndexedAction(actionId, ActionAttributeDecreasePrefix, out index))
        {
            direction = -1;
        }
        else
        {
            slot = default;
            direction = 0;
            return false;
        }

        if (!Enum.IsDefined(typeof(CharacterAttributeSlot), index))
        {
            slot = default;
            direction = 0;
            return false;
        }

        slot = (CharacterAttributeSlot)index;
        return true;
    }

    public static bool TryParseAppearanceAction(
        string? actionId,
        out CharacterAppearanceSlot slot,
        out int direction)
    {
        if (TryParseIndexedAction(actionId, ActionAppearanceNextPrefix, out var index))
        {
            direction = 1;
        }
        else if (TryParseIndexedAction(actionId, ActionAppearancePreviousPrefix, out index))
        {
            direction = -1;
        }
        else
        {
            slot = default;
            direction = 0;
            return false;
        }

        if (!Enum.IsDefined(typeof(CharacterAppearanceSlot), index))
        {
            slot = default;
            direction = 0;
            return false;
        }

        slot = (CharacterAppearanceSlot)index;
        return true;
    }

    private static bool TryParseIndexedAction(string? actionId, string prefix, out int index)
    {
        index = 0;
        return actionId is not null &&
               actionId.StartsWith(prefix, StringComparison.Ordinal) &&
               int.TryParse(actionId.AsSpan(prefix.Length), out index);
    }

    private static void AddRowLabel(ArchWorld world, List<Entity> contents, string label, float y)
    {
        contents.Add(CreateText(world, label, UiAnchor.Center,
            new Vector2(RowLabelX, y), new Vector2(150f, 20f), 306, Muted, 1.1f, false));
    }

    private static Entity CreatePanel(ArchWorld world, bool isRoot, UiTransformComponent transform)
    {
        return world.Create(
            transform,
            new UiPanelComponent
            {
                BackgroundColor = PanelBg,
                BorderColor = PanelBorder,
                BorderThickness = 2f
            },
            new UiScreenTagComponent { Screen = UiScreen.CharacterCreator, IsRoot = isRoot });
    }

    private static Entity CreateText(
        ArchWorld world,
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
            new UiScreenTagComponent { Screen = UiScreen.CharacterCreator, IsRoot = false });
    }

    private static Entity CreateButton(
        ArchWorld world,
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
            new UiScreenTagComponent { Screen = UiScreen.CharacterCreator, IsRoot = false });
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
}

public readonly record struct CharacterCreatorUi(
    Entity Root,
    Entity PointsText,
    Entity BloodlineValue,
    Entity BloodlineDetail,
    Entity FlawValue,
    Entity FlawDetail,
    Entity NameFieldButton,
    Entity NameFieldText,
    Entity PreviewAnchor,
    Entity SummaryText,
    Entity ConfirmButton,
    Entity ConfirmLabel,
    Entity BackButton,
    Entity BackLabel,
    Entity RandomizeAppearanceButton,
    Entity RandomNameButton,
    CharacterCreatorTabUi[] Tabs,
    CharacterCreatorAttributeRowUi[] AttributeRows,
    CharacterCreatorAppearanceRowUi[] AppearanceRows,
    Entity PreviewLabel,
    Entity PreviewPreviousButton,
    Entity PreviewNextButton,
    Entity PreviewPreviousLabel,
    Entity PreviewNextLabel,
    Entity GenderValue,
    Entity GenderPreviousButton,
    Entity GenderNextButton);

public readonly record struct CharacterCreatorTabUi(
    int Index,
    Entity Button,
    Entity Label,
    Entity FirstFocusable,
    Entity[] Contents);

public readonly record struct CharacterCreatorAttributeRowUi(
    CharacterAttributeSlot Slot,
    Entity DecreaseButton,
    Entity IncreaseButton,
    Entity ValueText);

public readonly record struct CharacterCreatorAppearanceRowUi(
    CharacterAppearanceSlot Slot,
    Entity PreviousButton,
    Entity NextButton,
    Entity ValueText);
