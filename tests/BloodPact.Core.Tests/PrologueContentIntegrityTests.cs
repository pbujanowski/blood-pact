using System.Text.Json;
using BloodPact.Core.Content;
using BloodPact.Core.Quests;

namespace BloodPact.Core.Tests;

public sealed class PrologueContentIntegrityTests
{
    private static readonly string[] RequiredQuestIds =
    [
        "awakening_thirst",
        "cull_hunters",
        "relic_of_red_moon",
        "whispers_at_shrine",
        "the_huntmaster",
        "last_rites"
    ];

    [Fact]
    public void ScenarioEnemiesAndPickups_WhenPrologueLoaded_UseManifestTextureKeys()
    {
        var manifest = AssetManifestLoader.Load(Path.Combine(LocateContentDirectory(), "assets_manifest.json"));
        var scenario = LoadScenario();

        Assert.NotEmpty(scenario.Enemies);
        foreach (var enemy in scenario.Enemies)
        {
            var textureKey = EntityTextureKeys.ForEnemyArchetype(enemy.Archetype);
            Assert.True(manifest.Enemies.ContainsKey(textureKey), $"Enemy '{enemy.Id}' uses missing key '{textureKey}'.");
        }

        Assert.NotEmpty(scenario.Pickups);
        foreach (var pickup in scenario.Pickups)
        {
            var textureKey = EntityTextureKeys.ForPickupItem(pickup.ItemId);
            Assert.True(manifest.Pickups.ContainsKey(textureKey), $"Pickup '{pickup.Id}' uses missing key '{textureKey}'.");
        }
    }

    [Fact]
    public void Props_WhenPrologueLoaded_UseManifestPropKeys()
    {
        var manifest = AssetManifestLoader.Load(Path.Combine(LocateContentDirectory(), "assets_manifest.json"));
        var scenario = LoadScenario();

        Assert.NotEmpty(scenario.Props);
        foreach (var prop in scenario.Props)
        {
            Assert.True(manifest.Props.ContainsKey(prop.Kind), $"Prop '{prop.Id}' uses missing key '{prop.Kind}'.");
        }
    }

    [Fact]
    public void EnemyArchetypes_WhenPrologueLoaded_UseManifestTextureAndSfxKeys()
    {
        var manifest = AssetManifestLoader.Load(Path.Combine(LocateContentDirectory(), "assets_manifest.json"));

        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(LocatePrologueDirectory(), "enemies.json")));
        var archetypes = document.RootElement.GetProperty("archetypes").EnumerateArray().ToArray();

        Assert.Equal(4, archetypes.Length);
        foreach (var archetype in archetypes)
        {
            var id = archetype.GetProperty("id").GetString()!;
            var textureKey = archetype.GetProperty("textureKey").GetString()!;
            var sfxKey = archetype.GetProperty("sfxKey").GetString()!;

            Assert.Equal(EntityTextureKeys.ForEnemyArchetype(id), textureKey);
            Assert.True(manifest.Enemies.ContainsKey(textureKey), $"Archetype '{id}' uses missing texture '{textureKey}'.");
            Assert.True(manifest.Sfx.ContainsKey(sfxKey), $"Archetype '{id}' uses missing sfx '{sfxKey}'.");
        }
    }

    [Theory]
    [InlineData("feral_ghoul", 55f, 7f, 2.6f, 5f, 25f)]
    [InlineData("grave_hound", 40f, 8f, 4.2f, 7f, 30f)]
    [InlineData("witch_hunter", 100f, 10f, 3.1f, 6f, 60f)]
    [InlineData("huntmaster_varr", 220f, 18f, 3.4f, 8f, 180f)]
    public void EnemyArchetypes_WhenPrologueLoaded_MatchContentPlanStats(
        string id, float health, float damage, float speed, float aggro, float xp)
    {
        var archetype = LoadArchetypes().Single(a => a.Id == id);

        Assert.Equal(health, archetype.Health);
        Assert.Equal(damage, archetype.Damage);
        Assert.Equal(speed, archetype.Speed);
        Assert.Equal(aggro, archetype.AggroRange);
        Assert.Equal(xp, archetype.XpReward);

        var scenario = LoadScenario();
        Assert.All(
            scenario.Enemies.Where(e => string.Equals(e.Archetype, id, StringComparison.OrdinalIgnoreCase)),
            spawn =>
            {
                Assert.Equal(health, spawn.MaxHealth);
                Assert.Equal(damage, spawn.MeleeDamage);
                Assert.Equal(speed, spawn.ChaseSpeed);
                Assert.Equal(aggro, spawn.AggroRange);
                Assert.Equal(xp, spawn.XpReward);
            });
    }

    [Fact]
    public void Quests_WhenPrologueLoaded_FormResolvablePrerequisiteChain()
    {
        var scenario = LoadScenario();
        var quests = scenario.Quests.ToDictionary(q => q.QuestId, StringComparer.OrdinalIgnoreCase);

        foreach (var questId in RequiredQuestIds)
        {
            Assert.True(quests.ContainsKey(questId), $"Missing quest '{questId}'.");
        }

        foreach (var quest in scenario.Quests)
        {
            if (string.IsNullOrWhiteSpace(quest.PrerequisiteQuestId))
            {
                continue;
            }

            Assert.True(quests.ContainsKey(quest.PrerequisiteQuestId),
                $"Quest '{quest.QuestId}' references missing prerequisite '{quest.PrerequisiteQuestId}'.");

            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { quest.QuestId };
            var current = quest;
            while (!string.IsNullOrWhiteSpace(current.PrerequisiteQuestId))
            {
                Assert.True(visited.Add(current.PrerequisiteQuestId), $"Quest chain cycles at '{current.PrerequisiteQuestId}'.");
                current = quests[current.PrerequisiteQuestId];
            }
        }

        Assert.Equal("awakening_thirst", quests["cull_hunters"].PrerequisiteQuestId);
        Assert.Equal("cull_hunters", quests["relic_of_red_moon"].PrerequisiteQuestId);
        Assert.Equal("relic_of_red_moon", quests["whispers_at_shrine"].PrerequisiteQuestId);
        Assert.Equal("whispers_at_shrine", quests["the_huntmaster"].PrerequisiteQuestId);
        Assert.Equal(string.Empty, quests["last_rites"].PrerequisiteQuestId);
    }

    [Fact]
    public void Dialogues_WhenPrologueLoaded_ResolveQuestAndNpcReferences()
    {
        var scenario = LoadScenario();
        var questIds = new HashSet<string>(scenario.Quests.Select(q => q.QuestId), StringComparer.OrdinalIgnoreCase);
        var dialogueIds = new HashSet<string>(scenario.Dialogues.Select(d => d.DialogueId), StringComparer.OrdinalIgnoreCase);

        foreach (var dialogue in scenario.Dialogues)
        {
            if (!string.IsNullOrWhiteSpace(dialogue.GrantsQuestId))
            {
                Assert.True(questIds.Contains(dialogue.GrantsQuestId),
                    $"Dialogue '{dialogue.DialogueId}' grants missing quest '{dialogue.GrantsQuestId}'.");
            }

            if (!string.IsNullOrWhiteSpace(dialogue.TurnInQuestId))
            {
                Assert.True(questIds.Contains(dialogue.TurnInQuestId),
                    $"Dialogue '{dialogue.DialogueId}' turns in missing quest '{dialogue.TurnInQuestId}'.");
            }
        }

        foreach (var npc in scenario.Npcs)
        {
            Assert.True(dialogueIds.Contains(npc.DialogueId), $"NPC '{npc.Id}' uses missing dialogue '{npc.DialogueId}'.");
        }

        var turnInQuestIds = new HashSet<string>(
            scenario.Dialogues.Select(d => d.TurnInQuestId).Where(id => !string.IsNullOrWhiteSpace(id)),
            StringComparer.OrdinalIgnoreCase);
        Assert.All(RequiredQuestIds, questId => Assert.Contains(questId, turnInQuestIds));
    }

    [Fact]
    public void PrologueCatalogs_WhenComparedToScenario_StayInSync()
    {
        var scenario = LoadScenario();
        var prologueDirectory = LocatePrologueDirectory();

        var catalogQuests = QuestJsonLoader.Deserialize(File.ReadAllText(Path.Combine(prologueDirectory, "quests.json")));
        Assert.Equal(scenario.Quests.Count, catalogQuests.Count);
        foreach (var catalogQuest in catalogQuests)
        {
            var scenarioQuest = scenario.Quests.Single(q => q.QuestId == catalogQuest.QuestId);
            Assert.Equal(catalogQuest, scenarioQuest);
        }

        var catalogDialogues = DialogueJsonLoader.Deserialize(File.ReadAllText(Path.Combine(prologueDirectory, "dialogues.json")));
        Assert.Equal(scenario.Dialogues.Count, catalogDialogues.Count);
        foreach (var catalogDialogue in catalogDialogues)
        {
            var scenarioDialogue = scenario.Dialogues.Single(d => d.DialogueId == catalogDialogue.DialogueId);
            Assert.Equal(catalogDialogue.Speaker, scenarioDialogue.Speaker);
            Assert.Equal(catalogDialogue.Lines, scenarioDialogue.Lines);
            Assert.Equal(catalogDialogue.GrantsQuestId, scenarioDialogue.GrantsQuestId);
            Assert.Equal(catalogDialogue.TurnInQuestId, scenarioDialogue.TurnInQuestId);
        }

        using var npcDocument = JsonDocument.Parse(File.ReadAllText(Path.Combine(prologueDirectory, "npcs.json")));
        var catalogNpcs = npcDocument.RootElement.EnumerateArray().ToArray();
        Assert.Equal(scenario.Npcs.Count, catalogNpcs.Length);
        foreach (var npc in catalogNpcs)
        {
            var id = npc.GetProperty("id").GetString();
            var scenarioNpc = scenario.Npcs.Single(n => n.Id == id);
            Assert.Equal(npc.GetProperty("name").GetString(), scenarioNpc.Name);
            Assert.Equal(npc.GetProperty("dialogueId").GetString(), scenarioNpc.DialogueId);
        }

        var archetypes = LoadArchetypes().ToDictionary(a => a.Id, StringComparer.OrdinalIgnoreCase);
        Assert.All(scenario.Enemies, enemy =>
        {
            Assert.True(archetypes.ContainsKey(enemy.Archetype), $"Spawn '{enemy.Id}' uses unknown archetype '{enemy.Archetype}'.");
            Assert.Equal(archetypes[enemy.Archetype].Health, enemy.MaxHealth);
        });
    }

    private static ScenarioDefinition LoadScenario()
    {
        return ScenarioJsonLoader.Deserialize(File.ReadAllText(Path.Combine(LocatePrologueDirectory(), "scenario.json")));
    }

    private static IReadOnlyList<ArchetypeStats> LoadArchetypes()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(LocatePrologueDirectory(), "enemies.json")));
        return document.RootElement.GetProperty("archetypes").EnumerateArray()
            .Select(element => new ArchetypeStats(
                element.GetProperty("id").GetString()!,
                element.GetProperty("maxHealth").GetSingle(),
                element.GetProperty("meleeDamage").GetSingle(),
                element.GetProperty("chaseSpeed").GetSingle(),
                element.GetProperty("aggroRange").GetSingle(),
                element.GetProperty("xpReward").GetSingle()))
            .ToArray();
    }

    private static string LocatePrologueDirectory()
    {
        return Path.Combine(LocateContentDirectory(), "prologue");
    }

    private static string LocateContentDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "src", "BloodPact.Data", "Content");
            if (Directory.Exists(candidate) && File.Exists(Path.Combine(candidate, "assets_manifest.json")))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate BloodPact.Data Content directory.");
    }

    private sealed record ArchetypeStats(string Id, float Health, float Damage, float Speed, float AggroRange, float XpReward);
}
