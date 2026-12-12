namespace BloodPact.Core.Events;

/// <summary>
/// Semantic gameplay events shared by Core systems and presentation layers.
/// </summary>
public enum GameplayEventType : byte
{
    MeleeSlash = 0,
    MeleeHit = 1,
    MistDash = 2,
    FeedExecuted = 3,
    BloodFrenzyTriggered = 4,
    PowerCast = 5,
    QuestCompleted = 6,
    LevelUp = 7,
    LocationDiscovered = 8,
    SuspicionIncreased = 9,
    BeastHowl = 10
}
