namespace Bastion.Core.Models;

/// <summary>
/// One file found by the disk map, with both of its sizes.
/// </summary>
public sealed class DiskMapFile
{
    #region Properties
    /// <summary>
    /// Full path of the file.
    /// </summary>
    public required string Path { get; init; }

    /// <summary>
    /// Length of the file, in bytes.
    /// </summary>
    public long LogicalSize { get; init; }

    /// <summary>
    /// Clusters allocated to the file, in bytes.
    /// </summary>
    public long AllocatedSize { get; init; }

    /// <summary>
    /// When the file was last written.
    /// </summary>
    public DateTimeOffset LastWriteTime { get; init; }
    #endregion
}
