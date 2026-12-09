namespace BloodPact.Core.Quests;

public sealed record DialogueDefinition(
    string DialogueId,
    string Speaker,
    IReadOnlyList<string> Lines,
    string GrantsQuestId,
    string TurnInQuestId = "");
