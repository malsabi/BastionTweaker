using Bastion.Core.Enums;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;
using Bastion.Tests.Doubles;
using Bastion.Tests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Bastion.Tests.Cleaning;

/// <summary>
/// The app's in-process engine, built from the same services as the agent: a scan reads
/// every category, plans and journals the plan without deleting anything; Clean now
/// plans again from that scan and deletes exactly what the agent's apply would, leaving
/// review items and recent temporary files alone. The component store's cleanup runs only
/// when ticked, after every deletion.
/// </summary>
public sealed class CleaningEngineWorkflowTests : IDisposable
{
    #region Fields
    private readonly CleaningFixture fixture = new CleaningFixture();
    #endregion

    #region Public Methods
    [Fact]
    public async Task AScanPlansAndJournalsButDeletesNothingAsync()
    {
        HashSet<string> before = fixture.ListFiles();
        using StringAgentConsole console = new StringAgentConsole();
        using IHost host = fixture.BuildHost([], console);
        ICleaningEngine engine = host.Services.GetRequiredService<ICleaningEngine>();

        CleanScanResult scan = await engine.ScanAsync(null, TestContext.Current.CancellationToken);

        Assert.Equal(before, fixture.ListFiles());
        Assert.NotEmpty(scan.Plan.Items);
        Assert.Contains(scan.Report.Findings, finding => finding.Safety == StorageSafety.Review);
        CleanRun journaled = Assert.Single(host.Services.GetRequiredService<ICleanJournal>().ReadAll());
        Assert.Equal(CleanMode.Plan, journaled.Mode);
        Assert.Equal(scan.Plan.Id, journaled.PlanId);
    }

    [Fact]
    public async Task CleanNowDeletesExactlyThePlannedFilesAndJournalsTheRunAsync()
    {
        HashSet<string> before = fixture.ListFiles();
        using StringAgentConsole console = new StringAgentConsole();
        using IHost host = fixture.BuildHost([], console);
        ICleaningEngine engine = host.Services.GetRequiredService<ICleaningEngine>();
        CleanScanResult scan = await engine.ScanAsync(null, TestContext.Current.CancellationToken);

        CleanRun run = await engine.CleanAsync(scan, false, TestContext.Current.CancellationToken);

        Assert.Equal(CleanOutcome.Completed, run.Outcome);
        Assert.Empty(run.Skipped);
        HashSet<string> expected = before.Except(CleaningFixture.PlannedFiles.Select(fixture.Folder.PathOf), StringComparer.OrdinalIgnoreCase).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.Equal(expected, fixture.ListFiles());
        Assert.True(File.Exists(fixture.Folder.PathOf($@"{CleaningFixture.BobTempFolder}\fresh.tmp")));
        Assert.True(File.Exists(fixture.Folder.PathOf($@"{CleaningFixture.WindowsTempFolder}\fresh.log")));
        Assert.Equal(0, fixture.Machine.ComponentStoreCleaner.RunCount);
        // Both runs carry the fixture's fixed clock, so only which runs were written is checked.
        Assert.Equal([CleanMode.Plan, CleanMode.Apply], host.Services.GetRequiredService<ICleanJournal>().ReadAll().Select(entry => entry.Mode).Order());
    }

    [Fact]
    public async Task TheComponentStoreIsCleanedOnlyWhenTickedAndAfterEverythingElseAsync()
    {
        HashSet<string> before = fixture.ListFiles();
        HashSet<string> expected = before.Except(CleaningFixture.PlannedFiles.Select(fixture.Folder.PathOf), StringComparer.OrdinalIgnoreCase).ToHashSet(StringComparer.OrdinalIgnoreCase);
        HashSet<string>? filesWhenCleanupStarted = null;
        fixture.Machine.ComponentStoreCleaner.OnRun = () => filesWhenCleanupStarted = fixture.ListFiles();
        using StringAgentConsole console = new StringAgentConsole();
        using IHost host = fixture.BuildHost([], console);
        ICleaningEngine engine = host.Services.GetRequiredService<ICleaningEngine>();
        CleanScanResult scan = await engine.ScanAsync(null, TestContext.Current.CancellationToken);
        StorageFinding componentStore = Assert.Single(scan.Report.Findings, finding => finding.Category == StorageCategory.ComponentStore);
        Assert.DoesNotContain(scan.Plan.Items, item => item.Kind == CleanItemKind.ComponentStoreCleanup);

        CleanRun run = await engine.CleanAsync(scan, true, TestContext.Current.CancellationToken);

        Assert.Equal(CleanOutcome.Completed, run.Outcome);
        Assert.Equal(1, fixture.Machine.ComponentStoreCleaner.RunCount);
        Assert.Equal(expected, filesWhenCleanupStarted);
        Assert.Equal(expected, fixture.ListFiles());
        CleanDeletion cleanup = Assert.Single(run.Deleted, deletion => deletion.Kind == CleanItemKind.ComponentStoreCleanup);
        Assert.Equal((componentStore.Path, componentStore.SizeOnDisk, false), (cleanup.Path, cleanup.BytesFreed, cleanup.Removed));
        Assert.Equal(run.Deleted[^1], cleanup);
    }

    [Fact]
    public async Task AFailedComponentCleanupIsRecordedAndTheRestOfTheCleanStandsAsync()
    {
        HashSet<string> before = fixture.ListFiles();
        fixture.Machine.ComponentStoreCleaner.FailureMessage = "DISM could not clean up the component store (exit code 5).";
        using StringAgentConsole console = new StringAgentConsole();
        using IHost host = fixture.BuildHost([], console);
        ICleaningEngine engine = host.Services.GetRequiredService<ICleaningEngine>();
        CleanScanResult scan = await engine.ScanAsync(null, TestContext.Current.CancellationToken);

        CleanRun run = await engine.CleanAsync(scan, true, TestContext.Current.CancellationToken);

        Assert.Equal(CleanOutcome.Completed, run.Outcome);
        CleanSkip skip = Assert.Single(run.Skipped);
        Assert.Equal((CleanSkipReason.Failed, "DISM could not clean up the component store (exit code 5)."), (skip.Reason, skip.Detail));
        Assert.EndsWith(@"Windows\WinSxS", skip.Path, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(run.Deleted, deletion => deletion.Kind == CleanItemKind.ComponentStoreCleanup);
        Assert.Equal(before.Except(CleaningFixture.PlannedFiles.Select(fixture.Folder.PathOf), StringComparer.OrdinalIgnoreCase).ToHashSet(StringComparer.OrdinalIgnoreCase), fixture.ListFiles());
    }
    #endregion

    #region Interface Implementations
    void IDisposable.Dispose()
    {
        ((IDisposable)fixture).Dispose();
    }
    #endregion
}
