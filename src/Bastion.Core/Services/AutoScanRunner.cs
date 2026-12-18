using Bastion.Core.Enums;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;

namespace Bastion.Core.Services;

/// <summary>
/// One automatic scan, as the scheduled task runs it from the installed agent.
///
/// Flow: refuse unless running from the installed folder; stop when this trigger's scan
/// is off; at sign-in, delete what Unlock queued for the next restart (each judged again);
/// compare applied tweaks with the machine; scan every category but the component store,
/// which automatic scans never measure or clean; clean the safe items only when "Clean
/// safe items automatically" is on, through the same plan and apply path as Clean now,
/// again without the component store; keep the summary for the notification.
/// </summary>
public sealed class AutoScanRunner
{
    #region Fields
    private readonly ICleaningEngine engine;
    private readonly ISettingsStore settingsStore;
    private readonly IInstallLocation installLocation;
    private readonly UnlockManager unlockManager;
    private readonly TweakManager tweakManager;
    private readonly IAutoScanSummaryStore summaryStore;
    private readonly TimeProvider timeProvider;
    #endregion

    public AutoScanRunner(ICleaningEngine engine, ISettingsStore settingsStore, IInstallLocation installLocation, UnlockManager unlockManager, TweakManager tweakManager, IAutoScanSummaryStore summaryStore, TimeProvider timeProvider)
    {
        this.engine = engine;
        this.settingsStore = settingsStore;
        this.installLocation = installLocation;
        this.unlockManager = unlockManager;
        this.tweakManager = tweakManager;
        this.summaryStore = summaryStore;
        this.timeProvider = timeProvider;
    }

    #region Public Methods
    public async Task<AutoScanRun> RunAsync(AutoScanTrigger trigger, CancellationToken cancellationToken)
    {
        if (!installLocation.IsRunningInstalled())
            return new AutoScanRun(AutoScanRunResult.NotInstalled, null);

        AppSettings settings = settingsStore.Load();
        bool turnedOn = trigger == AutoScanTrigger.SignIn ? settings.ScanAtSignIn : settings.ScanWeekly;

        if (!turnedOn)
            return new AutoScanRun(AutoScanRunResult.TurnedOff, null);

        int deleted = trigger == AutoScanTrigger.SignIn ? unlockManager.DeletePending() : 0;
        IReadOnlyList<TweakStatus> drifted = await tweakManager.FindDriftAsync(cancellationToken);
        CleanScanResult scan = await engine.ScanAsync(null, cancellationToken);
        long reviewBytes = scan.Report.Findings.Where(finding => finding.Safety == StorageSafety.Review).Sum(finding => finding.SizeOnDisk);
        CleanRun? run = null;

        if (settings.CleanSafeItemsAutomatically && scan.Plan.Items.Count > 0)
            run = await engine.CleanAsync(scan, null, cancellationToken);

        AutoScanSummary summary = new AutoScanSummary
        {
            Trigger = trigger,
            FinishedAt = timeProvider.GetUtcNow(),
            SafeBytes = scan.Plan.TotalSizeOnDisk,
            ReviewBytes = reviewBytes,
            Cleaned = run != null,
            CleanedBytes = run?.BytesFreed ?? 0,
            ResetTweakCount = drifted.Count,
            DeletedAtSignIn = deleted
        };

        summaryStore.Save(summary);
        return new AutoScanRun(AutoScanRunResult.Done, summary);
    }
    #endregion
}
