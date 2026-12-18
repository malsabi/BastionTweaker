using System.Xml.Linq;
using Bastion.Core.Enums;
using Bastion.Core.Models;
using Bastion.Core.Services;
using Bastion.Tests.Doubles;
using Bastion.Tests.Fixtures;
using Bastion.Windows.AutoScan;
using Bastion.Windows.Install;
using Bastion.Windows.Services;
using Bastion.Windows.Settings;
using Bastion.Windows.Unlock;

namespace Bastion.Tests.AutoScan;

/// <summary>
/// Automatic scans: tasks are created only from the installed copy (rule 10), each runs
/// the installed agent with a fixed command line, a run never measures or cleans the
/// component store and cleans only when asked, and the notification reads as designed.
/// </summary>
public sealed class AutoScanWorkflowTests : IDisposable
{
    #region Constants
    private const string InstalledFolder = @"C:\Program Files\Bastion Tweaker";
    #endregion

    #region Fields
    private readonly TweakMachine tweaks = new TweakMachine();
    private readonly FakeUnlockMachine machine = new FakeUnlockMachine();
    private readonly FakeAutoScanScheduler scheduler = new FakeAutoScanScheduler();
    private readonly FakeCleaningEngine engine = new FakeCleaningEngine();
    private readonly SettingsStore settings;
    private readonly AutoScanSummaryStore summaries;
    private readonly AutoScanManager manager;
    private readonly AutoScanRunner runner;
    private readonly UnlockManager unlockManager;
    #endregion

    public AutoScanWorkflowTests()
    {
        FixedAppDataFolder appData = new FixedAppDataFolder(tweaks.Folder.Root);
        settings = new SettingsStore(appData);
        summaries = new AutoScanSummaryStore(appData);
        manager = new AutoScanManager(settings, scheduler, machine);
        FakeServiceHost services = new FakeServiceHost();
        UnlockLocations locations = new UnlockLocations { WindowsDirectory = @"C:\Windows", ProgramFilesFolders = [@"C:\Program Files"], ProtectedFolders = [], BastionFolders = [InstalledFolder], BastionProcessId = 4242, AntivirusFolders = [] };
        unlockManager = new UnlockManager(machine, machine, new UnlockPolicy(locations), new ServiceManager(services, services, new ServiceJournal(appData), tweaks.Time), new PendingDeleteStore(appData), new UnlockJournal(appData), machine, tweaks.Time);
        runner = new AutoScanRunner(engine, settings, machine, unlockManager, tweaks.Manager, summaries, tweaks.Time);
        engine.NextScan = Scan(safeBytes: 10522669875, reviewBytes: 2791728742);
        engine.NextRun = new CleanRun { Id = "run", BytesFreed = 10522669875 };
    }

    #region Public Methods
    [Fact]
    public void TurningAScanOnFromACopyOutsideTheInstalledFolderCreatesNoTask()
    {
        machine.Installed = true;
        machine.RunningInstalled = false;

        AutoScanSaveResult result = manager.Save(new AutoScanSettings(true, true, false));

        Assert.Equal(AutoScanSaveResult.NeedsInstall, result);
        Assert.Empty(scheduler.Calls);
        Assert.Equal(new AutoScanSettings(false, false, false), manager.Read());
        Assert.False(manager.CanSchedule());
    }

    [Fact]
    public void AnInstalledAgentThatDoesNotMatchTheBuildGetsNoTask()
    {
        machine.Installed = true;
        machine.AgentProblem = "Bastion.Agent.dll does not match this build.";

        Assert.Equal(AutoScanSaveResult.AgentNotVerified, manager.Save(new AutoScanSettings(true, false, false)));
        Assert.Empty(scheduler.Calls);
    }

    [Fact]
    public void FromTheInstalledCopyTheTasksFollowTheChoicesAndTurningOffAlwaysWorks()
    {
        machine.Installed = true;

        Assert.Equal(AutoScanSaveResult.Saved, manager.Save(new AutoScanSettings(true, false, true)));
        Assert.Equal([AutoScanTrigger.SignIn], scheduler.Registered);
        Assert.Equal(new AutoScanSettings(true, false, true), manager.Read());

        machine.RunningInstalled = false;

        Assert.Equal(AutoScanSaveResult.Saved, manager.Save(new AutoScanSettings(false, false, false)));
        Assert.Empty(scheduler.Registered);
    }

    [Fact]
    public void TheSchedulerItselfRefusesWhenNotRunningFromTheInstalledFolder()
    {
        machine.Installed = true;
        machine.RunningInstalled = false;

        Assert.Throws<InvalidOperationException>(() => new WindowsAutoScanScheduler(machine).Register(AutoScanTrigger.Weekly));
    }

    [Theory]
    [InlineData(AutoScanTrigger.SignIn, "auto-scan sign-in")]
    [InlineData(AutoScanTrigger.Weekly, "auto-scan weekly")]
    public void EachTaskRunsOnlyTheInstalledAgentWithAFixedCommandLineAndHighestPrivileges(AutoScanTrigger trigger, string arguments)
    {
        XNamespace task = "http://schemas.microsoft.com/windows/2004/02/mit/task";

        XDocument document = XDocument.Parse(AutoScanTaskDefinition.Build(trigger, InstalledFolder));
        XElement exec = document.Descendants(task + "Exec").Single();
        XElement principal = document.Descendants(task + "Principal").Single();

        Assert.Equal($"\"{InstalledFolder}\\Bastion.Agent.exe\"", exec.Element(task + "Command")!.Value);
        Assert.Equal(arguments, exec.Element(task + "Arguments")!.Value);
        Assert.Equal(InstalledFolder, exec.Element(task + "WorkingDirectory")!.Value);
        Assert.Equal("HighestAvailable", principal.Element(task + "RunLevel")!.Value);
        Assert.Equal("S-1-5-32-544", principal.Element(task + "GroupId")!.Value);
        Assert.Equal(Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Bastion Tweaker"), new InstallLocation().InstalledFolder);
    }

    [Fact]
    public async Task AnAutomaticScanOutsideTheInstalledFolderDoesNothingAsync()
    {
        machine.Installed = false;
        settings.Save(new AppSettings { ScanAtSignIn = true });

        AutoScanRun run = await runner.RunAsync(AutoScanTrigger.SignIn, TestContext.Current.CancellationToken);

        Assert.Equal(AutoScanRunResult.NotInstalled, run.Result);
        Assert.Equal(0, engine.ScanCount);
    }

    [Fact]
    public async Task AScanNeverMeasuresTheComponentStoreAndDeletesNothingByDefaultAsync()
    {
        machine.Installed = true;
        settings.Save(new AppSettings { ScanWeekly = true });

        AutoScanRun run = await runner.RunAsync(AutoScanTrigger.Weekly, TestContext.Current.CancellationToken);

        Assert.Equal(AutoScanRunResult.Done, run.Result);
        Assert.Equal(1, engine.ScanCount);
        Assert.Equal(0, engine.MeasureCount);
        Assert.Empty(engine.Cleaned);
        Assert.False(run.Summary!.Cleaned);
        Assert.Equal(run.Summary, summaries.Load());
        Assert.Equal("Bastion found 12.4 GB you can clean", AutoScanNotificationText.Title(run.Summary));
        Assert.Equal("9.8 GB is safe to clean. 2.6 GB needs your review. Nothing was deleted.", AutoScanNotificationText.Body(run.Summary));
    }

    [Fact]
    public async Task CleaningAutomaticallyUsesTheCleanNowPathWithoutTheComponentStoreAsync()
    {
        machine.Installed = true;
        settings.Save(new AppSettings { ScanAtSignIn = true, CleanSafeItemsAutomatically = true });

        AutoScanRun run = await runner.RunAsync(AutoScanTrigger.SignIn, TestContext.Current.CancellationToken);

        Assert.Same(engine.NextScan, Assert.Single(engine.Cleaned));
        Assert.Null(Assert.Single(engine.ComponentStoreChoices));
        Assert.Equal(0, engine.MeasureCount);
        Assert.Equal("Bastion cleaned 9.8 GB", AutoScanNotificationText.Title(run.Summary!));
    }

    [Fact]
    public async Task ATurnedOffScanDoesNothingAsync()
    {
        machine.Installed = true;
        settings.Save(new AppSettings { ScanAtSignIn = true });

        AutoScanRun run = await runner.RunAsync(AutoScanTrigger.Weekly, TestContext.Current.CancellationToken);

        Assert.Equal(AutoScanRunResult.TurnedOff, run.Result);
        Assert.Equal(0, engine.ScanCount);
    }

    [Fact]
    public async Task AtSignInTheDeleteAtRestartQueueIsWorkedThroughAsync()
    {
        machine.Installed = true;
        const string report = @"C:\Users\alex\Documents\Quarterly report.docx";
        machine.FinalPaths[report] = report;
        Assert.Equal(UnlockActionResult.Done, unlockManager.DeleteAtRestart(report).Result);
        settings.Save(new AppSettings { ScanAtSignIn = true });

        AutoScanRun run = await runner.RunAsync(AutoScanTrigger.SignIn, TestContext.Current.CancellationToken);

        Assert.Equal(1, run.Summary!.DeletedAtSignIn);
        Assert.Equal([report], machine.Deleted);
    }

    [Fact]
    public void TheNotificationOpensBastionThroughItsOwnLinkAndEscapesItsText()
    {
        AutoScanSummary summary = new AutoScanSummary { SafeBytes = 1L << 30, ResetTweakCount = 3 };

        XDocument toast = XDocument.Parse(ToastNotifier.BuildXml(summary));

        Assert.Equal("bastion-tweaker:open", toast.Root!.Attribute("launch")!.Value);
        Assert.Equal("Open", toast.Descendants("action").Single().Attribute("content")!.Value);
        Assert.Equal(["Bastion found 1 GB you can clean", "1 GB is safe to clean. Nothing was deleted. 3 tweaks were reset by Windows."], toast.Descendants("text").Select(text => text.Value));
    }
    #endregion

    #region Interface Implementations
    void IDisposable.Dispose()
    {
        tweaks.Dispose();
    }
    #endregion

    #region Static Methods
    private static CleanScanResult Scan(long safeBytes, long reviewBytes)
    {
        StorageFinding review = new StorageFinding { Category = StorageCategory.AndroidEmulator, Path = @"C:\Users\alex\.android\avd", SizeOnDisk = reviewBytes, Safety = StorageSafety.Review, ExplanationKey = "Explain", Action = StorageAction.Delete };
        CleanPlanItem item = new CleanPlanItem { Path = @"C:\Users\alex\AppData\Local\Temp\contoso", Category = StorageCategory.TemporaryFiles, Kind = CleanItemKind.TemporaryEntry, SizeOnDisk = safeBytes, AllowedRoot = @"C:\Users\alex\AppData\Local\Temp", ResolvedAllowedRoot = @"C:\Users\alex\AppData\Local\Temp" };
        return new CleanScanResult
        {
            Request = new StorageScanRequest(),
            Report = new StorageScanReport { Findings = [review] },
            Plan = new CleanPlan { Id = "plan", Items = [item], TotalSizeOnDisk = safeBytes }
        };
    }
    #endregion
}
