namespace Bastion.Core.Interfaces;

/// <summary>
/// Finds what holds a file or anything inside a folder: Windows' Restart Manager first, then
/// the open handles of every process for anything it misses.
/// </summary>
public interface IHolderFinder
{
    public Task<IReadOnlyList<IHeldProcess>> FindAsync(string finalPath, bool isFolder, CancellationToken cancellationToken);
}
