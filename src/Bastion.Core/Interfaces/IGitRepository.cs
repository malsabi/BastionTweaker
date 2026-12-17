using Bastion.Core.Models;

namespace Bastion.Core.Interfaces;

/// <summary>
/// Asks git about folders. Bastion never reads a repository's index itself.
/// </summary>
public interface IGitRepository
{
    /// <summary>
    /// Says whether git tracks any file inside the folder.
    /// </summary>
    public Task<GitTrackingResult> GetTrackingAsync(string folder, CancellationToken cancellationToken);

    /// <summary>
    /// Returns the top folder of the working tree that contains the folder, or null when
    /// git cannot say: the folder is in no repository, git is not installed or was not run.
    /// </summary>
    public Task<string?> FindRepositoryRootAsync(string folder, CancellationToken cancellationToken);
}
