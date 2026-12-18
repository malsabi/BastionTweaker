using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Bastion.Core.Interfaces;

namespace Bastion.Windows.Serialization;

/// <summary>
/// Keeps each journaled change as its own JSON file in a folder under Bastion's local app
/// data folder, named by its time and id, and written through a temporary file so a
/// record is whole or absent. Records that cannot be read are left out.
/// </summary>
internal sealed class JsonFileJournal<T> where T : class
{
    #region Constants
    private const string FilePattern = "*.json";
    private const string TimeFormat = "yyyyMMdd'T'HHmmssfffffff'Z'";
    #endregion

    #region Fields
    private readonly IAppDataFolder appData;
    private readonly string folderName;
    private readonly JsonTypeInfo<T> typeInfo;
    private readonly Func<T, DateTimeOffset> timeOf;
    #endregion

    public JsonFileJournal(IAppDataFolder appData, string folderName, JsonTypeInfo<T> typeInfo, Func<T, DateTimeOffset> timeOf)
    {
        this.appData = appData;
        this.folderName = folderName;
        this.typeInfo = typeInfo;
        this.timeOf = timeOf;
    }

    #region Public Methods
    public void Write(T record, string id)
    {
        string fileName = $"{timeOf(record).UtcDateTime.ToString(TimeFormat, CultureInfo.InvariantCulture)}-{id}.json";
        string path = Path.Join(appData.GetFolder(folderName), fileName);
        string temporaryPath = path + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(record, typeInfo));
        File.Move(temporaryPath, path, true);
    }

    /// <summary>
    /// Every readable record, oldest first.
    /// </summary>
    public IReadOnlyList<T> ReadAll()
    {
        return Directory.EnumerateFiles(appData.GetFolder(folderName), FilePattern)
            .Select(Read)
            .OfType<T>()
            .OrderBy(timeOf)
            .ToList();
    }
    #endregion

    #region Private Methods
    private T? Read(string path)
    {
        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(path), typeInfo);
        }
        catch (IOException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
    #endregion
}
