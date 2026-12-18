using Bastion.Core.Enums;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;
using Bastion.Presentation.Constants;
using Bastion.Presentation.Interfaces;

namespace Bastion.App.SampleData;

/// <summary>
/// Installing and automatic scans on the fictional PC: Bastion is not installed, Install
/// says that sample data mode installs nothing, and scheduled tasks live in memory.
/// </summary>
public sealed class SampleInstall : IInstallLocation, IAppInstaller, IAutoScanScheduler
{
    #region Fields
    private readonly ILocalizedStrings strings;
    private readonly HashSet<AutoScanTrigger> registered = [];
    #endregion

    #region Properties
    public string InstalledFolder
    {
        get
        {
            return @"C:\Program Files\Bastion Tweaker";
        }
    }
    #endregion

    public SampleInstall(ILocalizedStrings strings)
    {
        this.strings = strings;
    }

    #region Public Methods
    public bool IsInstalled()
    {
        return false;
    }

    public bool IsRunningInstalled()
    {
        return false;
    }

    public string? FindAgentProblem()
    {
        return null;
    }

    public bool CanInstall()
    {
        return true;
    }

    public InstallOutcome Install()
    {
        return new InstallOutcome(InstallResult.Refused, strings.GetString(StringKeys.SampleInstallRefused));
    }

    public bool IsRegistered(AutoScanTrigger trigger)
    {
        return registered.Contains(trigger);
    }

    public void Register(AutoScanTrigger trigger)
    {
        registered.Add(trigger);
    }

    public void Remove(AutoScanTrigger trigger)
    {
        registered.Remove(trigger);
    }
    #endregion
}
