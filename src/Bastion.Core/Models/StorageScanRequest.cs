namespace Bastion.Core.Models;

/// <summary>
/// Choices the caller makes for one storage scan.
/// </summary>
public sealed class StorageScanRequest
{
    #region Properties
    /// <summary>
    /// Folders searched for build output. When empty, each user profile's "source"
    /// folder is used.
    /// </summary>
    public IReadOnlyList<string> BuildRoots { get; init; } = [];
    #endregion
}
