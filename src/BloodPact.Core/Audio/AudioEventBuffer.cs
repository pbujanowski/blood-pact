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
/// </summary>
public sealed class AudioEventBuffer
{
    public const int Capacity = 64;

    private readonly SfxKey[] _events = new SfxKey[Capacity];
    private int _head;
    private int _count;

    public int Count => _count;

    public bool IsEmpty => _count == 0;

    /// <summary>
    /// Adds an event to the buffer. Returns <see langword="false"/> when the buffer is full;
    /// the oldest queued events are preserved so gameplay audio never blocks simulation.
    /// </summary>
    public bool Enqueue(SfxKey key)
    {
        if (_count >= Capacity || (byte)key > (byte)SfxKey.UiClick)
        {
            return false;
        }

        _events[(_head + _count) % Capacity] = key;
        _count++;
        return true;
    }

    public bool TryDequeue(out SfxKey key)
    {
        if (_count == 0)
        {
            key = default;
            return false;
        }

        key = _events[_head];
        _events[_head] = default;
        _head = (_head + 1) % Capacity;
        _count--;
        return true;
    }

    public void Clear()
    {
        Array.Clear(_events);
        _head = 0;
        _count = 0;
    }
}
