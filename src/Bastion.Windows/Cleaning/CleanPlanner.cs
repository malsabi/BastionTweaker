using Bastion.Core.Interfaces;
using Bastion.Core.Models;

namespace Bastion.Windows.Cleaning;

/// <summary>
/// Builds clean plans from the safe storage findings.
/// </summary>
public sealed class CleanPlanner : ICleanPlanner
{
    #region Public Methods
    public Task<CleanPlan> CreatePlanAsync(StorageScanRequest request, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }
    #endregion
}
