using BloodPact.Core.Audio;
using BloodPact.Core.Ecs.Components;

namespace BloodPact.Core.Tests;

public sealed class AudioPitchAndIdentityTests
{
    [Fact]
    public void BaseOffset_FemaleGender_ReturnsPositiveOffset()
    {
        Assert.Equal(VocalPitch.FemaleOffset, VocalPitch.BaseOffset(CharacterGender.Female));
    }

    [Fact]
    public void BaseOffset_MaleGender_ReturnsNegativeOffset()
    {
        Assert.Equal(VocalPitch.MaleOffset, VocalPitch.BaseOffset(CharacterGender.Male));
    }

    [Fact]
    public void Compute_FemaleGender_StaysWithinJitterBoundsOfBaseOffset()
    {
        for (uint seed = 0; seed < 64; seed++)
        {
            var offset = VocalPitch.Compute(CharacterGender.Female, seed);
            Assert.InRange(offset,
                VocalPitch.FemaleOffset - VocalPitch.JitterRange,
                VocalPitch.FemaleOffset + VocalPitch.JitterRange);
        }
    }

    [Fact]
    public void Compute_MaleGender_StaysWithinJitterBoundsOfBaseOffset()
    {
        for (uint seed = 0; seed < 64; seed++)
        {
            var offset = VocalPitch.Compute(CharacterGender.Male, seed);
            Assert.InRange(offset,
                VocalPitch.MaleOffset - VocalPitch.JitterRange,
                VocalPitch.MaleOffset + VocalPitch.JitterRange);
        }
    }

    [Fact]
    public void Compute_SameSeed_IsDeterministic()
    {
        var first = VocalPitch.Compute(CharacterGender.Female, 42u);
        var second = VocalPitch.Compute(CharacterGender.Female, 42u);

        Assert.Equal(first, second);
    }

    [Fact]
    public void Compute_RepeatedBarks_ProduceOrganicVariation()
    {
        var distinct = new HashSet<float>();
        for (uint seed = 0; seed < 16; seed++)
        {
            distinct.Add(VocalPitch.Compute(CharacterGender.Male, seed));
        }

        Assert.True(distinct.Count > 1);
    }

    [Fact]
    public void EnqueueVocal_FemaleGender_QueuesPositivePitchOffset()
    {
        var buffer = new AudioEventBuffer();

        Assert.True(buffer.EnqueueVocal(SfxKey.HunterShout, CharacterGender.Female));
        Assert.True(buffer.TryDequeue(out var key, out var pitch));

        Assert.Equal(SfxKey.HunterShout, key);
        Assert.True(pitch > 0f);
        Assert.InRange(pitch, VocalPitch.MinOffset, VocalPitch.MaxOffset);
    }

    [Fact]
    public void EnqueueVocal_MaleGender_QueuesNegativePitchOffset()
    {
        var buffer = new AudioEventBuffer();

        Assert.True(buffer.EnqueueVocal(SfxKey.FeedBite, CharacterGender.Male));
        Assert.True(buffer.TryDequeue(out var key, out var pitch));

        Assert.Equal(SfxKey.FeedBite, key);
        Assert.True(pitch < 0f);
        Assert.InRange(pitch, VocalPitch.MinOffset, VocalPitch.MaxOffset);
    }

    [Fact]
    public void Enqueue_PitchOffsetOutsideBounds_IsClamped()
    {
        var buffer = new AudioEventBuffer();

        Assert.True(buffer.Enqueue(SfxKey.BeastHowl, 5f));
        Assert.True(buffer.Enqueue(SfxKey.BeastHowl, -5f));
        Assert.True(buffer.Enqueue(SfxKey.BeastHowl, float.NaN));

        Assert.True(buffer.TryDequeue(out _, out var high));
        Assert.True(buffer.TryDequeue(out _, out var low));
        Assert.True(buffer.TryDequeue(out _, out var nan));

        Assert.Equal(VocalPitch.MaxOffset, high);
        Assert.Equal(VocalPitch.MinOffset, low);
        Assert.Equal(0f, nan);
    }

    [Fact]
    public void Enqueue_WithoutPitchOffset_QueuesZeroPitch()
    {
        var buffer = new AudioEventBuffer();

        Assert.True(buffer.Enqueue(SfxKey.MeleeSlash));
        Assert.True(buffer.TryDequeue(out var key, out var pitch));

        Assert.Equal(SfxKey.MeleeSlash, key);
        Assert.Equal(0f, pitch);
    }

    [Fact]
    public void Clear_ResetsQueuedEventsAndVocalSequence()
    {
        var buffer = new AudioEventBuffer();
        buffer.EnqueueVocal(SfxKey.FeedBite, CharacterGender.Female);

        buffer.Clear();

        Assert.True(buffer.IsEmpty);
        Assert.True(buffer.EnqueueVocal(SfxKey.FeedBite, CharacterGender.Female));
        Assert.True(buffer.TryDequeue(out _, out var pitch));
        Assert.Equal(VocalPitch.Compute(CharacterGender.Female, 0u), pitch);
    }
}
