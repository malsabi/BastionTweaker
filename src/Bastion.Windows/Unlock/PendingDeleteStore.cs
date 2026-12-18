using System.Text.Json;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;
using Bastion.Windows.Serialization;

namespace Bastion.Windows.Unlock;

/// <summary>
/// Paths queued for deletion at the next sign-in, in unlock\pending.json under Bastion's
/// trusted data folder, which only administrators can change.
/// </summary>
public sealed class PendingDeleteStore : IPendingDeleteStore
{
    #region Constants
    private const string FolderName = "unlock";
    private const string FileName = "pending.json";
    #endregion

    #region Fields
    private readonly IAppDataFolder appData;
    private readonly Lock gate = new Lock();
    #endregion

    public PendingDeleteStore(IAppDataFolder appData)
    {
        this.appData = appData;
    }

    #region Public Methods
    public IReadOnlyList<PendingDelete> ReadAll()
    {
        lock (gate)
        {
            return Load();
        }
    }

    public void Add(PendingDelete request)
    {
        lock (gate)
        {
            List<PendingDelete> pending = Load();
            pending.Add(request);
            Write(pending);
        }
    }

    public void Remove(string id)
    {
        lock (gate)
        {
            List<PendingDelete> pending = Load();

            if (pending.RemoveAll(entry => string.Equals(entry.Id, id, StringComparison.Ordinal)) > 0)
                Write(pending);
        }
    }
    #endregion

    #region Private Methods
    private List<PendingDelete> Load()
    {
        string path = Path.Join(appData.GetFolder(FolderName), FileName);

        if (!File.Exists(path))
            return [];

        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(path), CleaningJsonContext.Default.ListPendingDelete) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private void Write(List<PendingDelete> pending)
    {
        string path = Path.Join(appData.GetFolder(FolderName), FileName);
        string temporaryPath = path + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(pending, CleaningJsonContext.Default.ListPendingDelete));
        File.Move(temporaryPath, path, true);
    }
    #endregion
}
