using BloodPact.Core.Events;
using Microsoft.Xna.Framework;
using NumericsVector2 = System.Numerics.Vector2;

namespace BloodPact.Client.Rendering;

/// <summary>
/// Consumes combat gameplay events and turns them into deterministic, allocation-free
/// hitstop frames, directional camera impulses, trauma shake and low-frequency rumble.
/// The controller also forwards the same events to the blood and combat-text pools so
/// the shared event buffer is drained exactly once per frame.
/// </summary>
public sealed class CameraFeedbackController
{
    public const float MeleeHitstopSeconds = 0.035f;
    public const float FeedHitstopSeconds = 0.065f;
    public const float RumbleSeconds = 0.25f;
    public const float MeleeImpulsePixels = 2.5f;
    public const float FeedImpulsePixels = 5f;

    private const float TraumaDecayPerSecond = 2.8f;
    private const float MaxShakePixels = 5f;
    private const float RumblePixels = 2.5f;
    private const float MeleeTrauma = 0.4f;
    private const float FeedTrauma = 0.85f;

    private readonly BloodEffectsRenderer? _bloodEffects;
    private readonly FloatingCombatTextRenderer? _combatText;

    private NumericsVector2 _focus;
    private NumericsVector2 _impulseDirection = NumericsVector2.UnitX;
    private float _impulseMagnitude;
    private float _impulseDuration;
    private float _impulseRemaining;
    private float _hitstopRemaining;
    private float _trauma;
    private float _rumbleRemaining;
    private float _clock;
    private Vector2 _screenOffset;

    public CameraFeedbackController(
        BloodEffectsRenderer? bloodEffects = null,
        FloatingCombatTextRenderer? combatText = null)
    {
        _bloodEffects = bloodEffects;
        _combatText = combatText;
    }

    /// <summary>True while the simulation should be frozen for hitstop.</summary>
    public bool IsSimulationFrozen => _hitstopRemaining > 0f;

    /// <summary>Pixel offset applied to the camera transform this frame.</summary>
    public Vector2 ScreenOffset => _screenOffset;

    public float Trauma => _trauma;

    public float HitstopRemaining => _hitstopRemaining;

    public void SetFocus(NumericsVector2 focus)
    {
        _focus = focus;
        _bloodEffects?.SetFocus(focus);
    }

    /// <summary>
    /// Drains every queued gameplay event, applying camera feedback and forwarding the
    /// event to the blood and floating-text pools. Never allocates.
    /// </summary>
    public void Consume(GameplayEventBuffer buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        while (buffer.TryDequeue(out var gameplayEvent))
        {
            Accept(in gameplayEvent);
        }
    }

    public void Accept(in GameplayEvent gameplayEvent)
    {
        switch (gameplayEvent.Type)
        {
            case GameplayEventType.MeleeHit:
                _hitstopRemaining = MathF.Max(_hitstopRemaining, MeleeHitstopSeconds);
                _trauma = MathF.Min(1f, _trauma + MeleeTrauma);
                ApplyImpulse(gameplayEvent.WorldPosition, MeleeImpulsePixels, 0.09f, 1f);
                break;

            case GameplayEventType.FeedExecuted:
                _hitstopRemaining = MathF.Max(_hitstopRemaining, FeedHitstopSeconds);
                _trauma = MathF.Min(1f, _trauma + FeedTrauma);
                ApplyImpulse(gameplayEvent.WorldPosition, FeedImpulsePixels, 0.14f, 0.85f);
                break;

            case GameplayEventType.BeastHowl:
            case GameplayEventType.BloodFrenzyTriggered:
                _rumbleRemaining = MathF.Max(_rumbleRemaining, RumbleSeconds);
                break;

            default:
                break;
        }

        _bloodEffects?.HandleEvent(in gameplayEvent);
        _combatText?.HandleEvent(in gameplayEvent);
    }

    public void Update(float elapsedSeconds)
    {
        if (!float.IsFinite(elapsedSeconds) || elapsedSeconds <= 0f)
        {
            return;
        }

        _clock += elapsedSeconds;
        _hitstopRemaining = MathF.Max(0f, _hitstopRemaining - elapsedSeconds);
        _trauma = MathF.Max(0f, _trauma - TraumaDecayPerSecond * elapsedSeconds);
        _rumbleRemaining = MathF.Max(0f, _rumbleRemaining - elapsedSeconds);
        _impulseRemaining = MathF.Max(0f, _impulseRemaining - elapsedSeconds);

        var shakeAmount = _trauma * _trauma * MaxShakePixels;
        var shake = new Vector2(
            MathF.Sin(_clock * 137f) * shakeAmount,
            MathF.Cos(_clock * 191f) * shakeAmount);

        var rumble = Vector2.Zero;
        if (_rumbleRemaining > 0f)
        {
            var rumbleScale = MathF.Min(1f, _rumbleRemaining / RumbleSeconds);
            rumble = new Vector2(
                MathF.Sin(_clock * 24f),
                MathF.Cos(_clock * 31f)) * (RumblePixels * rumbleScale);
        }

        var impulseScale = _impulseDuration > 0f ? _impulseRemaining / _impulseDuration : 0f;
        var impulse = new Vector2(
            _impulseDirection.X,
            _impulseDirection.Y) * (_impulseMagnitude * impulseScale);

        var offset = shake + rumble + impulse;
        _screenOffset = new Vector2(MathF.Round(offset.X), MathF.Round(offset.Y));
    }

    public void Reset()
    {
        _focus = NumericsVector2.Zero;
        _impulseDirection = NumericsVector2.UnitX;
        _impulseMagnitude = 0f;
        _impulseDuration = 0f;
        _impulseRemaining = 0f;
        _hitstopRemaining = 0f;
        _trauma = 0f;
        _rumbleRemaining = 0f;
        _clock = 0f;
        _screenOffset = Vector2.Zero;
    }

    private void ApplyImpulse(
        NumericsVector2 eventPosition,
        float magnitude,
        float duration,
        float traumaWeight)
    {
        var direction = eventPosition - _focus;
        if (direction.LengthSquared() < 0.0001f)
        {
            direction = new NumericsVector2(
                MathF.Sin((eventPosition.X + 1f) * 12.9898f),
                MathF.Cos((eventPosition.Y + 1f) * 78.233f));
        }

        if (direction.LengthSquared() < 0.0001f)
        {
            direction = NumericsVector2.UnitX;
        }

        direction = NumericsVector2.Normalize(direction) * -1f;
        _impulseDirection = direction;
        _impulseMagnitude = magnitude * traumaWeight;
        _impulseDuration = duration;
        _impulseRemaining = duration;
    }
}
