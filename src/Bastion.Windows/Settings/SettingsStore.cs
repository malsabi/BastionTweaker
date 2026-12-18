using System.Text.Json;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;
using Bastion.Core.Services;
using Bastion.Windows.Serialization;

namespace Bastion.Windows.Settings;

/// <summary>
/// Keeps the app's settings in settings\app.json under Bastion's local app data folder.
/// A missing or unreadable file gives the defaults, so a damaged file never stops the app.
/// </summary>
public sealed class SettingsStore : ISettingsStore
{
    #region Constants
    private const string FolderName = "settings";
    private const string FileName = "app.json";
    #endregion

    #region Fields
    private readonly IAppDataFolder appData;
    #endregion

    public SettingsStore(IAppDataFolder appData)
    {
        this.appData = appData;
    }

    #region Public Methods
    public AppSettings Load()
    {
        string path = GetPath();

        if (!File.Exists(path))
            return new AppSettings();

        try
        {
            AppSettings? settings = JsonSerializer.Deserialize(File.ReadAllText(path), CleaningJsonContext.Default.AppSettings);
            return settings ?? new AppSettings();
        }
        catch (JsonException)
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        AppSettings normalized = settings with { BuildFolders = settings.BuildFolders.Select(StoragePath.Normalize).Distinct(StringComparer.OrdinalIgnoreCase).ToList() };
        string path = GetPath();
        string temporaryPath = path + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(normalized, CleaningJsonContext.Default.AppSettings));
        File.Move(temporaryPath, path, true);
    }
    #endregion

    #region Private Methods
    private string GetPath()
    {
        return Path.Join(appData.GetFolder(FolderName), FileName);
    }
    #endregion
}
