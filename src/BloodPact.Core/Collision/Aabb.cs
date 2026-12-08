using System.Numerics;

namespace BloodPact.Core.Collision;

public readonly record struct Aabb(Vector2 Center, Vector2 HalfExtents);
