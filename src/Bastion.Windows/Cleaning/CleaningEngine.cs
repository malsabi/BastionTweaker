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
/// Flow: scan every category with the saved build folders and exclusions, plan from that
/// report and journal the plan. Clean now plans again from the same report, so files
/// that turned 24 hours old or lost their evidence are judged at that moment, applies the
/// plan, where the executor checks every item again, and journals the run.
/// </summary>
public sealed class CleaningEngine : ICleaningEngine
{
    #region Fields
    private readonly StorageScanner scanner;
    private readonly ICleanPlanner planner;
    private readonly ICleanPlanStore planStore;
    private readonly ICleanExecutor executor;
    private readonly ICleanJournal journal;
    private readonly ExclusionResolver exclusionResolver;
    private readonly ISettingsStore settingsStore;
    private readonly TimeProvider timeProvider;
    #endregion

    public CleaningEngine(StorageScanner scanner, ICleanPlanner planner, ICleanPlanStore planStore, ICleanExecutor executor, ICleanJournal journal, ExclusionResolver exclusionResolver, ISettingsStore settingsStore, TimeProvider timeProvider)
    {
        this.scanner = scanner;
        this.planner = planner;
        this.planStore = planStore;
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

    public async Task<CleanRun> CleanAsync(CleanScanResult scan, bool includeComponentStore, CancellationToken cancellationToken)
    {
        StorageScanRequest request = new StorageScanRequest { BuildRoots = scan.Request.BuildRoots, Exclusions = scan.Request.Exclusions, IncludeComponentStoreCleanup = includeComponentStore };
        CleanPlan plan = await planner.CreatePlanAsync(scan.Report, request, cancellationToken);
        planStore.Save(plan);

        CleanRun run = await executor.ApplyAsync(plan, scan.Request.Exclusions, cancellationToken);
        journal.Write(run);
        return run;
    }
    #endregion

    #region Static Methods
    private static string NewRunId()
    {
        return Guid.NewGuid().ToString("N");
    }
    #endregion
}
