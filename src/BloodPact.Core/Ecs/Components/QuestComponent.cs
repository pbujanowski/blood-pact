using System.Numerics;

namespace BloodPact.Core.Ecs.Components;

public enum QuestObjectiveType : byte
{
    Kill = 0,
    Fetch = 1,
    Explore = 2
}

public enum QuestState : byte
{
    NotStarted = 0,
    Active = 1,
    Completed = 2,
    TurnedIn = 3
}

public struct QuestComponent
{
    public string QuestId;
    public string Title;
    public string Description;
    public QuestObjectiveType ObjectiveType;
    public QuestState State;
    public int RequiredCount;
    public int CurrentCount;
    public Vector2 TargetPosition;
    public float TargetRadius;
    public Faction TargetFaction;
    public string TargetItemId;
    public float RewardXp;
    public bool RewardGranted;
    public string PrerequisiteQuestId;
    public bool AutoActivate;
}
