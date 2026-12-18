using System.Diagnostics;
using Bastion.Agent.Enums;
using Bastion.Agent.Interfaces;
using Bastion.Core.Interfaces;
using Bastion.Core.Services;
using Bastion.Windows.Install;

namespace Bastion.Agent.Commands;

/// <summary>
/// "uninstall": what Installed apps runs. Only from the installed copy: removes the
/// scheduled tasks, the shortcut, the Installed apps entry and the notification's Open
/// action, then the installed folder once this process has ended. Bastion's data in
/// %ProgramData%\Bastion Tweaker, History included, is kept.
/// </summary>
public sealed class UninstallCommand : IAgentCommand
{
    #region Constants
    private const string UsageMessage = "Use: uninstall";
    private const string NotInstalledMessage = "Run uninstall from the installed copy of Bastion Tweaker, through Installed apps in Windows Settings.";
    private const string DoneMessage = "Bastion Tweaker was uninstalled. Its data in %ProgramData%\\Bastion Tweaker was kept.";
    #endregion

    #region Fields
    private readonly IInstallLocation installLocation;
    private readonly AutoScanManager autoScanManager;
    private readonly IInstallRegistration registration;
    private readonly IAgentConsole console;
    #endregion

    #region Properties
    public string Name
    {
        get
        {
            return "uninstall";
        }
    }

    public string Description
    {
        get
        {
            return "Remove the installed copy, its scheduled tasks and its Installed apps entry. Installed copy only.";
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

    public UninstallCommand(IInstallLocation installLocation, AutoScanManager autoScanManager, IInstallRegistration registration, IAgentConsole console)
    {
        this.installLocation = installLocation;
        this.autoScanManager = autoScanManager;
        this.registration = registration;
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

        autoScanManager.RemoveAll();
        registration.Unregister();
        RemoveFolderAfterExit(installLocation.InstalledFolder);
        console.Output.WriteLine(DoneMessage);
        return Task.FromResult(AgentExitCode.Success);
    }
    #endregion

    #region Static Methods
    /// <summary>
    /// This process runs from the folder, so Windows' command interpreter removes it a few
    /// seconds after this process ends. rmdir removes links inside without following them.
    /// </summary>
    private static void RemoveFolderAfterExit(string folder)
    {
        string commandInterpreter = Path.Join(Environment.SystemDirectory, "cmd.exe");
        string ping = Path.Join(Environment.SystemDirectory, "PING.EXE");
        ProcessStartInfo startInfo = new ProcessStartInfo
        {
            FileName = commandInterpreter,
            Arguments = $"/d /c \"\"{ping}\" -n 4 127.0.0.1 > nul & rmdir /s /q \"{folder}\"\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Environment.SystemDirectory
        };

        using Process? process = Process.Start(startInfo);
    }
    #endregion
}
