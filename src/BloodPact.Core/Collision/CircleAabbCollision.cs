using System.Numerics;

namespace BloodPact.Core.Collision;

public static class CircleAabbCollision
{
    private const float SeparationEpsilonSquared = 0.000000000001f;

    public static Vector2 ResolveMovement(
        Vector2 position,
        float radius,
        Vector2 displacement,
        IReadOnlyList<Aabb> obstacles)
    {
        ArgumentNullException.ThrowIfNull(obstacles);

        if (!float.IsFinite(radius) || radius <= 0f || radius > MathF.Sqrt(float.MaxValue))
        {
            throw new ArgumentOutOfRangeException(
                nameof(radius),
                radius,
                "Circle radius must be finite, positive, and within the supported numeric range.");
        }

        if (!IsFinite(position))
        {
            throw new ArgumentOutOfRangeException(nameof(position), "Position must be finite.");
        }

        if (!IsFinite(displacement))
        {
            throw new ArgumentOutOfRangeException(nameof(displacement), "Displacement must be finite.");
        }

        position = ResolvePenetrations(position, radius, obstacles);
        position.X = MoveAlongAxis(position, radius, displacement.X, obstacles, horizontal: true);
        position.Y = MoveAlongAxis(position, radius, displacement.Y, obstacles, horizontal: false);
        return position;
    }

    private static Vector2 ResolvePenetrations(Vector2 position, float radius, IReadOnlyList<Aabb> obstacles)
    {
        for (var iteration = 0; iteration < obstacles.Count; iteration++)
        {
            var changed = false;
            for (var index = 0; index < obstacles.Count; index++)
            {
                var obstacle = obstacles[index];
                var closestPoint = Vector2.Clamp(
                    position,
                    obstacle.Center - obstacle.HalfExtents,
                    obstacle.Center + obstacle.HalfExtents);
                var offset = position - closestPoint;
                var distanceSquared = offset.LengthSquared();

                if (distanceSquared >= radius * radius)
                {
                    continue;
                }

                if (distanceSquared > SeparationEpsilonSquared)
                {
                    var distance = MathF.Sqrt(distanceSquared);
                    position += offset * ((radius - distance) / distance);
                }
                else
                {
                    position = MoveOutOfAabb(position, radius, obstacle);
                }

                changed = true;
            }

            if (!changed)
            {
                break;
            }
        }

        return position;
    }

    private static Vector2 MoveOutOfAabb(Vector2 position, float radius, Aabb obstacle)
    {
        var left = obstacle.Center.X - obstacle.HalfExtents.X;
        var right = obstacle.Center.X + obstacle.HalfExtents.X;
        var top = obstacle.Center.Y - obstacle.HalfExtents.Y;
        var bottom = obstacle.Center.Y + obstacle.HalfExtents.Y;

        var moveLeft = position.X - (left - radius);
        var moveRight = (right + radius) - position.X;
        var moveUp = position.Y - (top - radius);
        var moveDown = (bottom + radius) - position.Y;
        var smallestMove = MathF.Min(MathF.Min(moveLeft, moveRight), MathF.Min(moveUp, moveDown));

        if (smallestMove == moveLeft)
        {
            position.X = left - radius;
        }
        else if (smallestMove == moveRight)
        {
            position.X = right + radius;
        }
        else if (smallestMove == moveUp)
        {
            position.Y = top - radius;
        }
        else
        {
            position.Y = bottom + radius;
        }

        return position;
    }

    private static float MoveAlongAxis(
        Vector2 position,
        float radius,
        float displacement,
        IReadOnlyList<Aabb> obstacles,
        bool horizontal)
    {
        if (displacement == 0f)
        {
            return horizontal ? position.X : position.Y;
        }

        var current = horizontal ? position.X : position.Y;
        var perpendicular = horizontal ? position.Y : position.X;
        var destination = current + displacement;
        if (!float.IsFinite(destination))
        {
            throw new ArgumentOutOfRangeException(nameof(displacement), "Movement would produce a non-finite position.");
        }

        for (var index = 0; index < obstacles.Count; index++)
        {
            var obstacle = obstacles[index];
            var near = horizontal
                ? obstacle.Center.Y - obstacle.HalfExtents.Y
                : obstacle.Center.X - obstacle.HalfExtents.X;
            var far = horizontal
                ? obstacle.Center.Y + obstacle.HalfExtents.Y
                : obstacle.Center.X + obstacle.HalfExtents.X;
            var perpendicularDistance = perpendicular < near
                ? near - perpendicular
                : perpendicular > far
                    ? perpendicular - far
                    : 0f;

            if (perpendicularDistance > radius)
            {
                continue;
            }

            var axisReach = MathF.Sqrt(radius * radius - perpendicularDistance * perpendicularDistance);
            var obstacleNear = horizontal
                ? obstacle.Center.X - obstacle.HalfExtents.X
                : obstacle.Center.Y - obstacle.HalfExtents.Y;
            var obstacleFar = horizontal
                ? obstacle.Center.X + obstacle.HalfExtents.X
                : obstacle.Center.Y + obstacle.HalfExtents.Y;
            var nearContact = obstacleNear - axisReach;
            var farContact = obstacleFar + axisReach;

            if (displacement > 0f && current <= nearContact && destination > nearContact)
            {
                destination = MathF.Min(destination, nearContact);
            }
            else if (displacement < 0f && current >= farContact && destination < farContact)
            {
                destination = MathF.Max(destination, farContact);
            }
        }

        return destination;
    }

    private static bool IsFinite(Vector2 value)
    {
        return float.IsFinite(value.X) && float.IsFinite(value.Y);
    }
}
