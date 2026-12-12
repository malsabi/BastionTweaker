using System.Text.Json;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;
using Bastion.Windows.Serialization;

namespace Bastion.Windows.Cleaning;

/// <summary>
/// Keeps clean plans as JSON files named by their identifier in the "plans" folder of
/// Bastion's data folder. Only well-formed identifiers are accepted, so a requested id
/// can never point outside that folder.
/// </summary>
public sealed class CleanPlanStore : ICleanPlanStore
{
    #region Constants
    private const string FolderName = "plans";
    private const string FileExtension = ".json";
    private const string FilePattern = "*.json";
    private const int IdLength = 32;
    #endregion

    #region Fields
    private readonly IAppDataFolder appData;
    #endregion

    public CleanPlanStore(IAppDataFolder appData)
    {
        this.appData = appData;
    }

    #region Public Methods
    public void Save(CleanPlan plan)
    {
        if (!IsValidId(plan.Id))
            throw new ArgumentException($"'{plan.Id}' is not a plan identifier.", nameof(plan));

        string path = GetPath(plan.Id);
        string temporaryPath = path + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(plan, CleaningJsonContext.Default.CleanPlan));
        File.Move(temporaryPath, path, true);
    }

    public CleanPlan? Load(string id)
    {
        if (!IsValidId(id))
            return null;

        return Read(GetPath(id));
    }

    public CleanPlan? LoadLatest()
    {
        string folder = appData.GetFolder(FolderName);

        return Directory.EnumerateFiles(folder, FilePattern)
            .Where(path => IsValidId(Path.GetFileNameWithoutExtension(path)))
            .Select(Read)
            .OfType<CleanPlan>()
            .MaxBy(plan => plan.CreatedAt);
    }
    #endregion

    #region Private Methods
    private string GetPath(string id)
    {
        return Path.Join(appData.GetFolder(FolderName), id + FileExtension);
    }
    #endregion

    #region Static Methods
    public static bool IsValidId(string id)
    {
        return id.Length == IdLength && id.All(char.IsAsciiHexDigitLower);
    }

    private static CleanPlan? Read(string path)
    {
        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(path), CleaningJsonContext.Default.CleanPlan);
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
    #endregion
}
