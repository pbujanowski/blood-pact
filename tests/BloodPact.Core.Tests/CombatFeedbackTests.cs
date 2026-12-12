using System.Numerics;
using BloodPact.Client.Rendering;
using BloodPact.Core.Events;

namespace BloodPact.Core.Tests;

public sealed class CombatFeedbackTests
{
    [Fact]
    public void CameraFeedbackController_MeleeHit_StartsShortHitstop()
    {
        var controller = new CameraFeedbackController();

        controller.Accept(new GameplayEvent(GameplayEventType.MeleeHit, new Vector2(4f, 4f), 12f, 1));

        Assert.True(controller.IsSimulationFrozen);
        AssertInRange(CameraFeedbackController.MeleeHitstopSeconds, controller.HitstopRemaining);
    }

    [Fact]
    public void CameraFeedbackController_FeedExecuted_StartsLongerHitstopAndTrauma()
    {
        var controller = new CameraFeedbackController();

        controller.Accept(new GameplayEvent(GameplayEventType.FeedExecuted, new Vector2(4f, 4f), 20f, 1));

        AssertInRange(CameraFeedbackController.FeedHitstopSeconds, controller.HitstopRemaining);
        Assert.True(controller.Trauma > 0f);
    }

    [Fact]
    public void CameraFeedbackController_Consume_DrainsBuffer()
    {
        var buffer = new GameplayEventBuffer();
        buffer.Enqueue(GameplayEventType.MeleeHit, Vector2.Zero, 5f, 1);
        buffer.Enqueue(GameplayEventType.MeleeHit, Vector2.One, 5f, 2);
        var controller = new CameraFeedbackController();

        controller.Consume(buffer);

        Assert.True(buffer.IsEmpty);
        Assert.True(controller.Trauma > 0f);
    }

    [Fact]
    public void CameraFeedbackController_UpdatePastHitstop_UnfreezesSimulation()
    {
        var controller = new CameraFeedbackController();
        controller.Accept(new GameplayEvent(GameplayEventType.MeleeHit, Vector2.One, 5f, 1));

        controller.Update(CameraFeedbackController.MeleeHitstopSeconds + 0.001f);

        Assert.False(controller.IsSimulationFrozen);
        AssertInRange(0f, controller.HitstopRemaining);
    }

    [Fact]
    public void CameraFeedbackController_BeastHowl_RumblesWithoutHitstop()
    {
        var controller = new CameraFeedbackController();

        controller.Accept(new GameplayEvent(GameplayEventType.BeastHowl, Vector2.Zero, 0f, 1));
        controller.Update(0.01f);

        Assert.False(controller.IsSimulationFrozen);
        Assert.NotEqual(Vector2.Zero, controller.ScreenOffset);
    }

    [Fact]
    public void CameraFeedbackController_SameEventSequence_ProducesDeterministicOffset()
    {
        var first = new CameraFeedbackController();
        var second = new CameraFeedbackController();
        var gameplayEvent = new GameplayEvent(GameplayEventType.FeedExecuted, new Vector2(3f, 7f), 9f, 1);

        first.SetFocus(Vector2.Zero);
        second.SetFocus(Vector2.Zero);
        first.Accept(in gameplayEvent);
        second.Accept(in gameplayEvent);
        first.Update(0.02f);
        second.Update(0.02f);

        Assert.Equal(first.ScreenOffset, second.ScreenOffset);
    }

    [Fact]
    public void CameraFeedbackController_Reset_ClearsFeedbackState()
    {
        var controller = new CameraFeedbackController();
        controller.Accept(new GameplayEvent(GameplayEventType.FeedExecuted, Vector2.One, 5f, 1));
        controller.Update(0.01f);

        controller.Reset();

        Assert.False(controller.IsSimulationFrozen);
        AssertInRange(0f, controller.Trauma);
        Assert.Equal(Vector2.Zero, controller.ScreenOffset);
    }

    private static void AssertInRange(float expected, float actual)
    {
        Assert.True(MathF.Abs(expected - actual) < 0.001f, $"Expected {expected}, got {actual}.");
    }
}
