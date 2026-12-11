using System.Text;
using System.Threading;
using Arch.Core;
using BloodPact.Core.App;
using BloodPact.Core.CharacterCreation;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Ecs.Systems;
using BloodPact.Core.Input;
using BloodPact.Core.Ui.Components;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ui.Systems;

/// <summary>
/// Drives the character creator UI: tab visibility, focus, dynamic labels and
/// button actions routed into <see cref="CharacterCreationSystem"/>.
/// Per-frame work reuses cached display strings so steady-state frames do not allocate.
/// </summary>
public sealed class CharacterCreatorUiSystem
{
    private readonly CharacterCreatorUi _ui;
    private readonly CharacterCreationSystem _creation;
    private readonly GameFlowStateMachine _flow;

    private readonly QueryDescription _screenQuery =
        new QueryDescription().WithAll<UiTransformComponent, UiScreenTagComponent>();
    private readonly QueryDescription _buttonQuery =
        new QueryDescription().WithAll<UiTransformComponent, UiButtonComponent, UiScreenTagComponent>();

    private readonly ForEach _setScreenVisibility;
    private readonly ForEach _handleButtonClick;

    private readonly string[] _bloodlineNames;
    private readonly string[] _bloodlineDetails;
    private readonly string[] _flawNames;
    private readonly string[] _flawDetails;
    private readonly string[] _appearanceNames;
    private readonly int _cloakNameOffset;
    private readonly int _outfitNameOffset;
    private readonly int _facialNameOffset;
    private readonly int _accessoryNameOffset;

    private readonly char[] _nameBuffer = new char[CharacterCreationSystem.MaxNameLength];
    private readonly StringBuilder _labelBuilder = new(256);

    private ArchWorld? _world;
    private int _updateInProgress;
    private bool _wasActive;
    private bool _labelsDirty = true;
    private int _nameLength;

    private CharacterBuilderStateComponent _builder;
    private CharacterIdentityComponent _identity;
    private CharacterAppearanceComponent _appearance;
    private CharacterBuildSnapshot _completedBuild;
    private bool _hasCompletedBuild;

    public CharacterCreatorUiSystem(
        CharacterCreatorUi ui,
        CharacterCreationSystem creation,
        GameFlowStateMachine flow)
    {
        _ui = ui;
        _creation = creation ?? throw new ArgumentNullException(nameof(creation));
        _flow = flow ?? throw new ArgumentNullException(nameof(flow));
        _setScreenVisibility = SetScreenVisibility;
        _handleButtonClick = HandleButtonClick;

        var config = _creation.Config;
        _bloodlineNames = new string[config.Bloodlines.Count];
        _bloodlineDetails = new string[config.Bloodlines.Count];
        for (var i = 0; i < config.Bloodlines.Count; i++)
        {
            var bloodline = config.Bloodlines[i];
            _bloodlineNames[i] = HumanizeId(bloodline.Id);
            var bonuses = bloodline.AttributeBonuses;
            _bloodlineDetails[i] =
                $"{_bloodlineNames[i]}\n" +
                $"STR {FormatBonus(bonuses.Strength)}   DEX {FormatBonus(bonuses.Dexterity)}   VIT {FormatBonus(bonuses.Vitality)}\n" +
                $"BLD {FormatBonus(bonuses.BloodPotency)}   OCC {FormatBonus(bonuses.Occultism)}\n" +
                $"STARTING PATH: {bloodline.StartingPowerBranch.ToString().ToUpperInvariant()}";
        }

        _flawNames = new string[config.DarkFlaws.Count + 1];
        _flawDetails = new string[config.DarkFlaws.Count + 1];
        _flawNames[0] = "NO FLAW";
        _flawDetails[0] = "NO DARK FLAW - NO BONUS POINTS";
        for (var i = 0; i < config.DarkFlaws.Count; i++)
        {
            var flaw = config.DarkFlaws[i];
            _flawNames[i + 1] = HumanizeId(flaw.Id);
            _flawDetails[i + 1] = $"+{flaw.BonusPoints} CREATION POINTS\nTHE PACT DEMANDS ITS PRICE";
        }

        var options = config.AppearanceOptions;
        _cloakNameOffset = options.HairStyleKeys.Count;
        _outfitNameOffset = _cloakNameOffset + options.CloakStyleKeys.Count;
        _facialNameOffset = _outfitNameOffset + options.OutfitStyleKeys.Count;
        _accessoryNameOffset = _facialNameOffset + options.FacialDetailKeys.Count;
        _appearanceNames = new string[_accessoryNameOffset + options.AccessoryKeys.Count];
        var next = 0;
        foreach (var key in options.HairStyleKeys)
        {
            _appearanceNames[next++] = HumanizeId(key);
        }

        foreach (var key in options.CloakStyleKeys)
        {
            _appearanceNames[next++] = HumanizeId(key);
        }

        foreach (var key in options.OutfitStyleKeys)
        {
            _appearanceNames[next++] = HumanizeId(key);
        }

        foreach (var key in options.FacialDetailKeys)
        {
            _appearanceNames[next++] = HumanizeId(key);
        }

        foreach (var key in options.AccessoryKeys)
        {
            _appearanceNames[next++] = HumanizeId(key);
        }

        Reset();
    }

    public CharacterCreatorUi Ui => _ui;
    public CharacterBuilderStateComponent Builder => _builder;
    public CharacterIdentityComponent Identity => _identity;
    public CharacterAppearanceComponent Appearance => _appearance;
    public Direction8 PreviewDirection { get; private set; } = Direction8.South;
    public bool HasCompletedBuild => _hasCompletedBuild;

    /// <summary>Clears the in-progress build, its name buffer and UI labels.</summary>
    public void Reset()
    {
        _builder = _creation.CreateInitialBuilderState();
        _identity = _creation.CreateInitialIdentity();
        _appearance = _creation.CreateInitialAppearance();
        PreviewDirection = Direction8.South;
        _nameLength = 0;
        _labelsDirty = true;
    }

    public void Update(ArchWorld uiWorld, InputFrame input)
    {
        ArgumentNullException.ThrowIfNull(uiWorld);

        if (Interlocked.CompareExchange(ref _updateInProgress, 1, 0) != 0)
        {
            throw new InvalidOperationException("Character creator system updates cannot overlap.");
        }

        _world = uiWorld;
        try
        {
            var active = _flow.State == GameFlowState.CharacterCreator;
            if (active)
            {
                if (!_wasActive || _flow.CharacterCreatorResetRequested)
                {
                    Reset();
                    _flow.AcknowledgeCharacterCreatorReset();
                }

                if ((input.PressedActions & GameAction.UiCancel) != 0)
                {
                    _flow.CancelCharacterCreator();
                    active = false;
                }
            }

            _wasActive = active;
            ApplyVisibility(uiWorld, active);
            if (!active)
            {
                return;
            }

            HandleTypedInput(input);
            if (_labelsDirty)
            {
                SyncLabels(uiWorld);
            }

            EnsureInitialFocus(uiWorld);
        }
        finally
        {
            _world = null;
            Volatile.Write(ref _updateInProgress, 0);
        }
    }

    public void ConsumeClicks(ArchWorld uiWorld)
    {
        ArgumentNullException.ThrowIfNull(uiWorld);

        if (_flow.State != GameFlowState.CharacterCreator)
        {
            return;
        }

        if (Interlocked.CompareExchange(ref _updateInProgress, 1, 0) != 0)
        {
            throw new InvalidOperationException("Character creator system updates cannot overlap.");
        }

        _world = uiWorld;
        try
        {
            uiWorld.Query(in _buttonQuery, _handleButtonClick);
        }
        finally
        {
            _world = null;
            Volatile.Write(ref _updateInProgress, 0);
        }
    }

    /// <summary>Re-applies screen visibility immediately (for example right after confirming the pact).</summary>
    public void RefreshVisibility(ArchWorld uiWorld)
    {
        ArgumentNullException.ThrowIfNull(uiWorld);
        _world = uiWorld;
        try
        {
            uiWorld.Query(in _screenQuery, _setScreenVisibility);
        }
        finally
        {
            _world = null;
        }
    }

    /// <summary>Applies the confirmed build to a freshly created player entity, if one is pending.</summary>
    public bool TryApplyCompletedBuild(ArchWorld gameplayWorld, Entity playerEntity)
    {
        ArgumentNullException.ThrowIfNull(gameplayWorld);
        if (!_hasCompletedBuild)
        {
            return false;
        }

        _creation.ApplyToPlayerEntity(
            gameplayWorld,
            playerEntity,
            _completedBuild.Builder,
            _completedBuild.Identity,
            _completedBuild.Appearance);
        _hasCompletedBuild = false;
        return true;
    }

    private void ApplyVisibility(ArchWorld uiWorld, bool active)
    {
        _world = uiWorld;
        uiWorld.Query(in _screenQuery, _setScreenVisibility);

        var activeTab = _builder.ActiveTabIndex;
        for (var i = 0; i < _ui.Tabs.Length; i++)
        {
            var tab = _ui.Tabs[i];
            var tabVisible = active && i == activeTab;
            foreach (var entity in tab.Contents)
            {
                if (!uiWorld.IsAlive(entity))
                {
                    continue;
                }

                if (uiWorld.Has<UiTransformComponent>(entity))
                {
                    uiWorld.Get<UiTransformComponent>(entity).IsVisible = tabVisible;
                }

                if (!tabVisible && uiWorld.Has<UiFocusableComponent>(entity))
                {
                    uiWorld.Get<UiFocusableComponent>(entity).IsFocused = false;
                }
            }

            if (uiWorld.IsAlive(tab.Label) && uiWorld.Has<UiTextComponent>(tab.Label))
            {
                uiWorld.Get<UiTextComponent>(tab.Label).Color = i == activeTab ? AccentColor : TextColor;
            }
        }

        _world = null;
    }

    private void SetScreenVisibility(Entity entity)
    {
        var world = GetWorld();
        var tag = world.Get<UiScreenTagComponent>(entity);
        if (tag.Screen != UiScreen.CharacterCreator)
        {
            return;
        }

        var active = _flow.State == GameFlowState.CharacterCreator;
        world.Get<UiTransformComponent>(entity).IsVisible = active;
        if (!active && world.Has<UiFocusableComponent>(entity))
        {
            world.Get<UiFocusableComponent>(entity).IsFocused = false;
        }
    }

    private void EnsureInitialFocus(ArchWorld uiWorld)
    {
        if (HasVisibleFocus(uiWorld))
        {
            return;
        }

        var tab = _ui.Tabs[_builder.ActiveTabIndex];
        if (IsFocusable(uiWorld, tab.Button))
        {
            uiWorld.Get<UiFocusableComponent>(tab.Button).IsFocused = true;
        }
    }

    private bool HasVisibleFocus(ArchWorld uiWorld)
    {
        foreach (var tab in _ui.Tabs)
        {
            if (IsFocused(uiWorld, tab.Button) || IsFocused(uiWorld, tab.FirstFocusable))
            {
                return true;
            }

            var contents = tab.Contents;
            for (var i = 0; i < contents.Length; i++)
            {
                if (IsFocused(uiWorld, contents[i]))
                {
                    return true;
                }
            }
        }

        return IsFocused(uiWorld, _ui.ConfirmButton) || IsFocused(uiWorld, _ui.BackButton);
    }

    private static bool IsFocused(ArchWorld uiWorld, Entity entity)
    {
        return entity != Entity.Null &&
               uiWorld.IsAlive(entity) &&
               uiWorld.Has<UiTransformComponent>(entity) &&
               uiWorld.Get<UiTransformComponent>(entity).IsVisible &&
               uiWorld.Has<UiFocusableComponent>(entity) &&
               uiWorld.Get<UiFocusableComponent>(entity).IsFocused;
    }

    private static bool IsFocusable(ArchWorld uiWorld, Entity entity)
    {
        return entity != Entity.Null &&
               uiWorld.IsAlive(entity) &&
               uiWorld.Has<UiTransformComponent>(entity) &&
               uiWorld.Has<UiFocusableComponent>(entity);
    }

    private void HandleTypedInput(InputFrame input)
    {
        var changed = false;

        if (input.TypedChar is { } typed && _nameLength < _nameBuffer.Length && IsAllowedNameChar(typed))
        {
            _nameBuffer[_nameLength++] = typed;
            changed = true;
        }

        if (input.BackspacePressed && _nameLength > 0)
        {
            _nameLength--;
            changed = true;
        }

        if (changed)
        {
            CommitName();
        }
    }

    private void CommitName()
    {
        var name = new string(_nameBuffer, 0, _nameLength);
        _creation.TrySetName(ref _builder, ref _identity, name);
        _labelsDirty = true;
    }

    private static bool IsAllowedNameChar(char character)
    {
        return char.IsLetterOrDigit(character) || character == ' ' || character == '\'';
    }

    private void HandleButtonClick(Entity entity)
    {
        var world = GetWorld();
        if (!world.Has<UiScreenTagComponent>(entity))
        {
            return;
        }

        var tag = world.Get<UiScreenTagComponent>(entity);
        if (tag.Screen != UiScreen.CharacterCreator)
        {
            return;
        }

        ref var transform = ref world.Get<UiTransformComponent>(entity);
        ref var button = ref world.Get<UiButtonComponent>(entity);
        if (!transform.IsVisible || !button.IsEnabled || !button.WasClicked)
        {
            return;
        }

        var actionId = button.ActionId;
        button.WasClicked = false;
        HandleAction(actionId);
    }

    private void HandleAction(string? actionId)
    {
        if (actionId == CharacterCreatorUiBuilder.ActionBack)
        {
            _hasCompletedBuild = false;
            _flow.CancelCharacterCreator();
            Reset();
            return;
        }

        if (actionId == CharacterCreatorUiBuilder.ActionConfirmPact)
        {
            if (!_builder.IsNameValid)
            {
                return;
            }

            _completedBuild = new CharacterBuildSnapshot(_builder, _identity, _appearance);
            _hasCompletedBuild = true;
            _flow.ConfirmPact();
            return;
        }

        if (actionId == CharacterCreatorUiBuilder.ActionRandomName)
        {
            _creation.RandomizeName(ref _identity);
            CopyIdentityNameToBuffer();
            _creation.TrySetName(ref _builder, ref _identity, _identity.Name);
            _labelsDirty = true;
            return;
        }

        if (actionId == CharacterCreatorUiBuilder.ActionRandomizeAppearance)
        {
            _creation.RandomizeAppearance(ref _appearance, ref _identity);
            _labelsDirty = true;
            return;
        }

        if (actionId is CharacterCreatorUiBuilder.ActionGenderPrevious or CharacterCreatorUiBuilder.ActionGenderNext)
        {
            _creation.ToggleGender(
                ref _identity,
                actionId == CharacterCreatorUiBuilder.ActionGenderNext ? 1 : -1);
            _labelsDirty = true;
            return;
        }

        if (actionId is CharacterCreatorUiBuilder.ActionPreviewDirectionPrevious
            or CharacterCreatorUiBuilder.ActionPreviewDirectionNext)
        {
            var delta = actionId == CharacterCreatorUiBuilder.ActionPreviewDirectionNext ? 1 : -1;
            PreviewDirection = RotateDirection(PreviewDirection, delta);
            return;
        }

        if (actionId is CharacterCreatorUiBuilder.ActionBloodlinePrevious or CharacterCreatorUiBuilder.ActionBloodlineNext)
        {
            _creation.CycleBloodline(
                ref _identity,
                actionId == CharacterCreatorUiBuilder.ActionBloodlineNext ? 1 : -1);
            _labelsDirty = true;
            return;
        }

        if (actionId is CharacterCreatorUiBuilder.ActionFlawPrevious or CharacterCreatorUiBuilder.ActionFlawNext)
        {
            _creation.CycleFlaw(
                ref _builder,
                ref _identity,
                actionId == CharacterCreatorUiBuilder.ActionFlawNext ? 1 : -1);
            _labelsDirty = true;
            return;
        }

        if (CharacterCreatorUiBuilder.TryParseTabAction(actionId, out var tabIndex))
        {
            _creation.SetActiveTab(ref _builder, tabIndex);
            _labelsDirty = true;
            return;
        }

        if (CharacterCreatorUiBuilder.TryParseAttributeAction(actionId, out var attributeSlot, out var attributeDirection))
        {
            if (attributeDirection > 0)
            {
                _creation.TryAllocateAttribute(ref _builder, attributeSlot);
            }
            else
            {
                _creation.TryDeallocateAttribute(ref _builder, attributeSlot);
            }

            _labelsDirty = true;
            return;
        }

        if (CharacterCreatorUiBuilder.TryParseAppearanceAction(actionId, out var appearanceSlot, out var appearanceDirection))
        {
            _creation.CycleAppearance(ref _appearance, ref _identity, appearanceSlot, appearanceDirection);
            _labelsDirty = true;
        }
    }

    private void CopyIdentityNameToBuffer()
    {
        var name = _identity.Name ?? string.Empty;
        _nameLength = Math.Min(name.Length, _nameBuffer.Length);
        name.CopyTo(0, _nameBuffer, 0, _nameLength);
    }

    private void SyncLabels(ArchWorld uiWorld)
    {
        var config = _creation.Config;

        _labelBuilder.Clear().Append("POINTS: ").Append(_builder.UnspentPoints);
        SetText(uiWorld, _ui.PointsText, _labelBuilder);

        SetText(uiWorld, _ui.BloodlineValue, _bloodlineNames[_identity.BloodlineIndex]);
        SetText(uiWorld, _ui.BloodlineDetail, _bloodlineDetails[_identity.BloodlineIndex]);

        var flawNameIndex = _identity.FlawIndex + 1;
        SetText(uiWorld, _ui.FlawValue, _flawNames[flawNameIndex]);
        SetText(uiWorld, _ui.FlawDetail, _flawDetails[flawNameIndex]);

        foreach (var row in _ui.AttributeRows)
        {
            var value = _creation.GetAttributeValue(_builder, row.Slot);
            _labelBuilder.Clear().Append(value);
            SetText(uiWorld, row.ValueText, _labelBuilder);
        }

        var options = config.AppearanceOptions;
        foreach (var row in _ui.AppearanceRows)
        {
            var index = GetAppearanceIndex(row.Slot);
            var count = GetAppearanceOptionCount(row.Slot, options);
            _labelBuilder.Clear().Append(index + 1).Append('/').Append(count);
            if (IsNamedOptionSlot(row.Slot))
            {
                _labelBuilder.Append(' ').Append(GetAppearanceName(row.Slot, index, options));
            }

            SetText(uiWorld, row.ValueText, _labelBuilder);
        }

        _labelBuilder.Clear().Append("NAME: ").Append(_identity.Name ?? string.Empty);
        SetText(uiWorld, _ui.NameFieldText, _labelBuilder);
        SetTextColor(uiWorld, _ui.NameFieldText, _builder.IsNameValid ? AccentColor : InvalidColor);

        SetText(uiWorld, _ui.GenderValue,
            _identity.Gender == CharacterGender.Female ? "FEMALE" : "MALE");

        BuildSummary();
        SetText(uiWorld, _ui.SummaryText, _labelBuilder);

        SetButtonEnabled(uiWorld, _ui.ConfirmButton, _builder.IsNameValid);

        _labelsDirty = false;
    }

    private void BuildSummary()
    {
        _labelBuilder.Clear();
        _labelBuilder.Append("NAME: ").Append(_identity.Name ?? string.Empty).Append('\n');
        _labelBuilder.Append("GENDER: ")
            .Append(_identity.Gender == CharacterGender.Female ? "FEMALE" : "MALE").Append('\n');
        _labelBuilder.Append("BLOODLINE: ").Append(_bloodlineNames[_identity.BloodlineIndex]).Append('\n');
        _labelBuilder.Append("FLAW: ").Append(_flawNames[_identity.FlawIndex + 1]).Append('\n');
        _labelBuilder.Append("STR ").Append(_builder.BaseStrength)
            .Append("  DEX ").Append(_builder.BaseDexterity)
            .Append("  VIT ").Append(_builder.BaseVitality).Append('\n');
        _labelBuilder.Append("BLD ").Append(_builder.BaseBloodPotency)
            .Append("  OCC ").Append(_builder.BaseOccultism).Append('\n');
        _labelBuilder.Append("UNSPENT: ").Append(_builder.UnspentPoints);
    }

    private int GetAppearanceIndex(CharacterAppearanceSlot slot)
    {
        return slot switch
        {
            CharacterAppearanceSlot.SkinColor => _appearance.SkinColorIndex,
            CharacterAppearanceSlot.HairStyle => _appearance.HairStyleIndex,
            CharacterAppearanceSlot.HairColor => _appearance.HairColorIndex,
            CharacterAppearanceSlot.EyeColor => _appearance.EyeColorIndex,
            CharacterAppearanceSlot.CloakStyle => _appearance.CloakStyleIndex,
            CharacterAppearanceSlot.CloakColor => _appearance.CloakColorIndex,
            CharacterAppearanceSlot.Outfit => _identity.OutfitIndex,
            CharacterAppearanceSlot.FacialDetail => _identity.FacialDetailIndex,
            CharacterAppearanceSlot.Accessory => _identity.AccessoryIndex,
            _ => 0
        };
    }

    private static bool IsNamedOptionSlot(CharacterAppearanceSlot slot)
    {
        return slot is CharacterAppearanceSlot.HairStyle
            or CharacterAppearanceSlot.CloakStyle
            or CharacterAppearanceSlot.Outfit
            or CharacterAppearanceSlot.FacialDetail
            or CharacterAppearanceSlot.Accessory;
    }

    private static int GetAppearanceOptionCount(CharacterAppearanceSlot slot, AppearanceOptions options)
    {
        return slot switch
        {
            CharacterAppearanceSlot.SkinColor => options.SkinTones.Count,
            CharacterAppearanceSlot.HairStyle => options.HairStyleKeys.Count,
            CharacterAppearanceSlot.HairColor => options.HairColors.Count,
            CharacterAppearanceSlot.EyeColor => options.EyeColors.Count,
            CharacterAppearanceSlot.CloakStyle => options.CloakStyleKeys.Count,
            CharacterAppearanceSlot.CloakColor => options.CloakColors.Count,
            CharacterAppearanceSlot.Outfit => options.OutfitStyleKeys.Count,
            CharacterAppearanceSlot.FacialDetail => options.FacialDetailKeys.Count,
            CharacterAppearanceSlot.Accessory => options.AccessoryKeys.Count,
            _ => 0
        };
    }

    private string GetAppearanceName(CharacterAppearanceSlot slot, int index, AppearanceOptions options)
    {
        IReadOnlyList<string> keys;
        int offset;
        switch (slot)
        {
            case CharacterAppearanceSlot.HairStyle:
                keys = options.HairStyleKeys;
                offset = 0;
                break;
            case CharacterAppearanceSlot.CloakStyle:
                keys = options.CloakStyleKeys;
                offset = _cloakNameOffset;
                break;
            case CharacterAppearanceSlot.Outfit:
                keys = options.OutfitStyleKeys;
                offset = _outfitNameOffset;
                break;
            case CharacterAppearanceSlot.FacialDetail:
                keys = options.FacialDetailKeys;
                offset = _facialNameOffset;
                break;
            case CharacterAppearanceSlot.Accessory:
                keys = options.AccessoryKeys;
                offset = _accessoryNameOffset;
                break;
            default:
                return string.Empty;
        }

        if (index < 0 || index >= keys.Count)
        {
            return string.Empty;
        }

        var displayIndex = offset + index;
        return displayIndex >= 0 && displayIndex < _appearanceNames.Length
            ? _appearanceNames[displayIndex]
            : HumanizeId(keys[index]);
    }

    private static Direction8 RotateDirection(Direction8 direction, int delta)
    {
        var next = ((int)direction + delta) % 8;
        if (next < 0)
        {
            next += 8;
        }

        return (Direction8)next;
    }

    private static string HumanizeId(string id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return string.Empty;
        }

        var buffer = new char[id.Length];
        var length = 0;
        foreach (var character in id)
        {
            buffer[length++] = character is '_' or '-' ? ' ' : char.ToUpperInvariant(character);
        }

        return new string(buffer, 0, length);
    }

    private static string FormatBonus(int value)
    {
        return value >= 0 ? $"+{value}" : value.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private void SetText(ArchWorld uiWorld, Entity entity, StringBuilder builder)
    {
        if (entity == Entity.Null || !uiWorld.IsAlive(entity) || !uiWorld.Has<UiTextComponent>(entity))
        {
            return;
        }

        ref var text = ref uiWorld.Get<UiTextComponent>(entity);
        if (text.Text is { } current &&
            current.Length == builder.Length &&
            Matches(current, builder))
        {
            return;
        }

        text.Text = builder.ToString();
    }

    private void SetText(ArchWorld uiWorld, Entity entity, string value)
    {
        if (entity == Entity.Null || !uiWorld.IsAlive(entity) || !uiWorld.Has<UiTextComponent>(entity))
        {
            return;
        }

        ref var text = ref uiWorld.Get<UiTextComponent>(entity);
        if (string.Equals(text.Text, value, StringComparison.Ordinal))
        {
            return;
        }

        text.Text = value;
    }

    private static bool Matches(string current, StringBuilder builder)
    {
        for (var i = 0; i < builder.Length; i++)
        {
            if (current[i] != builder[i])
            {
                return false;
            }
        }

        return true;
    }

    private static void SetTextColor(ArchWorld uiWorld, Entity entity, UiColor color)
    {
        if (entity != Entity.Null && uiWorld.IsAlive(entity) && uiWorld.Has<UiTextComponent>(entity))
        {
            uiWorld.Get<UiTextComponent>(entity).Color = color;
        }
    }

    private static void SetButtonEnabled(ArchWorld uiWorld, Entity entity, bool enabled)
    {
        if (entity != Entity.Null && uiWorld.IsAlive(entity) && uiWorld.Has<UiButtonComponent>(entity))
        {
            uiWorld.Get<UiButtonComponent>(entity).IsEnabled = enabled;
        }
    }

    private ArchWorld GetWorld()
    {
        return _world ?? throw new InvalidOperationException("Character creator query is not active.");
    }

    private static readonly UiColor TextColor = new(235, 228, 232);
    private static readonly UiColor AccentColor = new(220, 170, 120);
    private static readonly UiColor InvalidColor = new(220, 110, 110);

    private readonly record struct CharacterBuildSnapshot(
        CharacterBuilderStateComponent Builder,
        CharacterIdentityComponent Identity,
        CharacterAppearanceComponent Appearance);
}
