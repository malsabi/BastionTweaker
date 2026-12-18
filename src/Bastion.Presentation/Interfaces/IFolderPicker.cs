namespace Bastion.Presentation.Interfaces;

/// <summary>
/// Asks the user to choose a folder or a file.
/// </summary>
public interface IFolderPicker
{
    /// <summary>
    /// Returns the chosen folder's full path, or null when the picker was closed.
    /// </summary>
    public Task<string?> PickFolderAsync();

    /// <summary>
    /// Returns the chosen file's full path, or null when the picker was closed.
    /// </summary>
    public Task<string?> PickFileAsync();
}
