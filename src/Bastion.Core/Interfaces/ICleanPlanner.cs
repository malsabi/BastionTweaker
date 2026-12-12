using Bastion.Core.Models;

namespace Bastion.Core.Interfaces;

/// <summary>
/// Builds a clean plan from the safe storage findings only: build output, the NuGet HTTP
/// cache and the current user's temporary files. It deletes nothing.
/// </summary>
public interface ICleanPlanner
{
    public Task<CleanPlan> CreatePlanAsync(StorageScanRequest request, CancellationToken cancellationToken);
}
