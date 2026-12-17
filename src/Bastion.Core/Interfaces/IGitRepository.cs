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
}
