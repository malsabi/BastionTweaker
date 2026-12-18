namespace Bastion.Core.Interfaces;

/// <summary>
/// Where Bastion is installed for all users, and whether this copy runs from there.
/// </summary>
public interface IInstallLocation
{
    /// <summary>
    /// Program Files\Bastion Tweaker.
    /// </summary>
    public string InstalledFolder { get; }

    /// <summary>
    /// Bastion is installed and its folder lets only administrators write.
    /// </summary>
    public bool IsInstalled();

    /// <summary>
    /// This copy runs from the installed folder.
    /// </summary>
    public bool IsRunningInstalled();
}
