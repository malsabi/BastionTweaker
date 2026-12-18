using System.Management;
using Bastion.Core.Interfaces;

namespace Bastion.Windows.Unlock;

/// <summary>
/// Finds holders with the Restart Manager first, then by listing open handles for anything
/// it misses. A process found only by its handles that hosts services is shown as those
/// services, so they are stopped through the service manager and never ended.
/// </summary>
public sealed class WindowsHolderFinder : IHolderFinder
{
    #region Constants
    private const int MostFolderFiles = 1000;
    #endregion

    #region Static Fields
    private static readonly TimeSpan handleScanLimit = TimeSpan.FromSeconds(15);
    #endregion

    #region Public Methods
    public async Task<IReadOnlyList<IHeldProcess>> FindAsync(string finalPath, bool isFolder, CancellationToken cancellationToken)
    {
        return await Task.Run(() => Find(finalPath, isFolder, cancellationToken), cancellationToken);
    }
    #endregion

    #region Static Methods
    private static List<IHeldProcess> Find(string finalPath, bool isFolder, CancellationToken cancellationToken)
    {
        List<IHeldProcess> holders = [];
        HashSet<int> found = [];

        foreach (RestartManagerHolder holder in RestartManagerHolders.Find(isFolder ? ListFiles(finalPath) : [finalPath]))
        {
            WindowsHeldProcess? process = WindowsHeldProcess.Open(holder.ProcessId, holder.StartTime, holder.Name, holder.ServiceName, holder.IsCritical);

            if (process == null)
                continue;

            holders.Add(process);
            found.Add(holder.ProcessId);
        }

        foreach (int processId in OpenHandleScanner.Find(finalPath, isFolder, handleScanLimit, cancellationToken))
        {
            if (found.Contains(processId))
                continue;

            List<(string Name, string DisplayName)> services = ServicesIn(processId);

            if (services.Count == 0)
            {
                WindowsHeldProcess? process = WindowsHeldProcess.Open(processId, null, null, null, false);

                if (process != null)
                    holders.Add(process);

                continue;
            }

            foreach ((string name, string displayName) in services)
            {
                WindowsHeldProcess? process = WindowsHeldProcess.Open(processId, null, displayName, name, false);

                if (process != null)
                    holders.Add(process);
            }
        }

        return holders;
    }

    /// <summary>
    /// Files inside the folder, without following links, for the Restart Manager.
    /// </summary>
    private static List<string> ListFiles(string folder)
    {
        System.IO.EnumerationOptions options = new System.IO.EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = true };

        try
        {
            return Directory.EnumerateFiles(folder, "*", options).Take(MostFolderFiles).ToList();
        }
        catch (IOException)
        {
            return [];
        }
        catch (UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static List<(string Name, string DisplayName)> ServicesIn(int processId)
    {
        List<(string, string)> services = [];

        try
        {
            using ManagementObjectSearcher searcher = new ManagementObjectSearcher($"SELECT Name, DisplayName FROM Win32_Service WHERE ProcessId = {processId}");

            foreach (ManagementBaseObject service in searcher.Get())
            {
                using (service)
                {
                    if (service["Name"] is string name)
                        services.Add((name, service["DisplayName"] as string ?? name));
                }
            }
        }
        catch (ManagementException)
        {
            // Without the service list the process is shown as a process.
        }

        return services;
    }
    #endregion
}
