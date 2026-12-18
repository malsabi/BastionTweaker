namespace Bastion.Windows.Install;

/// <summary>
/// What makes the installed copy appear in Windows: the Start menu shortcut, the entry
/// in Installed apps with its uninstaller, and what the notification's Open button starts.
/// </summary>
public interface IInstallRegistration
{
    public void Register(string installedFolder);

    public void Unregister();
}
