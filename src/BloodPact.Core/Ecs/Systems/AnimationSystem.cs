using System.Numerics;
using System.Threading;
using Arch.Core;
using BloodPact.Core.Ecs.Components;
using BloodPact.Core.Isometric;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ecs.Systems;

public sealed class AnimationSystem
{
    private static readonly Vector2 TileSize = new(64f, 32f);
    private const float MovementThresholdSquared = 0.0001f;
    private const float SectorRadians = MathF.PI / 4f;
    private const float HalfSectorRadians = SectorRadians / 2f;

    private readonly QueryDescription _animatedEntities =
        new QueryDescription().WithAll<VelocityComponent, AnimationComponent, AnimationClipComponent>();
    private readonly ForEach _updateAnimation;
    private ArchWorld? _world;
    private float _elapsedSeconds;
    private int _updateInProgress;

    public AnimationSystem()
    {
        _updateAnimation = UpdateAnimation;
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
            throw new InvalidOperationException("Animation system updates cannot overlap.");
        }

        _world = world;
        _elapsedSeconds = elapsedSeconds;

        try
        {
            world.Query(in _animatedEntities, _updateAnimation);
        }
        finally
        {
            _world = null;
            Volatile.Write(ref _updateInProgress, 0);
        }
    }

    private void UpdateAnimation(Entity entity)
    {
        var world = _world ?? throw new InvalidOperationException("The animation query is not active.");
        var velocity = world.Get<VelocityComponent>(entity).Value;
        ref var animation = ref world.Get<AnimationComponent>(entity);
        var clip = world.Get<AnimationClipComponent>(entity);

        if (!IsFinite(velocity))
        {
            throw new InvalidDataException("Animation velocity must be finite.");
        }

        ValidateClip(clip);

        var nextState = velocity.LengthSquared() > MovementThresholdSquared
            ? AnimationState.Walk
            : AnimationState.Idle;
        var nextDirection = nextState == AnimationState.Walk
            ? GetDirection(velocity)
            : animation.Direction;

        if (!Enum.IsDefined(nextDirection))
        {
            throw new InvalidDataException("Animation direction is not a valid eight-way direction.");
        }

        if (animation.State != nextState || animation.Direction != nextDirection)
        {
            animation.FrameIndex = 0;
            animation.FrameTimer = 0f;
        }

        animation.State = nextState;
        animation.Direction = nextDirection;

        var frameCount = nextState == AnimationState.Walk
            ? clip.WalkFrameCount
            : clip.IdleFrameCount;
        if (animation.FrameIndex < 0 || animation.FrameIndex >= frameCount ||
            !float.IsFinite(animation.FrameTimer) ||
            animation.FrameTimer < 0f ||
            animation.FrameTimer >= clip.FrameDuration)
        {
            throw new InvalidDataException("Animation frame state is outside the configured clip.");
        }

        var totalFrameTime = (double)animation.FrameTimer + _elapsedSeconds;
        var framesToAdvance = (int)(Math.Floor(totalFrameTime / clip.FrameDuration) % frameCount);
        animation.FrameIndex = (int)(((long)animation.FrameIndex + framesToAdvance) % frameCount);
        animation.FrameTimer = (float)(totalFrameTime % clip.FrameDuration);
    }

    private static Direction8 GetDirection(Vector2 worldVelocity)
    {
        var screenDirection = IsoMath.WorldToScreen(worldVelocity, TileSize);
        if (!IsFinite(screenDirection))
        {
            throw new InvalidDataException("Animation direction projection must be finite.");
        }

        var angle = MathF.Atan2(screenDirection.Y, screenDirection.X);
        var sector = (int)MathF.Floor((angle + HalfSectorRadians) / SectorRadians);
        return (Direction8)((sector % 8 + 8) % 8);
    }

    private static void ValidateClip(AnimationClipComponent clip)
    {
        if (clip.IdleFrameCount <= 0 ||
            clip.WalkFrameCount <= 0 ||
            !float.IsFinite(clip.FrameDuration) ||
            clip.FrameDuration <= 0f)
        {
            throw new InvalidDataException("Animation clips require positive frame counts and duration.");
        }
    }

    private static bool IsFinite(Vector2 value)
    {
        return float.IsFinite(value.X) && float.IsFinite(value.Y);
    }
}
