using BloodPact.Core.Ecs.Components;

namespace BloodPact.Core.Audio;

/// <summary>
/// Semantic sound-effect keys shared by Core systems and the client audio bank.
/// </summary>
public enum SfxKey : byte
{
    MeleeSlash = 0,
    MeleeHit = 1,
    MistDash = 2,
    FeedBite = 3,
    BloodFrenzy = 4,
    CrimsonLance = 5,
    ShadowStep = 6,
    BeastHowl = 7,
    GhoulGrowl = 8,
    HunterShout = 9,
    QuestComplete = 10,
    UiClick = 11
}

/// <summary>
/// Fixed-capacity, allocation-free ring buffer of semantic sound-effect events.
/// Each event carries an optional pitch offset for gender-aware vocal barks.
/// </summary>
public sealed class AudioEventBuffer
{
    public const int Capacity = 64;

    private readonly SfxKey[] _events = new SfxKey[Capacity];
    private readonly float[] _pitches = new float[Capacity];
    private int _head;
    private int _count;
    private uint _vocalSequence;

    public int Count => _count;

    public bool IsEmpty => _count == 0;

    /// <summary>Adds an event with no pitch offset.</summary>
    public bool Enqueue(SfxKey key)
    {
        return Enqueue(key, 0f);
    }

    /// <summary>
    /// Adds an event with a clamped pitch offset. Returns <see langword="false"/>
    /// when the buffer is full; the oldest queued events are preserved so
    /// gameplay audio never blocks simulation.
    /// </summary>
    public bool Enqueue(SfxKey key, float pitchOffset)
    {
        if (_count >= Capacity || (byte)key > (byte)SfxKey.UiClick)
        {
            return false;
        }

        var slot = (_head + _count) % Capacity;
        _events[slot] = key;
        _pitches[slot] = VocalPitch.Clamp(pitchOffset);
        _count++;
        return true;
    }

    /// <summary>
    /// Adds a humanoid vocal event with a gender-aware, deterministically
    /// jittered pitch offset.
    /// </summary>
    public bool EnqueueVocal(SfxKey key, CharacterGender gender)
    {
        var offset = VocalPitch.Compute(gender, _vocalSequence);
        _vocalSequence++;
        return Enqueue(key, offset);
    }

    public bool TryDequeue(out SfxKey key)
    {
        return TryDequeue(out key, out _);
    }

    public bool TryDequeue(out SfxKey key, out float pitchOffset)
    {
        if (_count == 0)
        {
            key = default;
            pitchOffset = 0f;
            return false;
        }

        key = _events[_head];
        pitchOffset = _pitches[_head];
        _events[_head] = default;
        _pitches[_head] = 0f;
        _head = (_head + 1) % Capacity;
        _count--;
        return true;
    }

    public void Clear()
    {
        Array.Clear(_events);
        Array.Clear(_pitches);
        _head = 0;
        _count = 0;
        _vocalSequence = 0;
    }
}
