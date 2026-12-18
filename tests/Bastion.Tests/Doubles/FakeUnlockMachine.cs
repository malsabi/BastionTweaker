using Bastion.Core.Interfaces;

namespace Bastion.Tests.Doubles;

/// <summary>
/// The file system and holders Unlock sees: chosen paths and where they really lead, which
/// are folders, what holds them and what was deleted.
/// </summary>
public sealed class FakeUnlockMachine : IHolderFinder, IUnlockFileSystem, IInstallLocation
{
    #region Properties
    public Dictionary<string, string> FinalPaths { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    public HashSet<string> Folders { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public List<IHeldProcess> Holders { get; } = [];

    public List<string> Deleted { get; } = [];

    public int FindCount { get; private set; }

    public bool Installed { get; set; }

    /// <summary>
    /// Whether this process runs from the installed folder; follows <see cref="Installed"/>
    /// unless set.
    /// </summary>
    public bool? RunningInstalled { get; set; }

    public string? AgentProblem { get; set; }

    public string InstalledFolder
    {
        get
        {
            return @"C:\Program Files\Bastion Tweaker";
        }
    }
    #endregion

    #region Public Methods
    public Task<IReadOnlyList<IHeldProcess>> FindAsync(string finalPath, bool isFolder, CancellationToken cancellationToken)
    {
        FindCount++;
        return Task.FromResult<IReadOnlyList<IHeldProcess>>(Holders.ToList());
    }

    public string? ResolveFinalPath(string path)
    {
        return FinalPaths.TryGetValue(path, out string? finalPath) ? finalPath : null;
    }

    public bool IsFolder(string path)
    {
        return Folders.Contains(path);
    }

    public string? Delete(string path)
    {
        Deleted.Add(path);
        FinalPaths.Remove(path);
        return null;
    }

    public bool IsInstalled()
    {
        return Installed;
    }

    public bool IsRunningInstalled()
    {
        return RunningInstalled ?? Installed;
    }

    public string? FindAgentProblem()
    {
        return AgentProblem;
    }
    #endregion
}
