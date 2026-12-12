using Bastion.Core.Enums;
using Bastion.Core.Models;

namespace Bastion.Core.Interfaces;

/// <summary>
/// Finds one category of storage. Every detector only reads: it must not delete,
/// move or change anything. The scanner runs all detectors and applies the
/// protected-folder rules to whatever they report.
/// </summary>
public interface IStorageDetector
{
    /// <summary>
    /// The category of every finding this detector returns.
    /// </summary>
    public StorageCategory Category { get; }

    /// <summary>
    /// Looks for the category's storage in the given locations. Problems that stop
    /// only part of the work are returned as issues; an exception means nothing
    /// could be checked.
    /// </summary>
    public Task<StorageDetectorResult> DetectAsync(StorageLocations locations, CancellationToken cancellationToken);
}
