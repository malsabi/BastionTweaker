using Bastion.Core.Interfaces;

namespace Bastion.Windows.Cleaning;

/// <summary>
/// Excludes the repository that contains the running agent.
/// </summary>
public sealed class RunningRepositoryExclusion : IAutomaticExclusionSource
{
    #region Fields
    private readonly IGitRepository gitRepository;
    private readonly string agentFolder;
    #endregion

    public RunningRepositoryExclusion(IGitRepository gitRepository, string agentFolder)
    {
        this.gitRepository = gitRepository;
        this.agentFolder = agentFolder;
    }

    #region Public Methods
    public Task<IReadOnlyList<string>> GetExclusionsAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult<IReadOnlyList<string>>([]);
    }
    #endregion
}
