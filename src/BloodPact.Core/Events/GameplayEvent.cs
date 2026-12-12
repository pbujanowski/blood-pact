using System.Numerics;

namespace BloodPact.Core.Events;

/// <summary>
/// A single gameplay event with a world position and a damage, heal, or
/// progression magnitude.
/// </summary>
public readonly struct GameplayEvent
{
    public GameplayEvent(
        GameplayEventType type,
        Vector2 worldPosition,
        float magnitude,
        int entityId)
    {
        Type = type;
        WorldPosition = worldPosition;
        Magnitude = magnitude;
        EntityId = entityId;
    }

    public GameplayEventType Type { get; }

    public Vector2 WorldPosition { get; }

    public float Magnitude { get; }

    public int EntityId { get; }
}
