using System.Globalization;
using System.Text.Json;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;
using Bastion.Windows.Serialization;

namespace Bastion.Windows.Startup;

/// <summary>
/// Keeps each startup change as its own JSON file in journal\startup under Bastion's
/// local app data folder, written through a temporary file so a record is whole or absent.
/// </summary>
public sealed class StartupJournal : IStartupJournal
{
    #region Constants
    private const string FolderName = @"journal\startup";
    private const string FilePattern = "*.json";
    private const string TimeFormat = "yyyyMMdd'T'HHmmssfffffff'Z'";
    #endregion

    #region Fields
    private readonly IAppDataFolder appData;
    #endregion

    public StartupJournal(IAppDataFolder appData)
    {
        this.appData = appData;
    }

    #region Public Methods
    public void Write(StartupChange change)
    {
        string fileName = $"{change.ChangedAt.UtcDateTime.ToString(TimeFormat, CultureInfo.InvariantCulture)}-{change.Id}.json";
        string path = Path.Join(appData.GetFolder(FolderName), fileName);
        string temporaryPath = path + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(change, CleaningJsonContext.Default.StartupChange));
        File.Move(temporaryPath, path, true);
    }

    public IReadOnlyList<StartupChange> ReadAll()
    {
        string folder = appData.GetFolder(FolderName);

        return Directory.EnumerateFiles(folder, FilePattern)
            .Select(Read)
            .OfType<StartupChange>()
            .OrderBy(change => change.ChangedAt)
            .ToList();
    }
    #endregion

    #region Static Methods
    private static StartupChange? Read(string path)
    {
        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(path), CleaningJsonContext.Default.StartupChange);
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
