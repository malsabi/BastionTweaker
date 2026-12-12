using Bastion.Core.Interfaces;

namespace Bastion.Windows.Cleaning;

/// <summary>
/// Bastion's data folder for the current user: %LOCALAPPDATA%\Bastion.
/// </summary>
public sealed class LocalAppDataFolder : IAppDataFolder
{
    #region Constants
    private const string ProductFolderName = "Bastion";
    #endregion

    #region Public Methods
    public string GetFolder(string name)
    {
        string path = Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ProductFolderName, name);
        Directory.CreateDirectory(path);
        return path;
    }
    #endregion
}
