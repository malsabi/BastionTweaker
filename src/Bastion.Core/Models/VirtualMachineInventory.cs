namespace Bastion.Core.Models;

/// <summary>
/// Where virtual machine files may be, gathered from Hyper-V and VMware settings.
/// </summary>
public sealed class VirtualMachineInventory
{
    #region Properties
    /// <summary>
    /// Folders to search for virtual disks and checkpoints.
    /// </summary>
    public IReadOnlyList<string> SearchRoots { get; init; } = [];

    /// <summary>
    /// Disk files a hypervisor reported directly.
    /// </summary>
    public IReadOnlyList<string> KnownDiskPaths { get; init; } = [];

    /// <summary>
    /// English sentences describing what could not be read.
    /// </summary>
    public IReadOnlyList<string> Issues { get; init; } = [];
    #endregion
}
