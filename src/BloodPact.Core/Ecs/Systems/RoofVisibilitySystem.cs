using Arch.Core;
using BloodPact.Core.Ecs.Components;
using ArchWorld = Arch.Core.World;
using NumericsVector2 = System.Numerics.Vector2;

namespace BloodPact.Core.Ecs.Systems;

/// <summary>
/// Fades building roofs out when the player enters or approaches a roof zone and
/// restores them when the player leaves. The update path allocates nothing and
/// guards against overlapping <see cref="Update"/> calls.
/// </summary>
public sealed class RoofVisibilitySystem
{
    public const float RevealAlpha = 0.08f;
    public const float OpaqueAlpha = 1f;
    private const float DefaultRevealMargin = 1.25f;
    private const float FadeSharpness = 7f;

    private readonly QueryDescription _query =
        new QueryDescription().WithAll<BuildingRoofZoneComponent>();
    private readonly ForEachWithEntity<BuildingRoofZoneComponent> _updateZone;

    private NumericsVector2 _playerPosition;
    private float _deltaSeconds;
    private bool _isUpdating;

    public RoofVisibilitySystem()
    {
        _updateZone = UpdateZone;
    }

    public void Update(ArchWorld world, NumericsVector2 playerPosition, float elapsedSeconds)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!float.IsFinite(elapsedSeconds) || elapsedSeconds < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(elapsedSeconds));
        }

        if (!float.IsFinite(playerPosition.X) || !float.IsFinite(playerPosition.Y))
        {
            throw new ArgumentOutOfRangeException(nameof(playerPosition));
        }

        if (_isUpdating)
        {
            return;
        }

        _isUpdating = true;
        _playerPosition = playerPosition;
        _deltaSeconds = elapsedSeconds;
        try
        {
            world.Query(in _query, _updateZone);
        }
        finally
        {
            _isUpdating = false;
        }
    }

    private void UpdateZone(Entity entity, ref BuildingRoofZoneComponent zone)
    {
        if (!zone.Initialized)
        {
            zone.Initialized = true;
            zone.CurrentAlpha = OpaqueAlpha;
            zone.RevealMargin = DefaultRevealMargin;
        }

        if (!float.IsFinite(zone.RevealMargin) || zone.RevealMargin < 0f)
        {
            zone.RevealMargin = DefaultRevealMargin;
        }

        var margin = zone.RevealMargin;
        var inside = _playerPosition.X >= zone.MinX - margin &&
                     _playerPosition.X <= zone.MaxX + margin &&
                     _playerPosition.Y >= zone.MinY - margin &&
                     _playerPosition.Y <= zone.MaxY + margin;

        zone.TargetAlpha = inside ? RevealAlpha : OpaqueAlpha;
        if (_deltaSeconds <= 0f)
        {
            return;
        }

        var blend = 1f - MathF.Exp(-FadeSharpness * _deltaSeconds);
        var next = zone.CurrentAlpha + (zone.TargetAlpha - zone.CurrentAlpha) * blend;
        zone.CurrentAlpha = Math.Clamp(next, RevealAlpha, OpaqueAlpha);
    }
}
