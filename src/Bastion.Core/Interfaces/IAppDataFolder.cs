namespace Bastion.Core.Interfaces;

/// <summary>
/// Where Bastion keeps its own data, such as clean plans and the journal. On Windows this
/// is %LOCALAPPDATA%\Bastion; tests use a temporary folder.
/// </summary>
public interface IAppDataFolder
{
    /// <summary>
    /// Returns the full path of the named subfolder, creating it when needed.
    /// </summary>
    public string GetFolder(string name);
}
