using System.IO;
using BloodPact.Core.Persistence;

namespace BloodPact.Data;

public sealed class JsonWorldSaveStore
{
    private readonly string _filePath;
    private readonly PlayerSaveService _saveService;

    public JsonWorldSaveStore(string filePath, PlayerSaveService saveService)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        _filePath = Path.GetFullPath(filePath);
        _saveService = saveService ?? throw new ArgumentNullException(nameof(saveService));
    }

    public bool Exists() => File.Exists(_filePath);

    public async ValueTask SaveAsync(WorldSaveDto save, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(save);
        var json = _saveService.Serialize(save);

        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var temporaryPath = $"{_filePath}.{Guid.NewGuid():N}.tmp";
        try
        {
            await File.WriteAllTextAsync(temporaryPath, json, cancellationToken).ConfigureAwait(false);
            File.Move(temporaryPath, _filePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    public async ValueTask<WorldSaveDto> LoadAsync(CancellationToken cancellationToken = default)
    {
        var json = await File.ReadAllTextAsync(_filePath, cancellationToken).ConfigureAwait(false);
        return _saveService.Deserialize(json);
    }
}
