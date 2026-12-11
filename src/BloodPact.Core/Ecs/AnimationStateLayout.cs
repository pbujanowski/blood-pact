using BloodPact.Core.Ecs.Components;

namespace BloodPact.Core.Ecs;

/// <summary>
/// Shared spritesheet layout for every animation state. One spritesheet row holds
/// all states for a single facing direction: idle, walk, then the one-shot combat,
/// dash, feed and hurt clips.
/// </summary>
public static class AnimationStateLayout
{
    public const int IdleFrameCount = 2;
    public const int WalkFrameCount = 4;
    public const int AttackWindupFrameCount = 2;
    public const int AttackStrikeFrameCount = 2;
    public const int AttackRecoveryFrameCount = 2;
    public const int MistDashFrameCount = 3;
    public const int FeedBiteFrameCount = 2;
    public const int HurtFrameCount = 1;

    public const int IdleColumn = 0;
    public const int WalkColumn = IdleColumn + IdleFrameCount;
    public const int AttackWindupColumn = WalkColumn + WalkFrameCount;
    public const int AttackStrikeColumn = AttackWindupColumn + AttackWindupFrameCount;
    public const int AttackRecoveryColumn = AttackStrikeColumn + AttackStrikeFrameCount;
    public const int MistDashColumn = AttackRecoveryColumn + AttackRecoveryFrameCount;
    public const int FeedBiteColumn = MistDashColumn + MistDashFrameCount;
    public const int HurtColumn = FeedBiteColumn + FeedBiteFrameCount;

    public const int ColumnCount = HurtColumn + HurtFrameCount;

    private static readonly AnimationState[] SheetStates =
    [
        AnimationState.Idle,
        AnimationState.Walk,
        AnimationState.AttackWindup,
        AnimationState.AttackStrike,
        AnimationState.AttackRecovery,
        AnimationState.MistDash,
        AnimationState.FeedBite,
        AnimationState.Hurt
    ];

    public static int GetFrameCount(AnimationState state)
    {
        return state switch
        {
            AnimationState.Idle => IdleFrameCount,
            AnimationState.Walk => WalkFrameCount,
            AnimationState.AttackWindup => AttackWindupFrameCount,
            AnimationState.AttackStrike => AttackStrikeFrameCount,
            AnimationState.AttackRecovery => AttackRecoveryFrameCount,
            AnimationState.MistDash => MistDashFrameCount,
            AnimationState.FeedBite => FeedBiteFrameCount,
            AnimationState.Hurt => HurtFrameCount,
            _ => throw new ArgumentOutOfRangeException(nameof(state), state, "Animation state is invalid.")
        };
    }

    public static int GetFirstColumn(AnimationState state)
    {
        return state switch
        {
            AnimationState.Idle => IdleColumn,
            AnimationState.Walk => WalkColumn,
            AnimationState.AttackWindup => AttackWindupColumn,
            AnimationState.AttackStrike => AttackStrikeColumn,
            AnimationState.AttackRecovery => AttackRecoveryColumn,
            AnimationState.MistDash => MistDashColumn,
            AnimationState.FeedBite => FeedBiteColumn,
            AnimationState.Hurt => HurtColumn,
            _ => throw new ArgumentOutOfRangeException(nameof(state), state, "Animation state is invalid.")
        };
    }

    public static int GetColumn(AnimationState state, int frameIndex)
    {
        var frameCount = GetFrameCount(state);
        return GetFirstColumn(state) + Math.Clamp(frameIndex, 0, frameCount - 1);
    }

    public static AnimationState GetStateAtColumn(int column)
    {
        var clamped = Math.Clamp(column, 0, ColumnCount - 1);
        foreach (var state in SheetStates)
        {
            var first = GetFirstColumn(state);
            if (clamped < first + GetFrameCount(state))
            {
                return state;
            }
        }

        return AnimationState.Idle;
    }

    public static int GetFrameIndexAtColumn(int column)
    {
        var state = GetStateAtColumn(column);
        return Math.Clamp(column, 0, ColumnCount - 1) - GetFirstColumn(state);
    }
}
