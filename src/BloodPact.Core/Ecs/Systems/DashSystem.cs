using System.Numerics;
using System.Threading;
using Arch.Core;
using BloodPact.Core.Audio;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Events;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ecs.Systems;

public sealed class DashSystem
{
    private readonly QueryDescription _dashers =
        new QueryDescription().WithAll<PositionComponent, DashComponent, InvulnerabilityComponent>();
    private readonly ForEach _updateDash;
    private ArchWorld? _world;
    private float _elapsedSeconds;
    private bool _movementApplied;
    private int _updateInProgress;

    public DashSystem()
    {
        _updateDash = UpdateDash;
    }

    public AudioEventBuffer? AudioEvents { get; set; }

    public GameplayEventBuffer? GameplayEvents { get; set; }

    public bool Update(ArchWorld world, float elapsedSeconds)
    {
        ArgumentNullException.ThrowIfNull(world);

        if (!float.IsFinite(elapsedSeconds) || elapsedSeconds < 0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(elapsedSeconds),
                elapsedSeconds,
                "Elapsed time must be finite and non-negative.");
        }

        if (Interlocked.CompareExchange(ref _updateInProgress, 1, 0) != 0)
        {
            throw new InvalidOperationException("Dash system updates cannot overlap.");
        }

        _world = world;
        _elapsedSeconds = elapsedSeconds;
        _movementApplied = false;

        try
        {
            world.Query(in _dashers, _updateDash);
            return _movementApplied;
        }
        finally
        {
            _world = null;
            Volatile.Write(ref _updateInProgress, 0);
        }
    }

    private void UpdateDash(Entity entity)
    {
        var world = GetActiveWorld();
        ref var position = ref world.Get<PositionComponent>(entity);
        ref var dash = ref world.Get<DashComponent>(entity);
        ref var invulnerability = ref world.Get<InvulnerabilityComponent>(entity);

        ValidateState(position.Value, dash, invulnerability);
        dash.CooldownRemaining = MathF.Max(0f, dash.CooldownRemaining - _elapsedSeconds);

        if (dash.IsRequested)
        {
            dash.IsRequested = false;
            if (dash.CooldownRemaining <= 0f && dash.RemainingSeconds <= 0f)
            {
                var directionLength = Math.Sqrt(
                    (double)dash.Direction.X * dash.Direction.X +
                    (double)dash.Direction.Y * dash.Direction.Y);
                if (!IsFinite(dash.Direction) || directionLength <= 0d)
                {
                    throw new InvalidDataException("Dash direction must be finite and non-zero.");
                }

                dash.Direction = new Vector2(
                    (float)(dash.Direction.X / directionLength),
                    (float)(dash.Direction.Y / directionLength));
                dash.RemainingSeconds = dash.DurationSeconds;
                dash.CooldownRemaining = dash.CooldownSeconds;
                invulnerability.RemainingSeconds = dash.InvulnerabilitySeconds;
                AudioEvents?.Enqueue(SfxKey.MistDash);
                GameplayEvents?.Enqueue(
                    GameplayEventType.MistDash,
                    position.Value,
                    dash.Speed,
                    entity.Id);
            }
        }

        invulnerability.RemainingSeconds = MathF.Max(
            0f,
            invulnerability.RemainingSeconds - _elapsedSeconds);

        if (dash.RemainingSeconds <= 0f)
        {
            return;
        }

        var movementSeconds = Math.Min(_elapsedSeconds, dash.RemainingSeconds);
        var nextX = position.Value.X + (double)dash.Direction.X * dash.Speed * movementSeconds;
        var nextY = position.Value.Y + (double)dash.Direction.Y * dash.Speed * movementSeconds;
        if (Math.Abs(nextX) > float.MaxValue || Math.Abs(nextY) > float.MaxValue)
        {
            throw new InvalidDataException("Dash movement exceeds the supported world-coordinate range.");
        }

        position.Value = new Vector2((float)nextX, (float)nextY);
        dash.RemainingSeconds = MathF.Max(0f, dash.RemainingSeconds - _elapsedSeconds);
        _movementApplied |= movementSeconds > 0d;
    }

    private ArchWorld GetActiveWorld()
    {
        return _world ?? throw new InvalidOperationException("The dash query is not active.");
    }

    private static void ValidateState(
        Vector2 position,
        DashComponent dash,
        InvulnerabilityComponent invulnerability)
    {
        var directionLengthSquared =
            (double)dash.Direction.X * dash.Direction.X +
            (double)dash.Direction.Y * dash.Direction.Y;

        if (!IsFinite(position) ||
            !IsFinite(dash.Direction) ||
            !float.IsFinite(dash.Speed) ||
            !float.IsFinite(dash.DurationSeconds) ||
            !float.IsFinite(dash.CooldownSeconds) ||
            !float.IsFinite(dash.InvulnerabilitySeconds) ||
            !float.IsFinite(dash.RemainingSeconds) ||
            !float.IsFinite(dash.CooldownRemaining) ||
            !float.IsFinite(invulnerability.RemainingSeconds) ||
            dash.Speed <= 0f ||
            dash.DurationSeconds <= 0f ||
            dash.CooldownSeconds < 0f ||
            dash.InvulnerabilitySeconds < 0f ||
            dash.InvulnerabilitySeconds > dash.DurationSeconds ||
            dash.RemainingSeconds < 0f ||
            dash.RemainingSeconds > dash.DurationSeconds ||
            dash.CooldownRemaining < 0f ||
            invulnerability.RemainingSeconds < 0f ||
            (dash.RemainingSeconds > 0f && Math.Abs(directionLengthSquared - 1d) > 0.001d))
        {
            throw new InvalidDataException("Dash configuration and timers must be finite and within their configured bounds.");
        }
    }

    private static bool IsFinite(Vector2 value)
    {
        return float.IsFinite(value.X) && float.IsFinite(value.Y);
    }
}
