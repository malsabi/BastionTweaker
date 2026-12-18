using Bastion.Agent.Enums;
using Bastion.Agent.Interfaces;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;
using Bastion.Windows.AutoScan;

namespace Bastion.Agent.Commands;

/// <summary>
/// "notify": shows the last automatic scan's notification. Started by "auto-scan" with the
/// user's own rights; takes no arguments and reads only the summary in trusted storage.
/// </summary>
public sealed class NotifyCommand : IAgentCommand
{
    #region Constants
    private const string UsageMessage = "Use: notify";
    private const string NotInstalledMessage = "Notifications are shown only by the installed copy of Bastion Tweaker.";
    private const string NoSummaryMessage = "There is no automatic scan to show.";
    #endregion

    #region Fields
    private readonly IAutoScanSummaryStore summaryStore;
    private readonly IInstallLocation installLocation;
    private readonly IAgentConsole console;
    #endregion

    #region Properties
    public string Name
    {
        get
        {
            return "notify";
        }
    }

    public string Description
    {
        get
        {
            return "Show the last automatic scan's notification. Installed copy only.";
        }
    }

    public bool RequiresElevation
    {
        get
        {
            return false;
        }
    }
    #endregion

    public NotifyCommand(IAutoScanSummaryStore summaryStore, IInstallLocation installLocation, IAgentConsole console)
    {
        this.summaryStore = summaryStore;
        this.installLocation = installLocation;
        this.console = console;
    }

    #region Public Methods
    public Task<AgentExitCode> ExecuteAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        if (arguments.Count != 0)
        {
            console.ErrorOutput.WriteLine(UsageMessage);
            return Task.FromResult(AgentExitCode.UsageError);
        }

        if (!installLocation.IsRunningInstalled())
        {
            console.ErrorOutput.WriteLine(NotInstalledMessage);
            return Task.FromResult(AgentExitCode.CommandFailed);
        }

        AutoScanSummary? summary = summaryStore.Load();

        if (summary == null)
        {
            console.ErrorOutput.WriteLine(NoSummaryMessage);
            return Task.FromResult(AgentExitCode.CommandFailed);
        }

        ToastNotifier.Show(summary);
        return Task.FromResult(AgentExitCode.Success);
    }
    #endregion
}
