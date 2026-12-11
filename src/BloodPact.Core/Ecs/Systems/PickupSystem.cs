using System.Numerics;
using System.Threading;
using Arch.Core;
using BloodPact.Core.Audio;
using BloodPact.Core.Ecs.Components;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ecs.Systems;

/// <summary>
/// Applies consumable effects when the player touches a world pickup.
/// Blood vials restore <see cref="BloodVialRestore"/> Blood Pool (clamped to the maximum)
/// and emit <see cref="SfxKey.FeedBite"/>.
/// </summary>
public sealed class PickupSystem
{
    public const float BloodVialRestore = 25f;

    private const float PickupRadius = 1.2f;
    private const string BloodVialItemId = "blood_vial";
    private const string PrefixedBloodVialItemId = "item_blood_vial";

    private readonly QueryDescription _pickupQuery =
        new QueryDescription().WithAll<PositionComponent, QuestItemPickupComponent>();
    private readonly ForEach _processPickup;
    private ArchWorld? _world;
    private Entity _player;
    private bool _hasPlayer;
    private Vector2 _playerPosition;
    private int _updateInProgress;

    public PickupSystem()
    {
        _processPickup = ProcessPickup;
    }

    public AudioEventBuffer? AudioEvents { get; set; }

    public void Update(ArchWorld world, Entity player)
    {
        ArgumentNullException.ThrowIfNull(world);

        if (Interlocked.CompareExchange(ref _updateInProgress, 1, 0) != 0)
        {
            throw new InvalidOperationException("Pickup system updates cannot overlap.");
        }

        _world = world;
        _player = player;
        _hasPlayer = world.IsAlive(player) &&
            world.Has<PositionComponent>(player) &&
            world.Has<BloodPoolComponent>(player);

        var playerPosition = Vector2.Zero;
        if (_hasPlayer)
        {
            playerPosition = world.Get<PositionComponent>(player).Value;
            if (!IsFinite(playerPosition))
            {
                throw new InvalidDataException("Player position must be finite.");
            }
        }

        _playerPosition = playerPosition;

        try
        {
            world.Query(in _pickupQuery, _processPickup);
        }
        finally
        {
            _world = null;
            Volatile.Write(ref _updateInProgress, 0);
        }
    }

    private void ProcessPickup(Entity entity)
    {
        if (!_hasPlayer)
        {
            return;
        }

        var world = GetActiveWorld();
        ref var pickup = ref world.Get<QuestItemPickupComponent>(entity);
        if (pickup.Collected || !IsBloodVial(pickup.ItemId))
        {
            return;
        }

        var pickupPosition = world.Get<PositionComponent>(entity).Value;
        if (!IsFinite(pickupPosition))
        {
            throw new InvalidDataException("Pickup position must be finite.");
        }

        var dx = (double)pickupPosition.X - _playerPosition.X;
        var dy = (double)pickupPosition.Y - _playerPosition.Y;
        if (dx * dx + dy * dy > (double)PickupRadius * PickupRadius)
        {
            return;
        }

        ref var bloodPool = ref world.Get<BloodPoolComponent>(_player);
        if (!float.IsFinite(bloodPool.Current) ||
            !float.IsFinite(bloodPool.Max) ||
            !float.IsFinite(bloodPool.DecayRate) ||
            bloodPool.Max <= 0f ||
            bloodPool.DecayRate < 0f ||
            bloodPool.Current < 0f ||
            bloodPool.Current > bloodPool.Max)
        {
            throw new InvalidDataException("Blood pool values must be finite and within their configured bounds.");
        }

        bloodPool.Current = MathF.Min(bloodPool.Max, bloodPool.Current + BloodVialRestore);
        pickup.Collected = true;
        AudioEvents?.Enqueue(SfxKey.FeedBite);
    }

    private static bool IsBloodVial(string? itemId)
    {
        return string.Equals(itemId, BloodVialItemId, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(itemId, PrefixedBloodVialItemId, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsFinite(Vector2 value)
    {
        return float.IsFinite(value.X) && float.IsFinite(value.Y);
    }

    private ArchWorld GetActiveWorld()
    {
        return _world ?? throw new InvalidOperationException("The pickup query is not active.");
    }
}
