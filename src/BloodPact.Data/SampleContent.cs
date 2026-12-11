namespace BloodPact.Data;

public static class SampleContent
{
    public const string ScenarioJson = """
{
  "name": "Ashes of Vesper - Baseline",
  "playerSpawn": { "x": 16, "y": 16 },
  "moon": { "phase": "Waxing", "phaseDurationSeconds": 30, "elapsedInPhaseSeconds": 0 },
  "obstacles": [
    { "x": 12, "y": 15, "halfWidth": 0.5, "halfHeight": 0.5 },
    { "x": 21, "y": 13, "halfWidth": 0.5, "halfHeight": 0.5 },
    { "x": 16, "y": 20, "halfWidth": 0.5, "halfHeight": 0.5 }
  ],
  "enemies": [
    {
      "id": "hunter_1", "archetype": "witch_hunter", "faction": "Enemy", "x": 19.5, "y": 16, "patrolOffsetX": 0, "patrolOffsetY": 2.5,
      "maxHealth": 100, "meleeDamage": 10, "meleeRange": 1.6, "meleeHalfAngleRadians": 1.0471976, "meleeCooldownSeconds": 1.2,
      "meleeWindupSeconds": 0.25, "meleeActiveSeconds": 0.12, "meleeRecoverySeconds": 0.25, "staggerHealthThresholdFraction": 0.2,
      "staggerDurationSeconds": 5, "xpReward": 60, "patrolSpeed": 1.6, "chaseSpeed": 3.1, "aggroRange": 6, "leashRange": 9, "attackRange": 1.3
    },
    {
      "id": "hunter_2", "archetype": "witch_hunter", "gender": "Female", "faction": "Enemy", "x": 13, "y": 12, "patrolOffsetX": 2.5, "patrolOffsetY": 0,
      "maxHealth": 100, "meleeDamage": 10, "meleeRange": 1.6, "meleeHalfAngleRadians": 1.0471976, "meleeCooldownSeconds": 1.2,
      "meleeWindupSeconds": 0.25, "meleeActiveSeconds": 0.12, "meleeRecoverySeconds": 0.25, "staggerHealthThresholdFraction": 0.2,
      "staggerDurationSeconds": 5, "xpReward": 60, "patrolSpeed": 1.6, "chaseSpeed": 3.1, "aggroRange": 6, "leashRange": 9, "attackRange": 1.3
    }
  ],
  "npcs": [
    { "id": "elder", "name": "Elder", "gender": "Male", "dialogueId": "elder_intro", "grantsQuestId": "cull_hunters", "x": 15.5, "y": 14.5, "interactRadius": 2.2 }
  ],
  "quests": [
    { "questId": "cull_hunters", "title": "Cull the Hunters", "description": "Slay the hostile hunters lurking nearby.", "objectiveType": "kill", "requiredCount": 2, "targetFaction": "enemy", "rewardXp": 120 },
    { "questId": "moon_shrine", "title": "Find the Moon Shrine", "description": "Reach the old shrine to the east.", "objectiveType": "explore", "requiredCount": 1, "targetX": 24, "targetY": 16, "targetRadius": 2.5, "rewardXp": 80 }
  ],
  "dialogues": [
    { "dialogueId": "elder_intro", "speaker": "Elder", "lines": ["The night is thin here, {title}.", "These hunters have taken the oath to end {Object}.", "Find their camp and end them, {Title}."], "grantsQuestId": "cull_hunters" }
  ]
}
""";
}
