using System.Text.Json;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;
using Bastion.Windows.Serialization;

namespace Bastion.Windows.Cleaning;

/// <summary>
/// Keeps the last component store measurement as one JSON file in the "component-store"
/// folder of Bastion's data folder. A new measurement replaces it; nothing else removes it.
/// </summary>
public sealed class ComponentStoreMeasurementStore : IComponentStoreMeasurementStore
{
    #region Constants
    private const string FolderName = "component-store";
    private const string FileName = "measurement.json";
    #endregion

    #region Fields
    private readonly IAppDataFolder appData;
    #endregion

    public ComponentStoreMeasurementStore(IAppDataFolder appData)
    {
        this.appData = appData;
    }

    #region Public Methods
    public ComponentStoreMeasurement? Load()
    {
        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(GetPath()), CleaningJsonContext.Default.ComponentStoreMeasurement);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public void Save(ComponentStoreMeasurement measurement)
    {
        string path = GetPath();
        string temporaryPath = path + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(measurement, CleaningJsonContext.Default.ComponentStoreMeasurement));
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
