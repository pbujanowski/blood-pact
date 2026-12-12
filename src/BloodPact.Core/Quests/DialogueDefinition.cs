using BloodPact.Core.Ecs.Components;

namespace BloodPact.Core.Quests;

/// <summary>
/// A single dialogue node. The optional <paramref name="RequiredBloodlineId"/>
/// and <paramref name="RequiredGender"/> filters let a node replace the
/// generic fallback with the same speaker and quest slot.
/// </summary>
public sealed record DialogueDefinition(
    string DialogueId,
    string Speaker,
    IReadOnlyList<string> Lines,
    string GrantsQuestId,
    string TurnInQuestId = "",
    string RequiredBloodlineId = "",
    CharacterGender? RequiredGender = null)
{
    public bool HasIdentityFilter => RequiredBloodlineId.Length > 0 || RequiredGender is not null;
}
