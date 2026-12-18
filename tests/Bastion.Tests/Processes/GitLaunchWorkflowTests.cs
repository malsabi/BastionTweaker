using System.Diagnostics;
using Bastion.Core.Enums;
using Bastion.Core.Models;
using Bastion.Tests.Fixtures;
using Bastion.Windows.Processes;
using Bastion.Windows.Security;
using Bastion.Windows.Storage.Sources;

namespace Bastion.Tests.Processes;

/// <summary>
/// The real launch Bastion uses for git when it runs elevated: git started with the
/// signed-in user's token taken from the Windows shell. Each check must answer within a
/// few seconds. The test needs an elevated run with a desktop shell, so it is skipped
/// otherwise, such as in CI.
/// </summary>
public sealed class GitLaunchWorkflowTests : IDisposable
{
    #region Constants
    private const int CheckCount = 5;
    #endregion

    #region Static Fields
    private static readonly TimeSpan longestCheck = TimeSpan.FromSeconds(3);
    #endregion

    #region Fields
    private readonly TemporaryFolder folder = new TemporaryFolder();
    #endregion

    #region Public Methods
    [Fact]
    public async Task GitStartedWithYourOwnRightsAnswersEachCheckWithinSecondsAsync()
    {
        if (!new ElevationService().IsProcessElevated())
            Assert.Skip("Needs an elevated run: the user's own token is used only when Bastion is elevated.");

        string? gitPath = GitExecutableLocator.Find(Environment.GetEnvironmentVariable("PATH"));

        if (gitPath == null)
            Assert.Skip("Git is not on PATH.");

        if (!HasDesktopShell())
            Assert.Skip("No desktop shell in this session to take the user's token from.");

        string repository = folder.CreateFolder("repo");
        folder.CreateFile(@"repo\App\bin\App.dll", 1_000);
        folder.CreateFile(@"repo\App\obj\project.assets.json", 1_000);
        GitCommandLine.Run(repository, "init", "-q");
        GitCommandLine.Run(repository, "add", "-f", "App/bin/App.dll");
        GitCommandRepository git = new GitCommandRepository(ProcessRunner.WithUserToken(), gitPath);
        List<string> folders = [Path.Join(repository, @"App\bin"), Path.Join(repository, @"App\obj")];

        for (int check = 0; check < CheckCount; check++)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            IReadOnlyList<GitTrackingResult> results = await git.GetTrackingAsync(folders, TestContext.Current.CancellationToken);
            stopwatch.Stop();

            Assert.True(stopwatch.Elapsed < longestCheck, $"Check {check + 1} took {stopwatch.Elapsed.TotalSeconds:0.0} s.");
            Assert.True(results[0].State != GitTracking.Failed, results[0].Detail);
            Assert.Equal([GitTracking.Tracked, GitTracking.Untracked], results.Select(result => result.State));
        }
    }
    #endregion

    #region Interface Implementations
    void IDisposable.Dispose()
    {
        ((IDisposable)folder).Dispose();
    }
    #endregion

    #region Static Methods
    /// <summary>
    /// True when Explorer, the shell whose token is taken, runs in this session.
    /// </summary>
    private static bool HasDesktopShell()
    {
        using Process current = Process.GetCurrentProcess();
        int sessionId = current.SessionId;
        Process[] shells = Process.GetProcessesByName("explorer");

        try
        {
            return shells.Any(shell => shell.SessionId == sessionId);
        }
        finally
        {
            foreach (Process shell in shells)
            {
                shell.Dispose();
            }
        }
    }
    #endregion
}
