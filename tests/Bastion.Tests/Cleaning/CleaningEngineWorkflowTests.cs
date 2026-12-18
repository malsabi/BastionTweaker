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
/// review items and other accounts' files alone.
/// </summary>
public sealed class CleaningEngineWorkflowTests : IDisposable
{
    #region Static Fields
    private static readonly string[] plannedFiles =
    [
        $@"{CleaningFixture.SourceFolder}\App\bin\Debug\App.dll",
        $@"{CleaningFixture.SourceFolder}\App\obj\project.assets.json",
        $@"{CleaningFixture.SourceFolder}\Lib\obj\project.assets.json",
        $@"{CleaningFixture.HttpCacheFolder}\feed\index.json",
        $@"{CleaningFixture.TempFolder}\download.tmp",
        $@"{CleaningFixture.TempFolder}\work\old.log",
        $@"{CleaningFixture.TempFolder}\work\nested\old.bin"
    ];
    #endregion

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

        CleanRun run = await engine.CleanAsync(scan, TestContext.Current.CancellationToken);

        Assert.Equal(CleanOutcome.Completed, run.Outcome);
        Assert.Empty(run.Skipped);
        HashSet<string> expected = before.Except(plannedFiles.Select(fixture.Folder.PathOf), StringComparer.OrdinalIgnoreCase).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.Equal(expected, fixture.ListFiles());
        Assert.True(File.Exists(fixture.Folder.PathOf($@"{CleaningFixture.BobTempFolder}\old.tmp")));
        Assert.True(File.Exists(fixture.Folder.PathOf(@"Windows\Temp\setup.log")));
        // Both runs carry the fixture's fixed clock, so only which runs were written is checked.
        Assert.Equal([CleanMode.Plan, CleanMode.Apply], host.Services.GetRequiredService<ICleanJournal>().ReadAll().Select(entry => entry.Mode).Order());
    }
    #endregion

    #region Interface Implementations
    void IDisposable.Dispose()
    {
        ((IDisposable)fixture).Dispose();
    }
    #endregion
}
