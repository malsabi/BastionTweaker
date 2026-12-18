using System.Security.AccessControl;
using Bastion.Windows.Security;

namespace Bastion.Windows.Install;

/// <summary>
/// The installed folder as Windows keeps it: created with the administrators-only access
/// list, so nothing a normal process runs can change what the scheduled tasks start.
/// </summary>
public sealed class AdministratorsOnlyFolderFactory : ISecuredFolderFactory
{
    #region Public Methods
    public void Create(string path)
    {
        DirectorySecurity security = AdministratorsOnlyPolicy.CreateSecurity();
        new DirectoryInfo(path).Create(security);
    }

    public void Verify(string path)
    {
        TrustedDataFolder.Verify(path);
    }

    public void Remove(string path)
    {
        // A recursive delete removes a link inside the folder without going into it.
        if (Directory.Exists(path))
            Directory.Delete(path, true);
    }
    #endregion
}
