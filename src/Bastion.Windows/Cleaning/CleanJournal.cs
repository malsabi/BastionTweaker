using System.Globalization;
using System.Text.Json;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;
using Bastion.Windows.Serialization;

namespace Bastion.Windows.Cleaning;

/// <summary>
/// Keeps one JSON file per clean run in the "journal" folder of Bastion's data folder.
/// File names start with the run's UTC start time, so they sort in the order the runs
/// happened. A record is written to a temporary file first and then moved into place,
/// so a run cut short never leaves half a record.
/// </summary>
public sealed class CleanJournal : ICleanJournal
{
    #region Constants
    private const string FolderName = "journal";
    private const string FilePattern = "*.json";
    private const string TimeFormat = "yyyyMMdd'T'HHmmssfffffff'Z'";
    #endregion

    #region Fields
    private readonly IAppDataFolder appData;
    #endregion

    public CleanJournal(IAppDataFolder appData)
    {
        this.appData = appData;
    }

    #region Public Methods
    public void Write(CleanRun run)
    {
        if (!CleanPlanStore.IsValidId(run.Id))
            throw new ArgumentException($"'{run.Id}' is not a run identifier.", nameof(run));

        string fileName = $"{run.StartedAt.UtcDateTime.ToString(TimeFormat, CultureInfo.InvariantCulture)}-{run.Id}.json";
        string path = Path.Join(appData.GetFolder(FolderName), fileName);
        string temporaryPath = path + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(run, CleaningJsonContext.Default.CleanRun));
        File.Move(temporaryPath, path, true);
    }

    public IReadOnlyList<CleanRun> ReadAll()
    {
        string folder = appData.GetFolder(FolderName);

        return Directory.EnumerateFiles(folder, FilePattern)
            .Select(Read)
            .OfType<CleanRun>()
            .OrderByDescending(run => run.StartedAt)
            .ToList();
    }
    #endregion

    #region Static Methods
    private static CleanRun? Read(string path)
    {
        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(path), CleaningJsonContext.Default.CleanRun);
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
