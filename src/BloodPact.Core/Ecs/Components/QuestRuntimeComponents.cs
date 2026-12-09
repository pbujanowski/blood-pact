namespace BloodPact.Core.Ecs.Components;

public struct QuestKillTargetComponent
{
    public Faction Faction;
    public string TargetId;
    public string Archetype;
    public bool Counted;
}

public struct QuestItemPickupComponent
{
    public string ItemId;
    public bool Collected;
}

public struct NpcDialogueComponent
{
    public string DialogueId;
    public string Name;
    public float InteractRadius;
    public string GrantsQuestId;
}

public struct DialogueSessionComponent
{
    public bool IsActive;
    public string Speaker;
    public string Line;
    public int LineIndex;
    public int LineCount;
    public string DialogueId;
    public string GrantsQuestId;
    public string TurnInQuestId;
    public bool AdvanceRequested;
    public bool CloseRequested;
}
