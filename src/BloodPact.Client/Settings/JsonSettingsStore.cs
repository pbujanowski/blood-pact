using System.Text.Json;
using BloodPact.Core.Settings;

namespace BloodPact.Client.Settings;

public sealed class JsonSettingsStore : ISettingsStore
{
    private readonly string _path;

    public JsonSettingsStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = path;
    }

    public static string GetDefaultPath()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrWhiteSpace(appData))
        {
            appData = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        }

        return Path.Combine(appData, "BloodPact", "settings.json");
    }

    public GameSettings Load()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return GameSettings.CreateDefault();
            }

            var json = File.ReadAllText(_path);
            return GameSettingsJsonSerializer.DeserializeOrDefault(json);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return GameSettings.CreateDefault();
        }
    }

    public void Save(GameSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = GameSettingsJsonSerializer.Serialize(settings);
        File.WriteAllText(_path, json);
    }
}
