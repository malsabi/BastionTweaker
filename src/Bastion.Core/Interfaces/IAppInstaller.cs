using Bastion.Core.Models;

namespace Bastion.Core.Interfaces;

/// <summary>
/// Installs Bastion Tweaker for all users, from inside the app.
/// </summary>
public interface IAppInstaller
{
    /// <summary>
    /// True when this copy can install: it carries its build's file list and is not the
    /// installed copy.
    /// </summary>
    public bool CanInstall();

    public InstallOutcome Install();
}
