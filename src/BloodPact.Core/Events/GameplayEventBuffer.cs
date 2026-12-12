using System.Numerics;

namespace BloodPact.Core.Events;

/// <summary>
/// Fixed-capacity, allocation-free ring buffer of gameplay events.
/// </summary>
public sealed class GameplayEventBuffer
{
    public const int Capacity = 128;

    private readonly GameplayEvent[] _events = new GameplayEvent[Capacity];
    private int _head;
    private int _count;

    public int Count => _count;

    public bool IsEmpty => _count == 0;

    /// <summary>
    /// Adds an event. Returns <see langword="false"/> when the buffer is full;
    /// the oldest queued events are preserved so simulation never blocks.
    /// </summary>
    public bool Enqueue(in GameplayEvent gameplayEvent)
    {
        if (_count >= Capacity)
        {
            return false;
        }

        _events[(_head + _count) % Capacity] = gameplayEvent;
        _count++;
        return true;
    }

    public bool Enqueue(
        GameplayEventType type,
        Vector2 worldPosition,
        float magnitude,
        int entityId)
    {
        return Enqueue(new GameplayEvent(type, worldPosition, magnitude, entityId));
    }

    public bool TryDequeue(out GameplayEvent gameplayEvent)
    {
        if (_count == 0)
        {
            gameplayEvent = default;
            return false;
        }

        gameplayEvent = _events[_head];
        _events[_head] = default;
        _head = (_head + 1) % Capacity;
        _count--;
        return true;
    }

    public bool TryDequeue(
        out GameplayEventType type,
        out Vector2 worldPosition,
        out float magnitude,
        out int entityId)
    {
        if (!TryDequeue(out var gameplayEvent))
        {
            type = default;
            worldPosition = default;
            magnitude = 0f;
            entityId = 0;
            return false;
        }

        type = gameplayEvent.Type;
        worldPosition = gameplayEvent.WorldPosition;
        magnitude = gameplayEvent.Magnitude;
        entityId = gameplayEvent.EntityId;
        return true;
    }

    public void Clear()
    {
        Array.Clear(_events);
        _head = 0;
        _count = 0;
    }
}
