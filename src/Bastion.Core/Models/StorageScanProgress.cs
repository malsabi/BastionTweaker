using Bastion.Core.Enums;

namespace Bastion.Core.Models;

/// <summary>
/// Reported each time a detector finishes during a storage scan.
/// </summary>
public sealed class StorageScanProgress
{
    #region Properties
    /// <summary>
    /// The category whose detector just finished.
    /// </summary>
    public required StorageCategory Category { get; init; }

    /// <summary>
    /// Number of detectors finished so far, including this one.
    /// </summary>
    public int CompletedCount { get; init; }

    /// <summary>
    /// Number of detectors in the scan.
    /// </summary>
    public int TotalCount { get; init; }
    #endregion
}
