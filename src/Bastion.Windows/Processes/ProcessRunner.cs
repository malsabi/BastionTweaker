using System.Diagnostics;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;

namespace Bastion.Windows.Processes;

/// <summary>
/// Runs a command-line tool without a window and captures both output streams. The
/// process is killed, with its children, when the timeout passes or the caller cancels.
/// </summary>
public sealed class ProcessRunner : IProcessRunner
{
    #region Public Methods
    public async Task<ProcessResult> RunAsync(string fileName, IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string> environment, string? workingDirectory, TimeSpan timeout, CancellationToken cancellationToken)
    {
        ProcessStartInfo startInfo = new ProcessStartInfo(fileName)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = workingDirectory ?? string.Empty
        };

        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        foreach (KeyValuePair<string, string> variable in environment)
        {
            startInfo.Environment[variable.Key] = variable.Value;
        }

        using Process process = Process.Start(startInfo) ?? throw new InvalidOperationException($"'{fileName}' could not be started.");
        using CancellationTokenSource timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);

        Task<string> outputTask = process.StandardOutput.ReadToEndAsync(timeoutSource.Token);
        Task<string> errorTask = process.StandardError.ReadToEndAsync(timeoutSource.Token);

        try
        {
            await process.WaitForExitAsync(timeoutSource.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(true);

            if (cancellationToken.IsCancellationRequested)
                throw;

            throw new TimeoutException($"'{Path.GetFileName(fileName)}' did not finish within {timeout.TotalMinutes:0} minutes.");
        }

        return new ProcessResult
        {
            ExitCode = process.ExitCode,
            Output = await outputTask,
            ErrorOutput = await errorTask
        };
    }

    public Task<ProcessResult> RunUntilFirstRecordAsync(string fileName, IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string> environment, string? workingDirectory, char separator, TimeSpan timeout, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }
    #endregion
}
