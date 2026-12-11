using System.Threading;
using Arch.Core;
using BloodPact.Core.Ecs.Components;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ecs.Systems;

public sealed class MoonCycleSystem
{
    private const int PhaseCount = 4;

    private static readonly MoonPhaseModifiers NeutralModifiers = new(1f, 1f, 1f, 1f, 1f, 1f);
    private static readonly MoonPhaseModifiers NewMoonModifiers = new(0.9f, 0.95f, 0.85f, 1f, 1f, 1f);
    private static readonly MoonPhaseModifiers WaxingModifiers = new(1f, 1f, 1f, 1.1f, 1.1f, 1.1f);
    private static readonly MoonPhaseModifiers BloodMoonModifiers = new(1.35f, 1.2f, 1.35f, 1.5f, 1.5f, 1.5f);
    private static readonly MoonPhaseModifiers WaningModifiers = new(1.05f, 1f, 1f, 1.15f, 1.15f, 1.1f);

    private readonly QueryDescription _moonQuery =
        new QueryDescription().WithAll<MoonCycleComponent>();
    private readonly ForEach _advanceMoon;
    private ArchWorld? _world;
    private float _elapsedSeconds;
    private int _updateInProgress;

    public bool HasActivePhase { get; private set; }

    public MoonPhase LastPhase { get; private set; }

    public MoonCycleSystem()
    {
        _advanceMoon = AdvanceMoon;
    }

    public static MoonPhaseModifiers GetModifiers(MoonPhase phase)
    {
        return phase switch
        {
            MoonPhase.NewMoon => NewMoonModifiers,
            MoonPhase.Waxing => WaxingModifiers,
            MoonPhase.BloodMoon => BloodMoonModifiers,
            MoonPhase.Waning => WaningModifiers,
            _ => throw new InvalidDataException("Moon phase is invalid.")
        };
    }

    public static bool TryGetActivePhase(ArchWorld world, out MoonPhase phase)
    {
        ArgumentNullException.ThrowIfNull(world);

        var found = false;
        var activePhase = MoonPhase.NewMoon;
        var query = new QueryDescription().WithAll<MoonCycleComponent>();
        world.Query(in query, (ref MoonCycleComponent cycle) =>
        {
            if (found)
            {
                return;
            }

            ValidateCycle(cycle);
            activePhase = cycle.Phase;
            found = true;
        });

        phase = activePhase;
        return found;
    }

    public static MoonPhaseModifiers GetActiveModifiers(ArchWorld world)
    {
        return TryGetActivePhase(world, out var phase)
            ? GetModifiers(phase)
            : NeutralModifiers;
    }

    public void Update(ArchWorld world, float elapsedSeconds)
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
            throw new InvalidOperationException("Moon cycle system updates cannot overlap.");
        }

        _world = world;
        _elapsedSeconds = elapsedSeconds;

        try
        {
            world.Query(in _moonQuery, _advanceMoon);
        }
        finally
        {
            _world = null;
            Volatile.Write(ref _updateInProgress, 0);
        }
    }

    private void AdvanceMoon(Entity entity)
    {
        var world = _world ?? throw new InvalidOperationException("The moon cycle query is not active.");
        ref var cycle = ref world.Get<MoonCycleComponent>(entity);
        ValidateCycle(cycle);

        var totalElapsed = (double)cycle.ElapsedInPhaseSeconds + _elapsedSeconds;
        var duration = (double)cycle.PhaseDurationSeconds;
        var phasesAdvanced = (long)Math.Floor(totalElapsed / duration);
        if (phasesAdvanced > 0)
        {
            cycle.Phase = (MoonPhase)(((long)cycle.Phase + phasesAdvanced) % PhaseCount);
        }

        cycle.ElapsedInPhaseSeconds = (float)(totalElapsed % duration);
        LastPhase = cycle.Phase;
        HasActivePhase = true;
    }

    private static void ValidateCycle(MoonCycleComponent cycle)
    {
        if (!Enum.IsDefined(cycle.Phase) ||
            !float.IsFinite(cycle.PhaseDurationSeconds) ||
            !float.IsFinite(cycle.ElapsedInPhaseSeconds) ||
            cycle.PhaseDurationSeconds <= 0f ||
            cycle.ElapsedInPhaseSeconds < 0f ||
            cycle.ElapsedInPhaseSeconds >= cycle.PhaseDurationSeconds)
        {
            throw new InvalidDataException("Moon cycle phase, duration, and elapsed time must be finite and within bounds.");
        }
    }
}
