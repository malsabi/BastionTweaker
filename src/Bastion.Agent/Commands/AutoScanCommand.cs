using Bastion.Agent.Enums;
using Bastion.Agent.Interfaces;
using Bastion.Core.Enums;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;
using Bastion.Core.Services;
using Bastion.Windows.AutoScan;
using Bastion.Windows.Install;
using Bastion.Windows.Processes;

namespace Bastion.Agent.Commands;

/// <summary>
/// "auto-scan sign-in|weekly": what the scheduled tasks run, only from the installed
/// folder. Scans (never the component store), cleans the safe items only when "Clean safe
/// items automatically" is on, at sign-in deletes what Unlock queued, then shows the
/// notification with the user's own rights through "notify".
/// </summary>
public sealed class AutoScanCommand : IAgentCommand
{
    #region Constants
    private const string SignInTrigger = "sign-in";
    private const string WeeklyTrigger = "weekly";
    private const string UsageMessage = "Use: auto-scan sign-in|weekly";
    private const string NotInstalledMessage = "Automatic scans run only from the installed copy of Bastion Tweaker.";
    private const string TurnedOffMessage = "This automatic scan is turned off.";
    private const string NotifyArguments = "notify";
    #endregion

    #region Fields
    private readonly AutoScanRunner runner;
    private readonly IInstallLocation installLocation;
    private readonly UserRightsLauncher launcher;
    private readonly IAgentConsole console;
    #endregion

    #region Properties
    public string Name
    {
        get
        {
            return "auto-scan";
        }
    }

    public string Description
    {
        get
        {
            return "sign-in|weekly  Run an automatic scan, as the scheduled tasks do. Installed copy only.";
        }
    }

    public bool RequiresElevation
    {
        get
        {
            return true;
        }
    }
    #endregion

    public AutoScanCommand(AutoScanRunner runner, IInstallLocation installLocation, UserRightsLauncher launcher, IAgentConsole console)
    {
        this.runner = runner;
        this.installLocation = installLocation;
        this.launcher = launcher;
        this.console = console;
    }

    #region Public Methods
    public async Task<AgentExitCode> ExecuteAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        AutoScanTrigger? trigger = arguments.Count != 1 ? null : arguments[0].ToLowerInvariant() switch
        {
            SignInTrigger => AutoScanTrigger.SignIn,
            WeeklyTrigger => AutoScanTrigger.Weekly,
            _ => null
        };

        if (trigger == null)
        {
            console.ErrorOutput.WriteLine(UsageMessage);
            return AgentExitCode.UsageError;
        }

        AutoScanRun run = await runner.RunAsync(trigger.Value, cancellationToken);

        if (run.Result == AutoScanRunResult.NotInstalled)
        {
            console.ErrorOutput.WriteLine(NotInstalledMessage);
            return AgentExitCode.CommandFailed;
        }

        if (run.Result == AutoScanRunResult.TurnedOff || run.Summary == null)
        {
            console.ErrorOutput.WriteLine(TurnedOffMessage);
            return AgentExitCode.Success;
        }

        console.Output.WriteLine(AutoScanNotificationText.Title(run.Summary));
        console.Output.WriteLine(AutoScanNotificationText.Body(run.Summary));
        Notify(run.Summary);
        return AgentExitCode.Success;
    }
    #endregion

    #region Private Methods
    /// <summary>
    /// The notification belongs to the signed-in user, so it is shown by the installed
    /// agent started with the user's own rights; it reads the summary from trusted storage.
    /// </summary>
    private void Notify(AutoScanSummary summary)
    {
        try
        {
            launcher.Start(Path.Join(installLocation.InstalledFolder, InstallLocation.AgentFileName), NotifyArguments);
        }
        catch (UserRightsUnavailableException)
        {
            ToastNotifier.Show(summary);
        }
    }
    #endregion
}
