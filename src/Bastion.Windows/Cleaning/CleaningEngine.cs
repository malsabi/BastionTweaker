using Bastion.Core.Enums;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;
using Bastion.Core.Services;

namespace Bastion.Windows.Cleaning;

/// <summary>
/// The app's scan and clean, run in-process. Cleaning touches only build output, the
/// NuGet download cache, temporary folders and, when asked for, the component store
/// through Windows' own cleanup.
///
/// Flow: scan every category but the component store with the saved build folders and
/// exclusions, plan from that report and journal the plan. The component store is
/// measured on its own, only when asked, and the last measurement is kept. Clean now
/// plans again from the same report, with the measurement when the component store is
/// included, so files that turned 24 hours old or lost their evidence are judged at that
/// moment, applies the plan, where the executor checks every item again, and journals the
/// run.
/// </summary>
public sealed class CleaningEngine : ICleaningEngine
{
    #region Constants
    private const string NotMeasuredMessage = "DISM gave no measurement of the component store.";
    #endregion

    #region Fields
    private readonly StorageScanner scanner;
    private readonly StorageScanner componentStoreScanner;
    private readonly ICleanPlanner planner;
    private readonly ICleanPlanStore planStore;
    private readonly IComponentStoreMeasurementStore measurementStore;
    private readonly ICleanExecutor executor;
    private readonly ICleanJournal journal;
    private readonly ExclusionResolver exclusionResolver;
    private readonly ISettingsStore settingsStore;
    private readonly TimeProvider timeProvider;
    #endregion

    public CleaningEngine(StorageScanner scanner, IEnumerable<IStorageDetector> detectors, IStorageLocationsProvider locationsProvider, IElevationService elevationService, ICleanPlanner planner, ICleanPlanStore planStore, IComponentStoreMeasurementStore measurementStore, ICleanExecutor executor, ICleanJournal journal, ExclusionResolver exclusionResolver, ISettingsStore settingsStore, TimeProvider timeProvider)
    {
        this.scanner = scanner;
        componentStoreScanner = new StorageScanner(detectors.Where(detector => detector.Category == StorageCategory.ComponentStore), locationsProvider, elevationService);
        this.planner = planner;
        this.planStore = planStore;
        this.measurementStore = measurementStore;
        this.executor = executor;
        this.journal = journal;
        this.exclusionResolver = exclusionResolver;
        this.settingsStore = settingsStore;
        this.timeProvider = timeProvider;
    }

    #region Public Methods
    public async Task<CleanScanResult> ScanAsync(IProgress<StorageScanProgress>? progress, CancellationToken cancellationToken)
    {
        DateTimeOffset startedAt = timeProvider.GetUtcNow();
        ExclusionList exclusions = await exclusionResolver.ResolveAsync([], cancellationToken);
        StorageScanRequest request = new StorageScanRequest { BuildRoots = settingsStore.Load().BuildFolders, Exclusions = exclusions.Paths };
        StorageScanReport report = await scanner.ScanAsync(request, progress, cancellationToken);
        CleanPlan plan = await planner.CreatePlanAsync(report, request, cancellationToken);

        planStore.Save(plan);
        journal.Write(new CleanRun { Id = NewRunId(), Mode = CleanMode.Plan, Outcome = CleanOutcome.Planned, StartedAt = startedAt, FinishedAt = timeProvider.GetUtcNow(), PlanId = plan.Id, Plan = plan });

        return new CleanScanResult { Request = request, Report = report, Plan = plan };
    }

    public ComponentStoreMeasurement? LoadComponentStoreMeasurement()
    {
        return measurementStore.Load();
    }

    public async Task<ComponentStoreMeasurement> MeasureComponentStoreAsync(CancellationToken cancellationToken)
    {
        StorageScanReport report = await componentStoreScanner.ScanAsync(new StorageScanRequest { MeasureComponentStore = true }, null, cancellationToken);
        StorageFinding? finding = report.Findings.FirstOrDefault(IsComponentStoreCleanup);

        if (finding == null)
            throw new InvalidOperationException(report.Issues.Count > 0 ? report.Issues[0].Message : NotMeasuredMessage);

        ComponentStoreMeasurement measurement = new ComponentStoreMeasurement { Finding = finding, MeasuredAt = timeProvider.GetUtcNow() };
        measurementStore.Save(measurement);
        return measurement;
    }

    public async Task<CleanRun> CleanAsync(CleanScanResult scan, ComponentStoreMeasurement? componentStore, CancellationToken cancellationToken)
    {
        StorageScanRequest request = new StorageScanRequest { BuildRoots = scan.Request.BuildRoots, Exclusions = scan.Request.Exclusions, IncludeComponentStoreCleanup = componentStore != null };
        StorageScanReport report = WithComponentStore(scan.Report, componentStore);
        CleanPlan plan = await planner.CreatePlanAsync(report, request, cancellationToken);
        planStore.Save(plan);

        CleanRun run = await executor.ApplyAsync(plan, scan.Request.Exclusions, cancellationToken);
        journal.Write(run);
        return run;
    }
    #endregion

    #region Static Methods
    /// <summary>
    /// The scan's report with the measured component store in place of any it held.
    /// </summary>
    private static StorageScanReport WithComponentStore(StorageScanReport report, ComponentStoreMeasurement? componentStore)
    {
        if (componentStore == null)
            return report;

        return new StorageScanReport
        {
            StartedAt = report.StartedAt,
            Elapsed = report.Elapsed,
            IsElevated = report.IsElevated,
            Totals = report.Totals,
            Findings = [.. report.Findings.Where(finding => finding.Category != StorageCategory.ComponentStore), componentStore.Finding],
            Issues = report.Issues
        };
    }

    private static bool IsComponentStoreCleanup(StorageFinding finding)
    {
        return finding.Category == StorageCategory.ComponentStore && finding.Action == StorageAction.Compact;
    }

    private static string NewRunId()
    {
        return Guid.NewGuid().ToString("N");
    }
    #endregion
}
