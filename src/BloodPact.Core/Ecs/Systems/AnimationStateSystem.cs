using System.Numerics;
using System.Threading;
using Arch.Core;
using BloodPact.Core.Ecs.Components;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ecs.Systems;

/// <summary>
/// Selects the active animation state from combat, dash, feed and movement state.
/// Priority: hurt, mist dash, melee attack, feed bite, then walk/idle.
/// </summary>
public sealed class AnimationStateSystem
{
    private const float MovementThresholdSquared = 0.0001f;
    private const float SectorRadians = MathF.PI / 4f;
    private const float HalfSectorRadians = SectorRadians / 2f;

    private readonly QueryDescription _animatedEntities =
        new QueryDescription().WithAll<AnimationComponent>();
    private readonly ForEach _updateAnimationState;
    private ArchWorld? _world;
    private int _updateInProgress;

    public AnimationStateSystem()
    {
        _updateAnimationState = UpdateAnimationState;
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
            throw new InvalidOperationException("Animation state system updates cannot overlap.");
        }

        _world = world;

        try
        {
            world.Query(in _animatedEntities, _updateAnimationState);
        }
        finally
        {
            _world = null;
            Volatile.Write(ref _updateInProgress, 0);
        }
    }

    private void UpdateAnimationState(Entity entity)
    {
        var world = _world ?? throw new InvalidOperationException("The animation state query is not active.");
        ref var animation = ref world.Get<AnimationComponent>(entity);

        if (!Enum.IsDefined(animation.Direction))
        {
            throw new InvalidDataException("Animation direction is not a valid eight-way direction.");
        }

        var nextState = AnimationState.Idle;
        var progress = 0f;
        var direction = animation.Direction;
        var resolved = false;

        if (world.Has<StaggerComponent>(entity))
        {
            var stagger = world.Get<StaggerComponent>(entity);
            ValidateTimers(stagger.DurationSeconds, stagger.RemainingSeconds);
            if (stagger.RemainingSeconds > 0f)
            {
                nextState = AnimationState.Hurt;
                progress = GetProgress(stagger.RemainingSeconds, stagger.DurationSeconds);
                resolved = true;
            }
        }

        if (!resolved && world.Has<PendingDamageComponent>(entity) &&
            world.Get<PendingDamageComponent>(entity).Amount > 0f)
        {
            nextState = AnimationState.Hurt;
            progress = 1f;
            resolved = true;
        }

        if (!resolved && world.Has<DashComponent>(entity))
        {
            var dash = world.Get<DashComponent>(entity);
            ValidateTimers(dash.DurationSeconds, dash.RemainingSeconds);
            if (dash.RemainingSeconds > 0f)
            {
                nextState = AnimationState.MistDash;
                progress = GetProgress(dash.RemainingSeconds, dash.DurationSeconds);
                direction = GetDirection(dash.Direction, direction, "Dash direction must be finite and non-zero.");
                resolved = true;
            }
        }

        if (!resolved && world.Has<MeleeAttackComponent>(entity))
        {
            var attack = world.Get<MeleeAttackComponent>(entity);
            switch (attack.Phase)
            {
                case MeleeAttackPhase.Windup:
                    nextState = AnimationState.AttackWindup;
                    progress = GetProgress(attack.PhaseRemainingSeconds, attack.WindupSeconds);
                    direction = GetDirection(attack.ActiveDirection, direction, "Melee attack direction must be finite and non-zero.");
                    resolved = true;
                    break;
                case MeleeAttackPhase.Active:
                    nextState = AnimationState.AttackStrike;
                    progress = GetProgress(attack.PhaseRemainingSeconds, attack.ActiveSeconds);
                    direction = GetDirection(attack.ActiveDirection, direction, "Melee attack direction must be finite and non-zero.");
                    resolved = true;
                    break;
                case MeleeAttackPhase.Recovery:
                    nextState = AnimationState.AttackRecovery;
                    progress = GetProgress(attack.PhaseRemainingSeconds, attack.RecoverySeconds);
                    direction = GetDirection(attack.ActiveDirection, direction, "Melee attack direction must be finite and non-zero.");
                    resolved = true;
                    break;
                case MeleeAttackPhase.Idle:
                    break;
                default:
                    throw new InvalidDataException("Melee attack phase is invalid.");
            }
        }

        if (!resolved && world.Has<FeedComponent>(entity))
        {
            var feed = world.Get<FeedComponent>(entity);
            ValidateTimers(feed.RecoverySeconds, feed.RecoveryRemainingSeconds);
            if (feed.RecoveryRemainingSeconds > 0f)
            {
                nextState = AnimationState.FeedBite;
                progress = GetProgress(feed.RecoveryRemainingSeconds, feed.RecoverySeconds);
                resolved = true;
            }
        }

        if (!resolved)
        {
            var velocity = world.Has<VelocityComponent>(entity)
                ? world.Get<VelocityComponent>(entity).Value
                : Vector2.Zero;
            if (!IsFinite(velocity))
            {
                throw new InvalidDataException("Animation velocity must be finite.");
            }

            var walking = velocity.LengthSquared() > MovementThresholdSquared;
            nextState = walking ? AnimationState.Walk : AnimationState.Idle;
            if (walking)
            {
                direction = GetDirection(velocity, direction, "Animation velocity must be finite and non-zero.");
            }

            progress = GetLocomotionProgress(world, entity, nextState);
        }

        progress = Math.Clamp(float.IsFinite(progress) ? progress : 0f, 0f, 1f);
        var frameCount = AnimationStateLayout.GetFrameCount(nextState);
        var frameIndex = Math.Clamp((int)MathF.Floor(progress * frameCount), 0, frameCount - 1);

        if (animation.State != nextState || animation.Direction != direction)
        {
            animation.FrameTimer = 0f;
            animation.FrameIndex = 0;
        }

        animation.State = nextState;
        animation.Direction = direction;
        animation.FrameProgress = progress;

        if (nextState is not (AnimationState.Idle or AnimationState.Walk))
        {
            animation.FrameIndex = frameIndex;
        }
    }

    private static float GetProgress(float remainingSeconds, float durationSeconds)
    {
        if (!float.IsFinite(remainingSeconds) || remainingSeconds < 0f)
        {
            throw new InvalidDataException("Animation timer must be finite and non-negative.");
        }

        if (!float.IsFinite(durationSeconds) || durationSeconds <= 0f)
        {
            return 1f;
        }

        return Math.Clamp(1f - remainingSeconds / durationSeconds, 0f, 1f);
    }

    private static void ValidateTimers(float durationSeconds, float remainingSeconds)
    {
        if (!float.IsFinite(durationSeconds) ||
            !float.IsFinite(remainingSeconds) ||
            durationSeconds < 0f ||
            remainingSeconds < 0f)
        {
            throw new InvalidDataException("Animation timers must be finite and non-negative.");
        }
    }

    private static float GetLocomotionProgress(ArchWorld world, Entity entity, AnimationState state)
    {
        if (!world.Has<AnimationClipComponent>(entity))
        {
            return 0f;
        }

        var clip = world.Get<AnimationClipComponent>(entity);
        var frameCount = state == AnimationState.Walk ? clip.WalkFrameCount : clip.IdleFrameCount;
        if (frameCount <= 0 || !float.IsFinite(clip.FrameDuration) || clip.FrameDuration <= 0f)
        {
            return 0f;
        }

        var animation = world.Get<AnimationComponent>(entity);
        if (!float.IsFinite(animation.FrameTimer) || animation.FrameTimer < 0f)
        {
            return 0f;
        }

        var frameIndex = Math.Clamp(animation.FrameIndex, 0, frameCount - 1);
        var progress = (frameIndex + animation.FrameTimer / clip.FrameDuration) / frameCount;
        return Math.Clamp(progress, 0f, 1f);
    }

    private static Direction8 GetDirection(Vector2 vector, Direction8 fallback, string errorMessage)
    {
        if (!IsFinite(vector))
        {
            throw new InvalidDataException(errorMessage);
        }

        if (vector.LengthSquared() <= float.Epsilon)
        {
            return fallback;
        }

        var angle = MathF.Atan2(vector.Y, vector.X);
        var sector = (int)MathF.Floor((angle + HalfSectorRadians) / SectorRadians);
        return (Direction8)((sector % 8 + 8) % 8);
    }

    private static bool IsFinite(Vector2 value)
    {
        return float.IsFinite(value.X) && float.IsFinite(value.Y);
    }
}
