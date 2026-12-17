using Bastion.Core.Interfaces;
using Bastion.Core.Models;

namespace Bastion.Windows.Storage.Sources;

/// <summary>
/// Asks the git command line about folders.
/// </summary>
public sealed class GitCommandRepository : IGitRepository
{
    #region Fields
    private readonly IProcessRunner processRunner;
    private readonly IElevationService elevationService;
    private readonly string? gitPath;
    #endregion

    public GitCommandRepository(IProcessRunner processRunner, IElevationService elevationService, string? gitPath)
    {
        this.processRunner = processRunner;
        this.elevationService = elevationService;
        this.gitPath = gitPath;
    }

    #region Public Methods
    public Task<GitTrackingResult> GetTrackingAsync(string folder, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }
    #endregion
}
