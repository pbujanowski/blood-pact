namespace BloodPact.Core.Settings;

public interface ISettingsStore
{
    GameSettings Load();
    void Save(GameSettings settings);
}
