using System.Numerics;
using Arch.Core;
using BloodPact.Core.Ecs;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ui;
using BloodPact.Core.Ui.Components;
using BloodPact.Core.Ui.Systems;

namespace BloodPact.Core.Tests.Ui;

public sealed class HudSyncSystemTests
{
    [Fact]
    public void Update_WhenGameplayStateChanges_SyncsOrbsMoonPhaseAndCooldownSlots()
    {
        using var gameplayWorld = new GameplayWorld();
        using var uiWorld = new UiWorld();
        HudBuilder.CreateHud(uiWorld);

        gameplayWorld.Entities.Create(new MoonCycleComponent
        {
            Phase = MoonPhase.BloodMoon,
            PhaseDurationSeconds = 30f
        });
        var player = gameplayWorld.Entities.Create(
            new PositionComponent { Value = Vector2.Zero },
            new HealthComponent { Current = 45f, Max = 100f },
            new BloodPoolComponent { Current = 0f, Max = 100f, DecayRate = 1f },
            new BloodFrenzyComponent { IsActive = true, MeleeDamageMultiplier = 1.35f },
            new FactionComponent { Value = Faction.Player },
            new MeleeAttackComponent { CooldownSeconds = 1f, CooldownRemaining = 0.25f },
            new DashComponent { CooldownSeconds = 1f, CooldownRemaining = 0.5f },
            new FeedComponent { Range = 2f, RecoverySeconds = 0.5f, RecoveryRemainingSeconds = 0f });
        gameplayWorld.Entities.Create(
            new PositionComponent { Value = new Vector2(1.5f, 0f) },
            new HealthComponent { Current = 15f, Max = 100f },
            new FactionComponent { Value = Faction.Enemy },
            new StaggerComponent { HealthThresholdFraction = 0.2f, DurationSeconds = 4f, RemainingSeconds = 2f });

        new HudSyncSystem().Update(uiWorld.Entities, gameplayWorld.Entities, player);

        Assert.Equal(0.45f, GetBar(uiWorld, HudElementRole.HealthOrb).FillFraction, precision: 4);
        Assert.Equal("45/100", GetText(uiWorld, HudElementRole.HealthOrb).Text);
        Assert.Equal(0f, GetBar(uiWorld, HudElementRole.BloodOrb).FillFraction);
        Assert.Equal("FRENZY!", GetText(uiWorld, HudElementRole.BloodText).Text);
        Assert.Equal("BLOOD MOON", GetText(uiWorld, HudElementRole.MoonLabel).Text);
        Assert.Equal(0.75f, GetBar(uiWorld, HudElementRole.PrimaryAttackSlot).FillFraction, precision: 4);
        Assert.Equal(0.5f, GetBar(uiWorld, HudElementRole.DashSlot).FillFraction, precision: 4);
        Assert.Equal(1f, GetBar(uiWorld, HudElementRole.FeedSlot).FillFraction, precision: 4);
    }

    private static UiBarComponent GetBar(UiWorld uiWorld, HudElementRole role)
    {
        var result = default(UiBarComponent);
        var query = new QueryDescription().WithAll<UiHudElementComponent, UiBarComponent>();
        uiWorld.Entities.Query(in query, (ref UiHudElementComponent hud, ref UiBarComponent bar) =>
        {
            if (hud.Role == role)
            {
                result = bar;
            }
        });
        return result;
    }

    private static UiTextComponent GetText(UiWorld uiWorld, HudElementRole role)
    {
        var result = default(UiTextComponent);
        var query = new QueryDescription().WithAll<UiHudElementComponent, UiTextComponent>();
        uiWorld.Entities.Query(in query, (ref UiHudElementComponent hud, ref UiTextComponent text) =>
        {
            if (hud.Role == role)
            {
                result = text;
            }
        });
        return result;
    }
}
