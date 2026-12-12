using System.Management;
using System.Text.RegularExpressions;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;
using Microsoft.Win32;

namespace Bastion.Windows.Storage.Sources;

/// <summary>
/// Gathers where virtual machine files are. For Hyper-V: the default folders from the
/// registry and, when the Hyper-V WMI provider answers, every attached disk. For VMware:
/// each profile's default VM folder and the folders of the VMs in its inventory.
/// </summary>
public sealed partial class HypervisorInventory : IVirtualMachineInventory
{
    #region Constants
    private const string HyperVNamespace = @"root\virtualization\v2";
    private const string HyperVDiskQuery = "SELECT HostResource FROM Msvm_StorageAllocationSettingData WHERE ResourceType = 31";
    private const string HyperVKeyPath = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Virtualization";
    private const string VMwareSettingsFolder = @"AppData\Roaming\VMware";
    private const string VMwarePreferencesFile = "preferences.ini";
    private const string VMwareInventoryFile = "inventory.vmls";
    private const string VMwareDefaultFolder = @"Documents\Virtual Machines";
    private const string VMwareDefaultPathKey = "prefvmx.defaultVMPath";
    private const string VMwareConfigSuffix = ".config";
    #endregion

    #region Public Methods
    public Task<VirtualMachineInventory> GetInventoryAsync(StorageLocations locations, CancellationToken cancellationToken)
    {
        return Task.Run(() => GetInventory(locations), cancellationToken);
    }
    #endregion

    #region Private Methods
    private static VirtualMachineInventory GetInventory(StorageLocations locations)
    {
        List<string> roots = [];
        List<string> knownDisks = [];
        List<string> issues = [];

        roots.Add(Path.Join(locations.ProgramData, @"Microsoft\Windows\Virtual Hard Disks"));
        roots.Add(Path.Join(locations.SystemDrive, @"Users\Public\Documents\Hyper-V\Virtual hard disks"));
        AddIfPresent(roots, RegistryValues.ReadString(RegistryHive.LocalMachine, RegistryView.Registry64, HyperVKeyPath, "DefaultVirtualHardDiskPath"));
        AddIfPresent(roots, RegistryValues.ReadString(RegistryHive.LocalMachine, RegistryView.Registry64, HyperVKeyPath, "DefaultExternalDataRoot"));
        AddHyperVDisks(roots, knownDisks, issues);

        foreach (UserProfileLocation profile in locations.UserProfiles)
        {
            AddVMwareFolders(profile, roots);
        }

        return new VirtualMachineInventory { SearchRoots = roots, KnownDiskPaths = knownDisks, Issues = issues };
    }

    private static void AddHyperVDisks(List<string> roots, List<string> knownDisks, List<string> issues)
    {
        try
        {
            using ManagementObjectSearcher searcher = new ManagementObjectSearcher(HyperVNamespace, HyperVDiskQuery);
            using ManagementObjectCollection results = searcher.Get();

            foreach (ManagementBaseObject result in results)
            {
                using (result)
                {
                    if (result["HostResource"] is not string[] hostResources)
                        continue;

                    foreach (string diskPath in hostResources.Where(Path.IsPathFullyQualified))
                    {
                        knownDisks.Add(diskPath);
                        AddIfPresent(roots, Path.GetDirectoryName(diskPath));
                    }
                }
            }
        }
        catch (ManagementException exception) when (exception.ErrorCode == ManagementStatus.InvalidNamespace || exception.ErrorCode == ManagementStatus.InvalidClass)
        {
            // Hyper-V is not installed; there is nothing more to find.
        }
        catch (ManagementException exception) when (exception.ErrorCode == ManagementStatus.AccessDenied)
        {
            issues.Add("Listing Hyper-V disks needs administrator rights; only the default Hyper-V folders and the folders of known disks were searched.");
        }
        catch (UnauthorizedAccessException)
        {
            issues.Add("Listing Hyper-V disks needs administrator rights; only the default Hyper-V folders and the folders of known disks were searched.");
        }
    }

    private static void AddVMwareFolders(UserProfileLocation profile, List<string> roots)
    {
        string settingsFolder = Path.Join(profile.ProfilePath, VMwareSettingsFolder);
        roots.Add(Path.Join(profile.ProfilePath, VMwareDefaultFolder));

        foreach (KeyValuePair<string, string> setting in ReadVMwareSettings(Path.Join(settingsFolder, VMwarePreferencesFile)))
        {
            if (string.Equals(setting.Key, VMwareDefaultPathKey, StringComparison.OrdinalIgnoreCase))
                AddIfPresent(roots, setting.Value);
        }

        foreach (KeyValuePair<string, string> setting in ReadVMwareSettings(Path.Join(settingsFolder, VMwareInventoryFile)))
        {
            if (setting.Key.EndsWith(VMwareConfigSuffix, StringComparison.OrdinalIgnoreCase) && Path.IsPathFullyQualified(setting.Value))
                AddIfPresent(roots, Path.GetDirectoryName(setting.Value));
        }
    }
    #endregion

    #region Static Methods
    private static void AddIfPresent(List<string> roots, string? folder)
    {
        if (!string.IsNullOrWhiteSpace(folder) && Path.IsPathFullyQualified(folder))
            roots.Add(folder);
    }

    /// <summary>
    /// Reads VMware settings lines of the form key = "value".
    /// </summary>
    private static IEnumerable<KeyValuePair<string, string>> ReadVMwareSettings(string filePath)
    {
        foreach (string line in FolderListing.ReadLines(filePath))
        {
            Match match = VMwareSettingPattern().Match(line);

            if (match.Success)
                yield return new KeyValuePair<string, string>(match.Groups["key"].Value, match.Groups["value"].Value);
        }
    }

    [GeneratedRegex(@"^\s*(?<key>[^=\s]+)\s*=\s*""(?<value>[^""]*)""", RegexOptions.CultureInvariant)]
    private static partial Regex VMwareSettingPattern();
    #endregion
}
