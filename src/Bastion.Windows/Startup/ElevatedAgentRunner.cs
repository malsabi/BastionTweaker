using System.ComponentModel;
using System.Diagnostics;
using Bastion.Core.Enums;
using Bastion.Core.Interfaces;

namespace Bastion.Windows.Startup;

/// <summary>
/// Runs Bastion.Agent.exe, which sits next to the app, as administrator for one command.
/// Windows shows its prompt; declining it is reported as such.
/// </summary>
public sealed class ElevatedAgentRunner : IElevatedAgentRunner
{
    #region Constants
    private const string RunAsVerb = "runas";
    private const int ConsentDeclinedError = 1223;
    #endregion

    #region Fields
    private readonly string agentPath;
    #endregion

    public ElevatedAgentRunner(string agentPath)
    {
        this.agentPath = agentPath;
    }

    #region Public Methods
    public async Task<ElevatedRunResult> RunAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        if (!File.Exists(agentPath))
            return ElevatedRunResult.Failed;

        ProcessStartInfo startInfo = new ProcessStartInfo(agentPath) { UseShellExecute = true, Verb = RunAsVerb, WindowStyle = ProcessWindowStyle.Hidden };

        foreach (string argument in arguments)
            startInfo.ArgumentList.Add(argument);

        try
        {
            using Process? process = Process.Start(startInfo);

            if (process == null)
                return ElevatedRunResult.Failed;

            await process.WaitForExitAsync(cancellationToken);
            return process.ExitCode == 0 ? ElevatedRunResult.Succeeded : ElevatedRunResult.Failed;
        }
        catch (Win32Exception exception) when (exception.NativeErrorCode == ConsentDeclinedError)
        {
            return ElevatedRunResult.Declined;
        }
    }
    #endregion
}
