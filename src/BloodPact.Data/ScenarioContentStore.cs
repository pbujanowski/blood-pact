using BloodPact.Core.Content;

namespace BloodPact.Data;

public static class ScenarioContentStore
{
    public static string GetPrologueScenarioPath()
    {
        return Path.Combine(AppContext.BaseDirectory, "Content", "prologue", "scenario.json");
    }

    public static ScenarioDefinition LoadPrologueOrFallback()
    {
        var path = GetPrologueScenarioPath();
        try
        {
            if (File.Exists(path))
            {
                return ScenarioJsonLoader.Deserialize(File.ReadAllText(path));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or InvalidDataException or System.Text.Json.JsonException or ArgumentException)
        {
            // Fall back to embedded sample content to keep the game bootable.
        }

        return ScenarioJsonLoader.Deserialize(SampleContent.ScenarioJson);
    }
}
