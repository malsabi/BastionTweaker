using System.Runtime.InteropServices;
using Bastion.Core.Interfaces;

namespace Bastion.Windows.Startup;

/// <summary>
/// Reads where a .lnk shortcut points through the Windows Script Host shell object.
/// </summary>
public sealed class ShellShortcutReader : IShortcutReader
{
    #region Constants
    private const string ProgId = "WScript.Shell";
    #endregion

    #region Public Methods
    public string? GetTarget(string shortcutPath)
    {
        try
        {
            Type? type = Type.GetTypeFromProgID(ProgId);

            if (type == null)
                return null;

            dynamic shell = Activator.CreateInstance(type)!;
            dynamic shortcut = shell.CreateShortcut(shortcutPath);
            string target = shortcut.TargetPath;
            return string.IsNullOrWhiteSpace(target) ? null : target;
        }
        catch (COMException)
        {
            return null;
        }
    }
    #endregion
}
