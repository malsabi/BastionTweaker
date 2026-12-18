using Bastion.Core.Models;

namespace Bastion.Core.Interfaces;

/// <summary>
/// Scans and cleans for the app, in its own process.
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
    /// applies it and records the run in the journal. The component store's standard
    /// cleanup is included only when <paramref name="includeComponentStore"/> is true, and
    /// then runs after everything else.
    /// </summary>
    public Task<CleanRun> CleanAsync(CleanScanResult scan, bool includeComponentStore, CancellationToken cancellationToken);
}
