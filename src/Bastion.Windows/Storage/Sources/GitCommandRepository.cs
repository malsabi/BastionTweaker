using System.ComponentModel;
using Bastion.Core.Enums;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;

namespace Bastion.Windows.Storage.Sources;

/// <summary>
/// Asks the git command line whether it tracks anything inside a folder. Bastion never
/// reads a repository's index itself.
///
/// A repository's own configuration can make git start other programs, so git is run
/// with care: by the full path found on PATH at start-up; with the Windows system folder
/// as its working folder and the scanned folder passed with -C; with the repository's
/// file-system monitor and hooks switched off (-c core.fsmonitor=false -c core.hooksPath=);
/// with English messages, no prompts and no optional locks. Git always runs with the
/// signed-in user's own rights: the runner given here starts it with the user's
/// non-elevated token when Bastion is elevated, and when that is not possible git is not
/// run and the answer is <see cref="GitTracking.Failed"/>, so the folder goes to review.
///
/// The same care applies when git is asked for the top folder of a repository.
///
/// Only one tracked file is needed, so git's listing is read up to its first entry and
/// git is stopped there.
/// </summary>
public sealed class GitCommandRepository : IGitRepository
{
    #region Constants
    private const string NotRepositoryMessage = "not a git repository";
    private const char RecordSeparator = '\0';
    #endregion

    #region Static Fields
    private static readonly TimeSpan timeout = TimeSpan.FromSeconds(30);

    private static readonly Dictionary<string, string> gitEnvironment = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["LC_ALL"] = "C",
        ["LANGUAGE"] = "C",
        ["GIT_TERMINAL_PROMPT"] = "0",
        ["GIT_OPTIONAL_LOCKS"] = "0"
    };
    #endregion

    #region Fields
    private readonly IProcessRunner processRunner;
    private readonly string? gitPath;
    #endregion

    /// <summary>
    /// Creates the service for the git executable at <paramref name="gitPath"/>, a full
    /// path, or null when git is not installed. <paramref name="processRunner"/> must run
    /// programs with the user's own rights, such as <see cref="Processes.UserRightsProcessRunner"/>.
    /// </summary>
    public GitCommandRepository(IProcessRunner processRunner, string? gitPath)
    {
        this.processRunner = processRunner;
        this.gitPath = gitPath;
    }

    #region Public Methods
    public async Task<GitTrackingResult> GetTrackingAsync(string folder, CancellationToken cancellationToken)
    {
        if (gitPath == null)
            return new GitTrackingResult { State = GitTracking.GitNotInstalled };

        string[] arguments = ["-c", "core.fsmonitor=false", "-c", "core.hooksPath=", "-C", folder, "ls-files", "-z", "--cached", "--", "."];
        ProcessResult result;

        try
        {
            result = await processRunner.RunUntilFirstRecordAsync(gitPath, arguments, gitEnvironment, Environment.SystemDirectory, RecordSeparator, timeout, cancellationToken);
        }
        catch (Win32Exception)
        {
            return new GitTrackingResult { State = GitTracking.GitNotInstalled };
        }
        catch (TimeoutException exception)
        {
            return new GitTrackingResult { State = GitTracking.Failed, Detail = exception.Message };
        }
        catch (InvalidOperationException exception)
        {
            return new GitTrackingResult { State = GitTracking.Failed, Detail = exception.Message };
        }

        if (result.StoppedEarly || (result.ExitCode == 0 && result.Output.Length > 0))
            return new GitTrackingResult { State = GitTracking.Tracked, TrackedFile = ToFullPath(folder, result.Output) };

        if (result.ExitCode == 0)
            return new GitTrackingResult { State = GitTracking.Untracked };

        if (result.ErrorOutput.Contains(NotRepositoryMessage, StringComparison.OrdinalIgnoreCase))
            return new GitTrackingResult { State = GitTracking.NotInRepository };

        return new GitTrackingResult { State = GitTracking.Failed, Detail = FirstLine(result.ErrorOutput) ?? $"git exited with code {result.ExitCode}." };
    }

    public async Task<string?> FindRepositoryRootAsync(string folder, CancellationToken cancellationToken)
    {
        if (gitPath == null)
            return null;

        string[] arguments = ["-c", "core.fsmonitor=false", "-c", "core.hooksPath=", "-C", folder, "rev-parse", "--show-toplevel"];
        ProcessResult result;

        try
        {
            result = await processRunner.RunAsync(gitPath, arguments, gitEnvironment, Environment.SystemDirectory, timeout, cancellationToken);
        }
        catch (Win32Exception)
        {
            return null;
        }
        catch (TimeoutException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }

        string? root = FirstLine(result.Output);

        if (result.ExitCode != 0 || root == null || !Path.IsPathFullyQualified(root))
            return null;

        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
    }
    #endregion

    #region Static Methods
    private static string ToFullPath(string folder, string relativePath)
    {
        return Path.GetFullPath(Path.Join(folder, relativePath.Replace('/', Path.DirectorySeparatorChar)));
    }

    private static string? FirstLine(string text)
    {
        string? line = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();
        return string.IsNullOrEmpty(line) ? null : line;
    }
    #endregion
}
