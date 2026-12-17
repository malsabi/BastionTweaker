using Bastion.Core.Models;

namespace Bastion.Core.Interfaces;

/// <summary>
/// Applies a clean plan. Every item is checked again when it is deleted; anything that
/// no longer meets the rules is skipped and recorded instead.
/// </summary>
public interface ICleanExecutor
{
    /// <summary>
    /// Deletes what the plan lists and returns the record of the run. A plan older than
    /// ten minutes is refused without deleting anything. Nothing inside the plan's
    /// exclusions, the given ones or the kept exclusion list is deleted.
    /// </summary>
    public Task<CleanRun> ApplyAsync(CleanPlan plan, IReadOnlyList<string> exclusions, CancellationToken cancellationToken);
}
