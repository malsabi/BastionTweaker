using Bastion.Core.Interfaces;
using Bastion.Core.Models;

namespace Bastion.Tests.Doubles;

/// <summary>
/// Returns a prepared scan and clean run. A scan can be held open until cancelled.
/// </summary>
public sealed class FakeCleaningEngine : ICleaningEngine
{
    #region Properties
    public CleanScanResult? NextScan { get; set; }

    public CleanRun? NextRun { get; set; }

    public Exception? ScanFailure { get; set; }

    /// <summary>
    /// When set, a scan waits for cancellation instead of finishing.
    /// </summary>
    public bool HoldScanUntilCancelled { get; set; }

    public int ScanCount { get; private set; }

    public List<CleanScanResult> Cleaned { get; } = [];

    /// <summary>
    /// Whether each clean asked for the component store's cleanup, in order.
    /// </summary>
    public List<bool> ComponentStoreChoices { get; } = [];
    #endregion

    #region Public Methods
    public async Task<CleanScanResult> ScanAsync(IProgress<StorageScanProgress>? progress, CancellationToken cancellationToken)
    {
        ScanCount++;

        if (HoldScanUntilCancelled)
            await Task.Delay(Timeout.Infinite, cancellationToken);

        if (ScanFailure != null)
            throw ScanFailure;

        return NextScan ?? throw new InvalidOperationException("No scan was prepared.");
    }

    public Task<CleanRun> CleanAsync(CleanScanResult scan, bool includeComponentStore, CancellationToken cancellationToken)
    {
        Cleaned.Add(scan);
        ComponentStoreChoices.Add(includeComponentStore);
        return Task.FromResult(NextRun ?? throw new InvalidOperationException("No run was prepared."));
    }
    #endregion
}
