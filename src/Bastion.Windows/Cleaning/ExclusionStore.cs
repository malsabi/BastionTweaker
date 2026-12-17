using System.Text.Json;
using Bastion.Core.Interfaces;
using Bastion.Core.Services;
using Bastion.Windows.Serialization;

namespace Bastion.Windows.Cleaning;

/// <summary>
/// Keeps the exclusion list as a JSON array of full paths in
/// settings\exclusions.json of Bastion's data folder. A list that cannot be read is an
/// error, not an empty list: ignoring it would let a plan include paths the user
/// excluded.
/// </summary>
public sealed class ExclusionStore : IExclusionStore
{
    #region Constants
    private const string FolderName = "settings";
    private const string FileName = "exclusions.json";
    #endregion

    #region Fields
    private readonly IAppDataFolder appData;
    #endregion

    public ExclusionStore(IAppDataFolder appData)
    {
        this.appData = appData;
    }

    #region Public Methods
    public IReadOnlyList<string> Load()
    {
        string path = GetPath();

        if (!File.Exists(path))
            return [];

        try
        {
            List<string>? paths = JsonSerializer.Deserialize(File.ReadAllText(path), CleaningJsonContext.Default.ListString);
            return new ExclusionList(paths ?? []).Paths;
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"The exclusion list '{path}' could not be read: {exception.Message}", exception);
        }
    }

    public bool Add(string path)
    {
        string fullPath = StoragePath.Normalize(path);
        List<string> paths = Load().ToList();

        if (paths.Contains(fullPath, StringComparer.OrdinalIgnoreCase))
            return false;

        paths.Add(fullPath);
        Save(paths);
        return true;
    }

    public bool Remove(string path)
    {
        string fullPath = StoragePath.Normalize(path);
        List<string> paths = Load().ToList();
        int removed = paths.RemoveAll(existing => string.Equals(existing, fullPath, StringComparison.OrdinalIgnoreCase));

        if (removed == 0)
            return false;

        Save(paths);
        return true;
    }
    #endregion

    #region Private Methods
    private string GetPath()
    {
        return Path.Join(appData.GetFolder(FolderName), FileName);
    }

    private void Save(List<string> paths)
    {
        string path = GetPath();
        string temporaryPath = path + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(paths, CleaningJsonContext.Default.ListString));
        File.Move(temporaryPath, path, true);
    }
    #endregion
}
