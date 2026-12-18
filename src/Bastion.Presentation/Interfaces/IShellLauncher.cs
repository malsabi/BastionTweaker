namespace Bastion.Presentation.Interfaces;

/// <summary>
/// Hands paths to Windows.
/// </summary>
public interface IShellLauncher
{
    /// <summary>
    /// Opens the folder that holds the path in File Explorer, with the item selected.
    /// </summary>
    public void ShowInFolder(string path);
}
