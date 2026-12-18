namespace Bastion.Windows.Install;

/// <summary>
/// Creates, checks and removes the installed folder. On Windows the folder is created
/// with an access list that lets only administrators and SYSTEM write; tests use plain
/// folders.
/// </summary>
public interface ISecuredFolderFactory
{
    /// <summary>
    /// Creates the folder with its access list before anything is written into it.
    /// </summary>
    public void Create(string path);

    /// <summary>
    /// Throws <see cref="Security.TrustedStorageException"/> when the folder is a link or a
    /// non-administrator can write to it.
    /// </summary>
    public void Verify(string path);

    /// <summary>
    /// Removes the folder and everything in it, removing links without following them.
    /// </summary>
    public void Remove(string path);
}
