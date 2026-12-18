using Bastion.Core.Models;

namespace Bastion.Core.Interfaces;

/// <summary>
/// Scans and cleans for the app, in its own process and with the user's own rights.
/// </summary>
public interface ICleaningEngine
{
    /// <summary>
    /// Scans every storage category with the saved build folders and exclusions, plans
    /// what a clean would delete and records the plan in the journal. Nothing is deleted.
    /// </summary>
    public Task<CleanScanResult> ScanAsync(IProgress<StorageScanProgress>? progress, CancellationToken cancellationToken);

    /// <summary>
    /// Makes a fresh plan from the scan's report, so ages and evidence are judged now,
    /// applies it and records the run in the journal.
    /// </summary>
    public Task<CleanRun> CleanAsync(CleanScanResult scan, CancellationToken cancellationToken);
}
