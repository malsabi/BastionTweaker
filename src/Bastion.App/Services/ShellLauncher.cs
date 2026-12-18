using System.Diagnostics;
using Bastion.Presentation.Interfaces;

namespace Bastion.App.Services;

/// <summary>
/// Opens File Explorer at an item, selected. When the item is gone, the nearest folder
/// that still exists is opened instead.
/// </summary>
public sealed class ShellLauncher : IShellLauncher
{
    #region Constants
    private const string ExplorerFileName = "explorer.exe";
    #endregion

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

        using Process? explorer = Process.Start(new ProcessStartInfo { FileName = ExplorerFileName, Arguments = arguments, UseShellExecute = false });
    }
    #endregion
}
