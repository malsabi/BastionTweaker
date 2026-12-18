using System.Text.Json;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;
using Bastion.Windows.Serialization;

namespace Bastion.Windows.AutoScan;

/// <summary>
/// Keeps the last automatic scan's summary in auto-scan\last.json in trusted storage.
/// The elevated scan writes it; the notification, which runs with the user's own rights,
/// only reads it.
/// </summary>
public sealed class AutoScanSummaryStore : IAutoScanSummaryStore
{
    #region Constants
    private const string FolderName = "auto-scan";
    private const string FileName = "last.json";
    #endregion

    #region Fields
    private readonly IAppDataFolder appData;
    #endregion

    public AutoScanSummaryStore(IAppDataFolder appData)
    {
        this.appData = appData;
    }

    #region Public Methods
    public AutoScanSummary? Load()
    {
        string path = Path.Join(appData.GetFolder(FolderName), FileName);

        if (!File.Exists(path))
            return null;

        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(path), CleaningJsonContext.Default.AutoScanSummary);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public void Save(AutoScanSummary summary)
    {
        string path = Path.Join(appData.GetFolder(FolderName), FileName);
        string temporaryPath = path + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(summary, CleaningJsonContext.Default.AutoScanSummary));
        File.Move(temporaryPath, path, true);
    }
    #endregion
}
