using BloodPact.Core.CharacterCreation;

namespace BloodPact.Data;

public static class CharacterCreatorConfigStore
{
    public static string GetConfigPath()
    {
        return Path.Combine(AppContext.BaseDirectory, "Schemas", "character_creator.json");
    }

    public static CharacterCreatorConfig Load()
    {
        return CharacterCreatorConfigLoader.Load(GetConfigPath());
    }
}
