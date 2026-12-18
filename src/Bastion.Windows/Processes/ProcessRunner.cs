using System.Diagnostics;
using System.Text;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;

namespace Bastion.Windows.Processes;

/// <summary>
/// Runs a command-line tool without a window and captures both output streams. The
/// process is killed, with its children, when the timeout passes or the caller cancels.
/// By default the tool runs with this process's rights; <see cref="WithUserToken"/> runs
/// it with the signed-in user's non-elevated token instead.
/// </summary>
public sealed class ProcessRunner : IProcessRunner
{
    #region Constants
    private const int ReadBufferSize = 4096;
    #endregion

    #region Fields
    private readonly IProcessStarter starter;
    #endregion

    public ProcessRunner()
    {
        starter = new DirectProcessStarter();
    }

    internal ProcessRunner(IProcessStarter starter)
    {
        this.starter = starter;
    }

    #region Public Methods
    public async Task<ProcessResult> RunAsync(string fileName, IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string> environment, string? workingDirectory, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using StartedProcess started = starter.Start(fileName, arguments, environment, workingDirectory, null);
        Process process = started.Process;
        using CancellationTokenSource timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);

        Task<string> outputTask = started.Output.ReadToEndAsync(timeoutSource.Token);
        Task<string> errorTask = started.Error.ReadToEndAsync(timeoutSource.Token);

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

    /// <summary>
    /// Reads standard output as UTF-8 up to the first separator and stops the program
    /// there, with its children, so a long listing is never read in full.
    /// </summary>
    public async Task<ProcessResult> RunUntilFirstRecordAsync(string fileName, IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string> environment, string? workingDirectory, char separator, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using StartedProcess started = starter.Start(fileName, arguments, environment, workingDirectory, Encoding.UTF8);
        Process process = started.Process;
        using CancellationTokenSource timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);

        Task<string> errorTask = started.Error.ReadToEndAsync(timeoutSource.Token);
        StringBuilder record = new StringBuilder();
        char[] buffer = new char[ReadBufferSize];

        try
        {
            while (true)
            {
                int read = await started.Output.ReadAsync(buffer.AsMemory(), timeoutSource.Token);

                if (read == 0)
                    break;

                int separatorIndex = Array.IndexOf(buffer, separator, 0, read);

                if (separatorIndex >= 0)
                {
                    record.Append(buffer, 0, separatorIndex);
                    await StopAsync(process, errorTask);
                    return new ProcessResult { Output = record.ToString(), StoppedEarly = true };
                }

                record.Append(buffer, 0, read);
            }

            await process.WaitForExitAsync(timeoutSource.Token);
        }
        catch (OperationCanceledException)
        {
            await StopAsync(process, errorTask);

            if (cancellationToken.IsCancellationRequested)
                throw;

            throw new TimeoutException($"'{Path.GetFileName(fileName)}' did not finish within {timeout.TotalMinutes:0} minutes.");
        }

        return new ProcessResult
        {
            ExitCode = process.ExitCode,
            Output = record.ToString(),
            ErrorOutput = await errorTask
        };
    }
    #endregion

    #region Static Methods
    /// <summary>
    /// A runner that starts programs with the signed-in user's non-elevated token, taken
    /// from the Windows shell. Starting fails with <see cref="UserRightsUnavailableException"/>
    /// when no such token is available.
    /// </summary>
    public static ProcessRunner WithUserToken()
    {
        return new ProcessRunner(new ShellTokenProcessStarter());
    }

    /// <summary>
    /// Kills the program and its children if it is still running, then lets the error
    /// stream reader finish so no read outlives the process object.
    /// </summary>
    private static async Task StopAsync(Process process, Task<string> errorTask)
    {
        try
        {
            if (!process.HasExited)
                process.Kill(true);
        }
        catch (InvalidOperationException)
        {
            // It exited between the check and the kill.
        }

        try
        {
            await errorTask;
        }
        catch (OperationCanceledException)
        {
            // The timeout also cancelled the error reader.
        }
        catch (IOException)
        {
            // The stream closed with the process.
        }
    }
    #endregion
}
