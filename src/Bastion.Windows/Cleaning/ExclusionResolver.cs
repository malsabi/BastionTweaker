using Bastion.Core.Interfaces;
using Bastion.Core.Services;

namespace Bastion.Windows.Cleaning;

/// <summary>
/// Puts together every exclusion that applies to a run: the paths given on the command
/// line (and, when applying, those the plan recorded) plus the kept exclusion list.
/// </summary>
public sealed class ExclusionResolver
{
    #region Fields
    private readonly IExclusionStore store;
    #endregion

    public ExclusionResolver(IExclusionStore store)
    {
        this.store = store;
    }

    #region Public Methods
    public Task<ExclusionList> ResolveAsync(IEnumerable<string> extraPaths, CancellationToken cancellationToken)
    {
        return Task.FromResult(new ExclusionList(extraPaths.Concat(store.Load())));
    }
    #endregion
}
