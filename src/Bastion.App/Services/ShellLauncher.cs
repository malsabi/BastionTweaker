using System.Diagnostics;
using Bastion.Presentation.Interfaces;
using Bastion.Windows.Processes;

namespace Bastion.App.Services;

/// <summary>
/// Opens File Explorer at an item, selected. When the item is gone, the nearest folder
/// that still exists is opened instead. Bastion runs as administrator, so Explorer is
/// started with the signed-in user's own rights; if those cannot be had, Explorer is
/// started as before and hands the window to the running desktop, which has them.
/// </summary>
public sealed class ShellLauncher : IShellLauncher
{
    #region Constants
    private const string ExplorerFileName = "explorer.exe";
    #endregion

    #region Fields
    private readonly UserRightsLauncher launcher;
    #endregion

    public ShellLauncher(UserRightsLauncher launcher)
    {
        this.launcher = launcher;
    }

    #region Public Methods
    public void ShowInFolder(string path)
    {
        string arguments;

        if (File.Exists(path) || Directory.Exists(path))
        {
            arguments = $"/select,\"{path}\"";
        }
        else
        {
            string? folder = Path.GetDirectoryName(path);

            while (folder != null && !Directory.Exists(folder))
                folder = Path.GetDirectoryName(folder);

            if (folder == null)
                return;

            arguments = $"\"{folder}\"";
        }

        try
        {
            launcher.Start(ExplorerFileName, arguments);
        }
        catch (UserRightsUnavailableException)
        {
            using Process? explorer = Process.Start(new ProcessStartInfo { FileName = ExplorerFileName, Arguments = arguments, UseShellExecute = false });
        }
    }
    #endregion
}
