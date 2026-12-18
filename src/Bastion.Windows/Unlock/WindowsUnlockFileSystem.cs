using Bastion.Core.Enums;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;
using Bastion.Core.Services;
using Bastion.Windows.Cleaning;

namespace Bastion.Windows.Unlock;

/// <summary>
/// The chosen path, resolved and deleted with the cleaner's <see cref="HandleDeleter"/>:
/// each entry opened by handle without following links, its final path checked to lie inside
/// the folder the path was chosen in, protected and excluded folders refused.
/// </summary>
public sealed class WindowsUnlockFileSystem : IUnlockFileSystem
{
    #region Fields
    private readonly IStorageLocationsProvider locationsProvider;
    private readonly IExclusionStore exclusions;
    #endregion

    public WindowsUnlockFileSystem(IStorageLocationsProvider locationsProvider, IExclusionStore exclusions)
    {
        this.locationsProvider = locationsProvider;
        this.exclusions = exclusions;
    }

    #region Public Methods
    public string? ResolveFinalPath(string path)
    {
        return FinalPath.TryResolve(path);
    }

    public bool IsFolder(string path)
    {
        return Directory.Exists(path);
    }

    public string? Delete(string path)
    {
        string fullPath = Path.GetFullPath(path);
        string? parent = Path.GetDirectoryName(fullPath);

        if (parent == null)
            return "It is the root of a drive.";

        string? resolvedParent = FinalPath.TryResolve(parent);

        if (resolvedParent == null)
            return "Its folder could not be opened.";

        StorageLocations locations = locationsProvider.GetLocations(new StorageScanRequest());
        HandleDeleter deleter = new HandleDeleter(new ProtectedStoragePolicy(locations).Folders, new ExclusionList(exclusions.Load()));
        List<CleanSkip> skipped = [];
        CleanDeletion deletion = deleter.Delete(new DeleteTarget { Path = fullPath, ResolvedRoot = resolvedParent }, CleanItemKind.CacheEntry, skipped);

        if (deletion.Removed && skipped.Count == 0)
            return null;

        return skipped.Count > 0 ? skipped[0].Detail ?? skipped[0].Reason.ToString() : "It could not be deleted.";
    }
    #endregion
}
