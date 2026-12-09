using System.Text.Json;

namespace BloodPact.Core.Settings;

public static class GameSettingsJsonSerializer
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static string Serialize(GameSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return JsonSerializer.Serialize(settings.Normalized(), JsonOptions);
    }

    public static GameSettings Deserialize(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        var settings = JsonSerializer.Deserialize<GameSettings>(json, JsonOptions);
        return (settings ?? GameSettings.CreateDefault()).Normalized();
    }

    public static GameSettings DeserializeOrDefault(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return GameSettings.CreateDefault();
        }

        try
        {
            return Deserialize(json);
        }
        catch (JsonException)
        {
            return GameSettings.CreateDefault();
        }
        catch (NotSupportedException)
        {
            return GameSettings.CreateDefault();
        }
    }
}
