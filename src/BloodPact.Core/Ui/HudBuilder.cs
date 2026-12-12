using System.Numerics;
using BloodPact.Core.Ui.Components;

namespace BloodPact.Core.Ui;

public static class HudBuilder
{
    private static readonly UiColor PanelBg = new(20, 16, 26, 220);
    private static readonly UiColor PanelBorder = new(88, 72, 92);
    private static readonly UiColor OrbBg = new(24, 16, 24, 240);
    private static readonly UiColor OrbBorder = new(118, 98, 114);
    private static readonly UiColor TextLight = new(235, 228, 232);

    public static void CreateHud(UiWorld uiWorld)
    {
        ArgumentNullException.ThrowIfNull(uiWorld);
        var world = uiWorld.Entities;

        // Bottom-Left: Health Orb + label
        world.Create(
            new UiTransformComponent
            {
                Anchor = UiAnchor.BottomLeft,
                Offset = new Vector2(20f, -20f),
                Size = new Vector2(68f, 68f),
                ZOrder = 10,
                IsVisible = true
            },
            new UiBarComponent
            {
                FillFraction = 1f,
                FillColor = new UiColor(186, 38, 52),
                BackgroundColor = OrbBg,
                BorderColor = OrbBorder,
                IsOrb = true,
                FillFromBottom = true
            },
            new UiTextComponent
            {
                Text = "100/100",
                Color = TextLight,
                Scale = 2f,
                CenterHorizontally = true,
                CenterVertically = true
            },
            new UiHudElementComponent { Role = HudElementRole.HealthOrb });

        world.Create(
            new UiTransformComponent
            {
                Anchor = UiAnchor.BottomLeft,
                Offset = new Vector2(20f, -94f),
                Size = new Vector2(68f, 18f),
                ZOrder = 11,
                IsVisible = true
            },
            new UiTextComponent
            {
                Text = "HP",
                Color = new UiColor(220, 140, 150),
                Scale = 2f,
                CenterHorizontally = true,
                CenterVertically = true
            },
            new UiHudElementComponent { Role = HudElementRole.HealthText });

        // Bottom-Right: Blood Orb + label
        world.Create(
            new UiTransformComponent
            {
                Anchor = UiAnchor.BottomRight,
                Offset = new Vector2(-20f, -20f),
                Size = new Vector2(68f, 68f),
                ZOrder = 10,
                IsVisible = true
            },
            new UiBarComponent
            {
                FillFraction = 0.8f,
                FillColor = new UiColor(138, 18, 48),
                BackgroundColor = OrbBg,
                BorderColor = OrbBorder,
                IsOrb = true,
                FillFromBottom = true
            },
            new UiTextComponent
            {
                Text = "80/100",
                Color = TextLight,
                Scale = 2f,
                CenterHorizontally = true,
                CenterVertically = true
            },
            new UiHudElementComponent { Role = HudElementRole.BloodOrb });

        world.Create(
            new UiTransformComponent
            {
                Anchor = UiAnchor.BottomRight,
                Offset = new Vector2(-20f, -94f),
                Size = new Vector2(68f, 18f),
                ZOrder = 11,
                IsVisible = true
            },
            new UiTextComponent
            {
                Text = "BLOOD",
                Color = new UiColor(200, 110, 130),
                Scale = 2f,
                CenterHorizontally = true,
                CenterVertically = true
            },
            new UiHudElementComponent { Role = HudElementRole.BloodText });

        // Top-Right: Moon Phase panel, badge, and label
        world.Create(
            new UiTransformComponent
            {
                Anchor = UiAnchor.TopRight,
                Offset = new Vector2(-16f, 16f),
                Size = new Vector2(168f, 38f),
                ZOrder = 10,
                IsVisible = true
            },
            new UiPanelComponent
            {
                BackgroundColor = PanelBg,
                BorderColor = PanelBorder,
                BorderThickness = 2f
            });

        world.Create(
            new UiTransformComponent
            {
                Anchor = UiAnchor.TopRight,
                Offset = new Vector2(-150f, 23f),
                Size = new Vector2(24f, 24f),
                ZOrder = 11,
                IsVisible = true
            },
            new UiBarComponent
            {
                FillFraction = 1f,
                FillColor = new UiColor(178, 188, 212),
                BackgroundColor = OrbBg,
                BorderColor = PanelBorder,
                IsOrb = true,
                FillFromBottom = true
            },
            new UiHudElementComponent { Role = HudElementRole.MoonBadge });

        world.Create(
            new UiTransformComponent
            {
                Anchor = UiAnchor.TopRight,
                Offset = new Vector2(-24f, 23f),
                Size = new Vector2(118f, 24f),
                ZOrder = 11,
                IsVisible = true
            },
            new UiTextComponent
            {
                Text = "WAXING",
                Color = TextLight,
                Scale = 2f,
                CenterHorizontally = true,
                CenterVertically = true
            },
            new UiHudElementComponent { Role = HudElementRole.MoonLabel });

        // Top-Left: Masquerade suspicion panel, bar, and tier label
        world.Create(
            new UiTransformComponent
            {
                Anchor = UiAnchor.TopLeft,
                Offset = new Vector2(16f, 16f),
                Size = new Vector2(168f, 46f),
                ZOrder = 10,
                IsVisible = true
            },
            new UiPanelComponent
            {
                BackgroundColor = PanelBg,
                BorderColor = PanelBorder,
                BorderThickness = 2f
            });

        world.Create(
            new UiTransformComponent
            {
                Anchor = UiAnchor.TopLeft,
                Offset = new Vector2(24f, 20f),
                Size = new Vector2(152f, 12f),
                ZOrder = 11,
                IsVisible = true
            },
            new UiBarComponent
            {
                FillFraction = 0f,
                FillColor = new UiColor(86, 148, 122),
                BackgroundColor = OrbBg,
                BorderColor = PanelBorder,
                IsOrb = false,
                FillFromBottom = false
            },
            new UiHudElementComponent { Role = HudElementRole.SuspicionBar });

        world.Create(
            new UiTransformComponent
            {
                Anchor = UiAnchor.TopLeft,
                Offset = new Vector2(24f, 32f),
                Size = new Vector2(152f, 16f),
                ZOrder = 11,
                IsVisible = true
            },
            new UiTextComponent
            {
                Text = "HIDDEN",
                Color = new UiColor(156, 208, 182),
                Scale = 2f,
                CenterHorizontally = true,
                CenterVertically = true
            },
            new UiHudElementComponent { Role = HudElementRole.SuspicionLabel });

        // Bottom-Center: Action Bar Panel + 3 ability slots
        world.Create(
            new UiTransformComponent
            {
                Anchor = UiAnchor.BottomCenter,
                Offset = new Vector2(0f, -16f),
                Size = new Vector2(236f, 54f),
                ZOrder = 10,
                IsVisible = true
            },
            new UiPanelComponent
            {
                BackgroundColor = PanelBg,
                BorderColor = PanelBorder,
                BorderThickness = 2f
            });

        CreateActionSlot(
            world,
            offsetX: -74f,
            label: "E ATK",
            fillColor: new UiColor(168, 72, 76),
            HudElementRole.PrimaryAttackSlot,
            HudElementRole.PrimaryAttackLabel);
        CreateActionSlot(
            world,
            offsetX: 0f,
            label: "SPC DASH",
            fillColor: new UiColor(76, 134, 178),
            HudElementRole.DashSlot,
            HudElementRole.DashLabel);
        CreateActionSlot(
            world,
            offsetX: 74f,
            label: "F FEED",
            fillColor: new UiColor(154, 34, 62),
            HudElementRole.FeedSlot,
            HudElementRole.FeedLabel);

        // Top-Center: objective prompt
        world.Create(
            new UiTransformComponent
            {
                Anchor = UiAnchor.TopCenter,
                Offset = new Vector2(0f, 18f),
                Size = new Vector2(900f, 28f),
                ZOrder = 12,
                IsVisible = true
            },
            new UiTextComponent
            {
                Text = "OBJECTIVE: -",
                Color = new UiColor(232, 224, 210),
                Scale = 2f,
                CenterHorizontally = true,
                CenterVertically = true
            },
            new UiHudElementComponent { Role = HudElementRole.ObjectiveText });
    }

    private static void CreateActionSlot(
        Arch.Core.World world,
        float offsetX,
        string label,
        UiColor fillColor,
        HudElementRole slotRole,
        HudElementRole labelRole)
    {
        world.Create(
            new UiTransformComponent
            {
                Anchor = UiAnchor.BottomCenter,
                Offset = new Vector2(offsetX, -23f),
                Size = new Vector2(68f, 40f),
                ZOrder = 11,
                IsVisible = true
            },
            new UiBarComponent
            {
                FillFraction = 1f,
                FillColor = fillColor,
                BackgroundColor = new UiColor(30, 24, 34),
                BorderColor = PanelBorder,
                IsOrb = false,
                FillFromBottom = false
            },
            new UiHudElementComponent { Role = slotRole });

        world.Create(
            new UiTransformComponent
            {
                Anchor = UiAnchor.BottomCenter,
                Offset = new Vector2(offsetX, -23f),
                Size = new Vector2(68f, 40f),
                ZOrder = 12,
                IsVisible = true
            },
            new UiTextComponent
            {
                Text = label,
                Color = TextLight,
                Scale = 2f,
                CenterHorizontally = true,
                CenterVertically = true
            },
            new UiHudElementComponent { Role = labelRole });
    }
}
