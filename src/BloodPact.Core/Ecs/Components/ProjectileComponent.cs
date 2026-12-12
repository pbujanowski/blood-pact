using System.Numerics;
using Arch.Core;

namespace BloodPact.Core.Ecs.Components;

/// <summary>
/// A travelling damage source owned by <see cref="Owner"/>. Faction is stored
/// as a raw integer so the component stays free of behavioural logic.
/// </summary>
public struct ProjectileComponent
{
    public Vector2 Direction;
    public float Speed;
    public float RemainingLifetime;
    public float Damage;
    public float LifeStealFraction;
    public int OwnerFaction;
    public int PierceRemaining;
    public Entity Owner;
}
