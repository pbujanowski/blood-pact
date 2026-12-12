using System.Numerics;
using System.Threading;
using Arch.Core;
using BloodPact.Core.Ecs.Components;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ecs.Systems;

/// <summary>
/// Resolves nocturnal shadow stealth for the player: standing outside every
/// active light radius conceals the player, reducing enemy aggro detection and
/// boosting the opening strike. Logic only reads cached queries and pre-allocated
/// storage so an update never allocates.
/// </summary>
public sealed class ShadowStealthSystem
{
    public const float ShadowDamageMultiplier = 1.35f;
    public const float ShadowAggroRadiusMultiplier = 0.65f;
    public const float LitDamageMultiplier = 1f;
    public const float LitAggroRadiusMultiplier = 1f;

    private readonly QueryDescription _lightQuery =
        new QueryDescription().WithAll<PositionComponent, LightSourceComponent>();
    private readonly QueryDescription _stealthQuery =
        new QueryDescription().WithAll<PositionComponent, FactionComponent, ShadowStealthComponent>();
    private readonly List<LightSample> _lights = new();
    private readonly ForEach _collectLight;
    private readonly ForEach _applyStealth;
    private ArchWorld? _world;
    private int _updateInProgress;

    public ShadowStealthSystem()
    {
        _collectLight = CollectLight;
        _applyStealth = ApplyStealth;
    }

    public int ActiveLightCount => _lights.Count;

    public void Update(ArchWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);

        if (Interlocked.CompareExchange(ref _updateInProgress, 1, 0) != 0)
        {
            throw new InvalidOperationException("Shadow stealth system updates cannot overlap.");
        }

        _world = world;

        try
        {
            _lights.Clear();
            world.Query(in _lightQuery, _collectLight);
            world.Query(in _stealthQuery, _applyStealth);
        }
        finally
        {
            _world = null;
            Volatile.Write(ref _updateInProgress, 0);
        }
    }

    private void CollectLight(Entity entity)
    {
        var world = GetActiveWorld();
        var position = world.Get<PositionComponent>(entity).Value;
        var light = world.Get<LightSourceComponent>(entity);

        if (!IsFinite(position) ||
            !float.IsFinite(light.Radius) ||
            !float.IsFinite(light.Intensity) ||
            light.Radius < 0f ||
            light.Intensity < 0f)
        {
            throw new InvalidDataException("Light source position, radius, and intensity must be finite and non-negative.");
        }

        if (!light.IsActive || light.Radius <= 0f)
        {
            return;
        }

        _lights.Add(new LightSample(position, light.Radius));
    }

    private void ApplyStealth(Entity entity)
    {
        var world = GetActiveWorld();
        if (world.Get<FactionComponent>(entity).Value != Faction.Player)
        {
            return;
        }

        var position = world.Get<PositionComponent>(entity).Value;
        if (!IsFinite(position))
        {
            throw new InvalidDataException("Player position must be finite.");
        }

        var isLit = false;
        foreach (var light in _lights)
        {
            var dx = (double)position.X - light.Position.X;
            var dy = (double)position.Y - light.Position.Y;
            var radius = (double)light.Radius;
            if (dx * dx + dy * dy <= radius * radius)
            {
                isLit = true;
                break;
            }
        }

        ref var stealth = ref world.Get<ShadowStealthComponent>(entity);
        stealth.IsInShadows = !isLit;
        stealth.StealthDamageMultiplier = isLit ? LitDamageMultiplier : ShadowDamageMultiplier;
        stealth.AggroRadiusMultiplier = isLit ? LitAggroRadiusMultiplier : ShadowAggroRadiusMultiplier;
    }

    private ArchWorld GetActiveWorld()
    {
        return _world ?? throw new InvalidOperationException("The shadow stealth query is not active.");
    }

    private static bool IsFinite(Vector2 value)
    {
        return float.IsFinite(value.X) && float.IsFinite(value.Y);
    }

    private readonly record struct LightSample(Vector2 Position, float Radius);
}
