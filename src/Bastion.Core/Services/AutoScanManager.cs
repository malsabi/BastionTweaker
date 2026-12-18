using Bastion.Core.Enums;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;

namespace Bastion.Core.Services;

/// <summary>
/// Saves the automatic scan choices and keeps the scheduled tasks in step with them.
///
/// A task is created only while Bastion runs from its installed folder and the installed
/// agent matches the build's file list: a task with highest privileges that started a
/// program from a folder a normal process can change would let any program gain
/// administrator rights. Turning scans off always works and removes the tasks.
/// </summary>
public sealed class AutoScanManager
{
    #region Fields
    private readonly ISettingsStore settingsStore;
    private readonly IAutoScanScheduler scheduler;
    private readonly IInstallLocation installLocation;
    #endregion

    public AutoScanManager(ISettingsStore settingsStore, IAutoScanScheduler scheduler, IInstallLocation installLocation)
    {
        this.settingsStore = settingsStore;
        this.scheduler = scheduler;
        this.installLocation = installLocation;
    }

    #region Public Methods
    public AutoScanSettings Read()
    {
        AppSettings settings = settingsStore.Load();
        return new AutoScanSettings(settings.ScanAtSignIn, settings.ScanWeekly, settings.CleanSafeItemsAutomatically);
    }

    /// <summary>
    /// True when scans can be turned on from this copy of Bastion.
    /// </summary>
    public bool CanSchedule()
    {
        return installLocation.IsRunningInstalled();
    }

    public AutoScanSaveResult Save(AutoScanSettings choices)
    {
        if (choices.ScanAtSignIn || choices.ScanWeekly)
        {
            if (!installLocation.IsRunningInstalled())
                return AutoScanSaveResult.NeedsInstall;

            if (installLocation.FindAgentProblem() != null)
                return AutoScanSaveResult.AgentNotVerified;
        }

        try
        {
            Apply(AutoScanTrigger.SignIn, choices.ScanAtSignIn);
            Apply(AutoScanTrigger.Weekly, choices.ScanWeekly);
        }
        catch (InvalidOperationException)
        {
            return AutoScanSaveResult.Failed;
        }
        catch (UnauthorizedAccessException)
        {
            return AutoScanSaveResult.Failed;
        }

        settingsStore.Save(settingsStore.Load() with { ScanAtSignIn = choices.ScanAtSignIn, ScanWeekly = choices.ScanWeekly, CleanSafeItemsAutomatically = choices.CleanSafeItems });
        return AutoScanSaveResult.Saved;
    }

    /// <summary>
    /// Removes both tasks and turns the scans off, as uninstalling does.
    /// </summary>
    public void RemoveAll()
    {
        scheduler.Remove(AutoScanTrigger.SignIn);
        scheduler.Remove(AutoScanTrigger.Weekly);
        settingsStore.Save(settingsStore.Load() with { ScanAtSignIn = false, ScanWeekly = false });
    }
    #endregion

    #region Private Methods
    private void Apply(AutoScanTrigger trigger, bool on)
    {
        if (on)
        {
            scheduler.Register(trigger);
        }
        else
        {
            scheduler.Remove(trigger);
        }
    }
    #endregion
}
