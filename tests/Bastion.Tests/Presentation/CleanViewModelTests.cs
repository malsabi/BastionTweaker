using System.Diagnostics;
using System.Globalization;
using Bastion.Core.Constants;
using Bastion.Core.Enums;
using Bastion.Core.Models;
using Bastion.Presentation.Enums;
using Bastion.Presentation.Messages;
using Bastion.Presentation.ViewModels;
using Bastion.Tests.Doubles;
using Bastion.Tests.Fixtures;
using Bastion.Windows.Cleaning;
using CommunityToolkit.Mvvm.Messaging;

namespace Bastion.Tests.Presentation;

/// <summary>
/// The Clean page's flow: scan, results grouped as designed, confirmation, one-step clean,
/// then freed space and skipped items. Review items are only ever listed, cancelling a
/// scan leaves nothing behind, and a finished clean is announced to the rest of the app.
/// </summary>
public sealed class CleanViewModelTests : IDisposable
{
    #region Constants
    private const long Gigabyte = 1024L * 1024L * 1024L;
    private const string AppTestsBin = @"C:\repos\App\App.Tests\bin";
    private const string AppCoreObj = @"C:\repos\App\App.Core\obj";
    private const string HttpCache = @"C:\Users\me\AppData\Local\NuGet\v3-cache";
    private const string VirtualDisk = @"D:\Hyper-V\Lab\Win11.vhdx";
    private const string InstallerFolder = @"C:\Windows\Installer";
    private const string OtherAccountTemp = @"C:\Users\other\AppData\Local\Temp";
    private const string WindowsTemp = @"C:\Windows\Temp";
    private const string BobTemp = @"C:\Users\bob\AppData\Local\Temp";
    private const string ComponentStore = @"C:\Windows\WinSxS";
    #endregion

    #region Fields
    private readonly TemporaryFolder folder = new TemporaryFolder();
    private readonly CultureInfo originalCulture = CultureInfo.CurrentCulture;
    private readonly FakeCleaningEngine engine = new FakeCleaningEngine();
    private readonly ScriptedDialogService dialogs = new ScriptedDialogService();
    private readonly RecordingShellLauncher shell = new RecordingShellLauncher();
    private readonly WeakReferenceMessenger messenger = new WeakReferenceMessenger();
    private readonly FixedTimeProvider clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero));
    private readonly CleanViewModel clean;
    #endregion

    public CleanViewModelTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        CleanJournal journal = new CleanJournal(new FixedAppDataFolder(folder.Root));
        engine.NextScan = CreateScan();
        clean = new CleanViewModel(engine, journal, dialogs, shell, new ResourceFileStrings(), messenger, clock);
    }

    #region Public Methods
    [Fact]
    public async Task AScanShowsWhatIsSafeAndWhatNeedsReviewInTheDesignsWords()
    {
        Assert.Equal(CleanPageState.Ready, clean.State);
        Assert.Equal("Not scanned yet", clean.LastScanText);

        await clean.ScanCommand.ExecuteAsync(null);

        Assert.Equal(CleanPageState.Results, clean.State);
        Assert.Equal("3 items, 4.5 GB. These are deleted when you press Clean now.", clean.SafeSummaryText);
        Assert.Equal(["Build output", "NuGet cache"], clean.SafeGroups.Select(group => group.Name));
        Assert.Equal(["2 folders", "1 item in the download cache"], clean.SafeGroups.Select(group => group.CountText));
        Assert.Equal("4.0 GB", clean.SafeGroups[0].SizeText);
        Assert.True(clean.SafeGroups[0].IsExpanded);
        Assert.Equal(["App.Tests\\bin", "App.Core\\obj"], clean.SafeGroups[0].Rows.Select(row => row.Name));
        Assert.Equal("Build output; restore files found beside it", clean.SafeGroups[0].Rows[0].Reason);

        Assert.Equal(["Virtual machines", "NuGet packages", "Android emulators", "Build output", "Other folders", "Page file and hibernation file", "Older developer kits", "Games on the system drive"], clean.ReviewGroups.Select(group => group.Name));
        Assert.Equal("1 device and 1 system image", clean.ReviewGroups[2].CountText);
        Assert.Equal("None found", clean.ReviewGroups[7].CountText);
        Assert.Equal("0 GB", clean.ReviewGroups[7].SizeText);
        FindingRowViewModel disk = Assert.Single(clean.ReviewGroups[0].Rows);
        Assert.Equal("Win11.vhdx", disk.Name);
        Assert.Equal("Hyper-V disk; remove the machine in Hyper-V Manager", disk.Reason);
        Assert.Equal("56.00 GB", disk.SizeText);

        // A safe finding the plan does not cover is listed for review; protected ones never are.
        Assert.Equal(OtherAccountTemp, Assert.Single(clean.ReviewGroups[4].Rows).Path);
        List<string> listed = clean.SafeGroups.Concat(clean.ReviewGroups).SelectMany(group => group.AllRows).Select(row => row.Path).ToList();
        Assert.DoesNotContain(InstallerFolder, listed);
    }

    [Fact]
    public async Task TheScanSaysWhatIsStillRunningAndHowFarBuildOutputHasCome()
    {
        List<StorageCategory> all = [StorageCategory.NuGetCache, StorageCategory.BuildOutput, StorageCategory.TemporaryFiles];
        engine.DuringScan = async progress =>
        {
            await ReportAsync(progress, Step(StorageCategory.BuildOutput, 0, 0, all, 0), "Checking build output (0 of 3 done)");
            await ReportAsync(progress, Step(StorageCategory.BuildOutput, 120, 259, all, 0), "Checking build output, folder 120 of 259 (0 of 3 done)");
            await ReportAsync(progress, Finished(StorageCategory.BuildOutput, [StorageCategory.NuGetCache, StorageCategory.TemporaryFiles], 1), "Checking NuGet caches (1 of 3 done)");
            await ReportAsync(progress, Finished(StorageCategory.NuGetCache, [StorageCategory.TemporaryFiles], 2), "Checking temporary files (2 of 3 done)");
            await ReportAsync(progress, Finished(StorageCategory.TemporaryFiles, [], 3), "Working out what can be cleaned");
            Assert.True(clean.IsProgressIndeterminate);
            Assert.Equal(100, clean.ProgressValue);
        };

        await clean.ScanCommand.ExecuteAsync(null);

        Assert.Equal(CleanPageState.Results, clean.State);
    }

    [Fact]
    public async Task WindowsAndOtherUsersTemporaryFilesHaveGroupsOfTheirOwn()
    {
        engine.NextScan = WithNewCategories(CreateScan());

        await clean.ScanCommand.ExecuteAsync(null);

        CategoryGroupViewModel windows = Assert.Single(clean.SafeGroups, group => group.Name == "Windows temporary files");
        Assert.Equal(("1,382 files", WindowsTemp + @"\setup.log"), (windows.CountText, Assert.Single(windows.Rows).Path));
        CategoryGroupViewModel others = Assert.Single(clean.SafeGroups, group => group.Name == "Other users' temporary files");
        Assert.Equal("412 files older than 24 hours", others.CountText);
        Assert.Equal("Temporary; not changed for over a day", Assert.Single(others.Rows).Reason);
    }

    [Fact]
    public async Task AScanNeverMeasuresTheComponentStoreAndSaysItIsNotMeasuredYet()
    {
        engine.NextScan = WithNewCategories(CreateScan());
        engine.NextRun = CreateRun(engine.NextScan.Plan);
        dialogs.Answer = true;

        await clean.ScanCommand.ExecuteAsync(null);

        Assert.Equal(0, engine.MeasureCount);
        Assert.True(clean.IsComponentStoreNotMeasured);
        Assert.Equal("Not measured yet", clean.ComponentStoreStatusText);
        Assert.Equal(string.Empty, clean.ComponentStoreSizeText);
        Assert.False(clean.CanSelectComponentStore);
        Assert.True(clean.MeasureComponentStoreCommand.CanExecute(null));
        Assert.DoesNotContain(ComponentStore, clean.SafeGroups.Concat(clean.ReviewGroups).SelectMany(group => group.AllRows).Select(row => row.Path));
        Assert.Equal("5 items, 4.6 GB. These are deleted when you press Clean now.", clean.SafeSummaryText);

        await clean.CleanNowCommand.ExecuteAsync(null);

        Assert.Equal([null], engine.ComponentStoreChoices);
        Assert.Equal("Clean 5 items?", dialogs.Asked[0].Title);
    }

    [Fact]
    public async Task TheLastMeasurementShowsWithItsDateAndIsOffUntilTicked()
    {
        engine.StoredMeasurement = Measurement(3 * Gigabyte + Gigabyte / 2, new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero));

        await clean.ScanCommand.ExecuteAsync(null);

        Assert.True(clean.IsComponentStoreMeasured);
        Assert.Equal("3.5 GB", clean.ComponentStoreSizeText);
        Assert.Equal("Measured on 10 Dec 2026", clean.ComponentStoreStatusText);
        Assert.True(clean.CanSelectComponentStore);
        Assert.False(clean.IsComponentStoreSelected);
        Assert.Equal(0, engine.MeasureCount);
    }

    [Fact]
    public async Task AMeasurementOlderThanThirtyDaysSaysSo()
    {
        engine.StoredMeasurement = Measurement(Gigabyte, new DateTimeOffset(2026, 10, 2, 12, 0, 0, TimeSpan.Zero));

        await clean.ScanCommand.ExecuteAsync(null);

        Assert.Equal("Measured on 2 Oct 2026, more than 30 days ago", clean.ComponentStoreStatusText);
        Assert.True(clean.CanSelectComponentStore);
    }

    [Fact]
    public async Task AMeasurementWithNothingToReclaimCannotBeTicked()
    {
        engine.StoredMeasurement = Measurement(0, new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero));

        await clean.ScanCommand.ExecuteAsync(null);

        Assert.True(clean.IsComponentStoreMeasured);
        Assert.False(clean.CanSelectComponentStore);
    }

    [Fact]
    public async Task TickingTheComponentStoreAddsItToTheCleanAndSaysItCannotBeStopped()
    {
        ComponentStoreMeasurement measurement = Measurement(3 * Gigabyte + Gigabyte / 2, new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero));
        engine.StoredMeasurement = measurement;
        engine.NextScan = WithNewCategories(CreateScan());
        engine.NextRun = CreateRun(engine.NextScan.Plan);
        dialogs.Answer = true;
        await clean.ScanCommand.ExecuteAsync(null);

        clean.IsComponentStoreSelected = true;
        await clean.CleanNowCommand.ExecuteAsync(null);

        (string title, string message, string _, string _) = Assert.Single(dialogs.Asked);
        Assert.Equal("Clean 6 items?", title);
        Assert.EndsWith("Then Windows component cleanup runs. It takes several minutes and can't be stopped once started.", message, StringComparison.Ordinal);
        Assert.Same(measurement, Assert.Single(engine.ComponentStoreChoices));
        Assert.False(clean.IsComponentStoreSelected);
    }

    [Fact]
    public async Task OnlyTheComponentStoreCanStillBeCleanedWhenTicked()
    {
        engine.StoredMeasurement = Measurement(Gigabyte, new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero));
        engine.NextScan = WithNewCategories(CreateScan(), false);
        await clean.ScanCommand.ExecuteAsync(null);

        Assert.False(clean.CleanNowCommand.CanExecute(null));

        clean.IsComponentStoreSelected = true;

        Assert.True(clean.CleanNowCommand.CanExecute(null));
    }

    [Fact]
    public async Task MeasureShowsTheWaitAndAFinishedMeasurementReplacesTheLastOne()
    {
        engine.StoredMeasurement = Measurement(Gigabyte, new DateTimeOffset(2026, 10, 2, 12, 0, 0, TimeSpan.Zero));
        engine.NextMeasurement = Measurement(2 * Gigabyte, clock.GetUtcNow());
        await clean.ScanCommand.ExecuteAsync(null);

        await clean.MeasureComponentStoreCommand.ExecuteAsync(null);

        Assert.Equal(1, engine.MeasureCount);
        Assert.True(clean.IsComponentStoreMeasured);
        Assert.Equal("2.0 GB", clean.ComponentStoreSizeText);
        Assert.Equal("Measured on 18 Dec 2026", clean.ComponentStoreStatusText);
        Assert.Same(engine.NextMeasurement, engine.StoredMeasurement);
    }

    [Fact]
    public async Task WhileMeasuringTheItemWaitsAndStopKeepsTheLastMeasurement()
    {
        engine.StoredMeasurement = Measurement(Gigabyte, new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero));
        engine.HoldMeasureUntilCancelled = true;
        await clean.ScanCommand.ExecuteAsync(null);
        clean.IsComponentStoreSelected = true;

        Task measuring = clean.MeasureComponentStoreCommand.ExecuteAsync(null);

        Assert.True(clean.IsMeasuringComponentStore);
        Assert.Equal("This takes about 10 minutes", clean.ComponentStoreStatusText);
        Assert.False(clean.CanSelectComponentStore);
        Assert.False(clean.IsComponentStoreSelected);
        Assert.False(clean.CleanNowCommand.CanExecute(null));
        Assert.False(clean.MeasureComponentStoreCommand.CanExecute(null));

        clean.MeasureComponentStoreCancelCommand.Execute(null);
        await measuring.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.True(clean.IsComponentStoreMeasured);
        Assert.Equal("Measured on 10 Dec 2026", clean.ComponentStoreStatusText);
        Assert.Equal("1.0 GB", clean.ComponentStoreSizeText);
        Assert.True(clean.CanSelectComponentStore);
        Assert.Equal(string.Empty, clean.ErrorText);
    }

    [Fact]
    public async Task AFailedMeasurementSaysWhyAndKeepsTheLastState()
    {
        engine.MeasureFailure = new InvalidOperationException("DISM ended with code 5.");
        await clean.ScanCommand.ExecuteAsync(null);

        await clean.MeasureComponentStoreCommand.ExecuteAsync(null);

        Assert.Equal("The component store could not be measured: DISM ended with code 5.", clean.ErrorText);
        Assert.True(clean.IsComponentStoreNotMeasured);
        Assert.Equal("Not measured yet", clean.ComponentStoreStatusText);
    }

    [Fact]
    public async Task ReviewRowsOnlyOpenTheirFolder()
    {
        await clean.ScanCommand.ExecuteAsync(null);

        clean.ReviewGroups[0].Rows[0].OpenFolderCommand.Execute(null);

        Assert.Equal([VirtualDisk], shell.Shown);
        Assert.Empty(engine.Cleaned);
    }

    [Fact]
    public async Task ShowAllListsTheRestOfAGroup()
    {
        engine.NextScan = CreateScan(extraBuildFolders: 3);
        await clean.ScanCommand.ExecuteAsync(null);
        CategoryGroupViewModel buildOutput = clean.SafeGroups[0];

        Assert.Equal(3, buildOutput.Rows.Count);
        Assert.Equal("Show all 5 folders", buildOutput.ShowAllText);
        Assert.True(buildOutput.CanShowAll);

        buildOutput.ShowAllCommand.Execute(null);

        Assert.Equal(5, buildOutput.Rows.Count);
        Assert.False(buildOutput.CanShowAll);
    }

    [Fact]
    public async Task DecliningTheConfirmationCleansNothing()
    {
        await clean.ScanCommand.ExecuteAsync(null);
        dialogs.Answer = false;

        await clean.CleanNowCommand.ExecuteAsync(null);

        (string title, string message, string confirmText, string cancelText) = Assert.Single(dialogs.Asked);
        Assert.Equal("Clean 3 items?", title);
        Assert.Equal("This deletes 4.5 GB of build output, NuGet cache and temporary files. Items that need your review are not touched. Files that are in use are skipped.", message);
        Assert.Equal(("Clean now", "Cancel"), (confirmText, cancelText));
        Assert.Empty(engine.Cleaned);
        Assert.Equal(CleanPageState.Results, clean.State);
    }

    [Fact]
    public async Task CleanNowCleansInOneStepAndShowsFreedSpaceAndSkippedItems()
    {
        List<CleanFinishedMessage> announced = [];
        object listener = new object();
        messenger.Register<object, CleanFinishedMessage>(listener, (recipient, message) => announced.Add(message));
        await clean.ScanCommand.ExecuteAsync(null);
        CleanScanResult scanned = engine.NextScan!;
        engine.NextRun = CreateRun(scanned.Plan);
        dialogs.Answer = true;

        await clean.CleanNowCommand.ExecuteAsync(null);

        Assert.Same(scanned, Assert.Single(engine.Cleaned));
        Assert.Equal(CleanPageState.Finished, clean.State);
        Assert.True(clean.IsResultSuccess);
        Assert.Equal("Cleaning finished", clean.ResultTitle);
        Assert.Equal("Freed 3.5 GB from 2 items.", clean.ResultSummary);
        Assert.Equal("1 folder was in use and was left alone. Nothing marked for review was touched.", clean.ResultDetail);
        CategoryGroupViewModel group = Assert.Single(clean.SkippedGroups);
        Assert.Equal("In use by another program", group.Name);
        Assert.False(group.IsExpanded);
        FindingRowViewModel skipped = Assert.Single(group.Rows);
        Assert.Equal("App.Core\\obj", skipped.Name);
        Assert.Equal("In use by another program", skipped.Reason);
        Assert.Equal("1.00 GB", skipped.SizeText);
        Assert.Same(engine.NextRun, Assert.Single(announced).Run);
        Assert.False(clean.CleanNowCommand.CanExecute(null));
        GC.KeepAlive(listener);
    }

    [Fact]
    public async Task CancellingAScanLeavesNoResults()
    {
        engine.HoldScanUntilCancelled = true;

        Task scanning = clean.ScanCommand.ExecuteAsync(null);
        Assert.Equal(CleanPageState.Scanning, clean.State);
        Assert.True(clean.IsScanning);
        Assert.Equal("Scanning your drives", clean.ProgressTitle);
        Assert.Equal("Found so far: 0 GB safe to clean, 0 GB to review", clean.FoundSoFarText);

        clean.ScanCancelCommand.Execute(null);
        await scanning;

        Assert.Equal(CleanPageState.Ready, clean.State);
        Assert.Empty(clean.SafeGroups);
        Assert.False(clean.CleanNowCommand.CanExecute(null));
        Assert.Empty(engine.Cleaned);
    }

    [Fact]
    public async Task AFailedScanSaysWhyAndCleansNothing()
    {
        engine.ScanFailure = new IOException("The drive was removed.");

        await clean.ScanCommand.ExecuteAsync(null);

        Assert.Equal(CleanPageState.Ready, clean.State);
        Assert.True(clean.HasError);
        Assert.Equal("The scan stopped: The drive was removed.", clean.ErrorText);
        Assert.Empty(engine.Cleaned);
    }
    #endregion

    #region Static Methods
    private static CleanScanResult CreateScan(int extraBuildFolders = 0)
    {
        List<StorageFinding> findings =
        [
            Finding(StorageCategory.BuildOutput, AppTestsBin, 3 * Gigabyte, StorageSafety.Safe, StorageExplanationKeys.BuildOutput),
            Finding(StorageCategory.BuildOutput, AppCoreObj, Gigabyte, StorageSafety.Safe, StorageExplanationKeys.BuildOutput),
            Finding(StorageCategory.NuGetCache, HttpCache, Gigabyte / 2, StorageSafety.Safe, StorageExplanationKeys.NuGetHttpCache),
            Finding(StorageCategory.VirtualMachine, VirtualDisk, 56 * Gigabyte, StorageSafety.Review, StorageExplanationKeys.VirtualDisk) with { Facts = new Dictionary<string, string> { ["hypervisor"] = "Hyper-V", ["kind"] = "disk" } },
            Finding(StorageCategory.NuGetCache, @"C:\Users\me\.nuget\packages", 20 * Gigabyte, StorageSafety.Review, StorageExplanationKeys.NuGetGlobalPackages),
            Finding(StorageCategory.AndroidEmulator, @"C:\Users\me\.android\avd\Pixel.avd", 10 * Gigabyte, StorageSafety.Review, StorageExplanationKeys.AndroidDevice),
            Finding(StorageCategory.AndroidEmulator, @"C:\Android\system-images\android-34", 5 * Gigabyte, StorageSafety.Review, StorageExplanationKeys.AndroidSystemImage),
            Finding(StorageCategory.BuildOutput, @"C:\repos\Old\bin", 2 * Gigabyte, StorageSafety.Review, StorageExplanationKeys.BuildOutputUnverified),
            Finding(StorageCategory.TemporaryFiles, OtherAccountTemp, Gigabyte, StorageSafety.Safe, StorageExplanationKeys.UserTemp),
            Finding(StorageCategory.ProtectedFolder, InstallerFolder, 30 * Gigabyte, StorageSafety.Protected, StorageExplanationKeys.ProtectedInstaller)
        ];
        List<CleanPlanItem> items =
        [
            BuildItem(AppTestsBin, 3 * Gigabyte),
            BuildItem(AppCoreObj, Gigabyte),
            new CleanPlanItem { Kind = CleanItemKind.CacheEntry, Category = StorageCategory.NuGetCache, Path = HttpCache + @"\abc", AllowedRoot = HttpCache, ResolvedAllowedRoot = HttpCache, SizeOnDisk = Gigabyte / 2, FileCount = 4 }
        ];

        for (int index = 0; index < extraBuildFolders; index++)
            items.Add(BuildItem($@"C:\repos\Extra\Project{index}\bin", Gigabyte / 4));

        StorageScanRequest request = new StorageScanRequest();
        CleanPlan plan = new CleanPlan { Id = "plan", CreatedAt = DateTimeOffset.UtcNow, Items = items, TotalSizeOnDisk = items.Sum(item => item.SizeOnDisk) };
        return new CleanScanResult { Request = request, Report = new StorageScanReport { Findings = findings }, Plan = plan };
    }

    /// <summary>
    /// Adds Windows' and another account's temporary files to the plan. A scan never holds
    /// the component store; it comes from the last measurement.
    /// </summary>
    private static CleanScanResult WithNewCategories(CleanScanResult scan, bool keepPlanItems = true)
    {
        List<StorageFinding> findings =
        [
            .. scan.Report.Findings,
            Finding(StorageCategory.WindowsTemporaryFiles, WindowsTemp, Gigabyte / 20, StorageSafety.Safe, StorageExplanationKeys.WindowsTemp),
            Finding(StorageCategory.OtherUsersTemporaryFiles, BobTemp, Gigabyte / 20, StorageSafety.Safe, StorageExplanationKeys.OtherUserTemp)
        ];
        List<CleanPlanItem> items =
        [
            new CleanPlanItem { Kind = CleanItemKind.TemporaryEntry, Category = StorageCategory.WindowsTemporaryFiles, Path = WindowsTemp + @"\setup.log", AllowedRoot = WindowsTemp, ResolvedAllowedRoot = WindowsTemp, SizeOnDisk = Gigabyte / 20, FileCount = 1_382 },
            new CleanPlanItem { Kind = CleanItemKind.TemporaryEntry, Category = StorageCategory.OtherUsersTemporaryFiles, Path = BobTemp + @"\old", AllowedRoot = BobTemp, ResolvedAllowedRoot = BobTemp, IsFolder = true, SizeOnDisk = Gigabyte / 20, FileCount = 412 }
        ];
        items = keepPlanItems ? [.. scan.Plan.Items, .. items] : [];
        CleanPlan plan = new CleanPlan { Id = scan.Plan.Id, CreatedAt = scan.Plan.CreatedAt, Items = items, TotalSizeOnDisk = items.Sum(item => item.SizeOnDisk) };
        return new CleanScanResult { Request = scan.Request, Report = new StorageScanReport { Findings = findings }, Plan = plan };
    }

    /// <summary>
    /// Reports one step and waits until the page shows the expected text; reports are posted,
    /// so the page sees them a moment later.
    /// </summary>
    private async Task ReportAsync(IProgress<StorageScanProgress> progress, StorageScanProgress report, string expected)
    {
        progress.Report(report);
        Stopwatch waited = Stopwatch.StartNew();

        while (clean.ProgressDetail != expected && waited.Elapsed < TimeSpan.FromSeconds(5))
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.Equal(expected, clean.ProgressDetail);
    }

    private static StorageScanProgress Step(StorageCategory category, int completed, int total, List<StorageCategory> running, int completedCategories)
    {
        return new StorageScanProgress { Category = category, Step = new StorageStepProgress { CompletedCount = completed, TotalCount = total }, RunningCategories = running, CompletedCount = completedCategories, TotalCount = 3 };
    }

    private static StorageScanProgress Finished(StorageCategory category, List<StorageCategory> running, int completedCategories)
    {
        return new StorageScanProgress { Category = category, RunningCategories = running, CompletedCount = completedCategories, TotalCount = 3 };
    }

    private static ComponentStoreMeasurement Measurement(long size, DateTimeOffset measuredAt)
    {
        StorageFinding finding = Finding(StorageCategory.ComponentStore, ComponentStore, size, StorageSafety.Safe, StorageExplanationKeys.ComponentStore) with { Action = StorageAction.Compact };
        return new ComponentStoreMeasurement { Finding = finding, MeasuredAt = measuredAt };
    }

    private static StorageFinding Finding(StorageCategory category, string path, long size, StorageSafety safety, string explanationKey)
    {
        StorageAction action = safety == StorageSafety.Safe ? StorageAction.Delete : StorageAction.None;
        return new StorageFinding { Category = category, Path = path, SizeOnDisk = size, Safety = safety, ExplanationKey = explanationKey, Action = action };
    }

    private static CleanPlanItem BuildItem(string path, long size)
    {
        string project = Path.GetDirectoryName(path)!;
        return new CleanPlanItem { Kind = CleanItemKind.BuildOutputFolder, Category = StorageCategory.BuildOutput, Path = path, AllowedRoot = project, ResolvedAllowedRoot = project, IsFolder = true, SizeOnDisk = size, FileCount = 10 };
    }

    private static CleanRun CreateRun(CleanPlan plan)
    {
        List<CleanDeletion> deleted =
        [
            new CleanDeletion { Path = AppTestsBin, Kind = CleanItemKind.BuildOutputFolder, Removed = true, BytesFreed = 3 * Gigabyte },
            new CleanDeletion { Path = HttpCache + @"\abc", Kind = CleanItemKind.CacheEntry, Removed = true, BytesFreed = Gigabyte / 2 }
        ];
        List<CleanSkip> skipped = [new CleanSkip { Path = AppCoreObj, Reason = CleanSkipReason.InUse }];
        return new CleanRun { Id = "run", Mode = CleanMode.Apply, Outcome = CleanOutcome.Completed, PlanId = plan.Id, Plan = plan, Deleted = deleted, Skipped = skipped, BytesFreed = 3 * Gigabyte + Gigabyte / 2 };
    }
    #endregion

    #region Interface Implementations
    void IDisposable.Dispose()
    {
        CultureInfo.CurrentCulture = originalCulture;
        ((IDisposable)folder).Dispose();
    }
    #endregion
}
