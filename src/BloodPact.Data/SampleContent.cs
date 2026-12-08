namespace BloodPact.Data;

public static class SampleContent
{
    public const string QuestsJson = """
        [
          {
            "questId": "cull_hunters",
            "title": "Cull the Hunters",
            "description": "Slay the hostile hunters lurking nearby.",
            "objectiveType": "kill",
            "requiredCount": 2,
            "targetFaction": "enemy",
            "rewardXp": 120
          },
          {
            "questId": "moon_shrine",
            "title": "Find the Moon Shrine",
            "description": "Reach the old shrine to the east.",
            "objectiveType": "explore",
            "requiredCount": 1,
            "targetX": 24,
            "targetY": 16,
            "targetRadius": 2.5,
            "rewardXp": 80
          }
        ]
        """;

    public const string DialoguesJson = """
        [
          {
            "dialogueId": "elder_intro",
            "speaker": "Elder",
            "lines": [
              "The night is thin here, vampire.",
              "Hunters stalk the road. End them.",
              "Then seek the moon shrine to the east."
            ],
            "grantsQuestId": "cull_hunters"
          }
        ]
        """;
}
