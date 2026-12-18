namespace Bastion.Core.Interfaces;

public interface IShortcutReader
{
    /// <summary>
    /// The path a .lnk shortcut points to, or null when it cannot be read.
    /// </summary>
    public string? GetTarget(string shortcutPath);
}
