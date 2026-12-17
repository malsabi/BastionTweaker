using System.Diagnostics;
using System.Text;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;

namespace Bastion.Windows.Processes;

/// <summary>
/// Runs a command-line tool without a window and captures both output streams. The
/// process is killed, with its children, when the timeout passes or the caller cancels.
/// </summary>
public sealed class ProcessRunner : IProcessRunner
{
    #region Constants
    private const int ReadBufferSize = 4096;
    #endregion

    #region Public Methods
    public async Task<ProcessResult> RunAsync(string fileName, IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string> environment, string? workingDirectory, TimeSpan timeout, CancellationToken cancellationToken)
    {
        ProcessStartInfo startInfo = CreateStartInfo(fileName, arguments, environment, workingDirectory);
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

    /// <summary>
    /// Reads standard output as UTF-8 up to the first separator and stops the program
    /// there, with its children, so a long listing is never read in full.
    /// </summary>
    public async Task<ProcessResult> RunUntilFirstRecordAsync(string fileName, IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string> environment, string? workingDirectory, char separator, TimeSpan timeout, CancellationToken cancellationToken)
    {
        ProcessStartInfo startInfo = CreateStartInfo(fileName, arguments, environment, workingDirectory);
        startInfo.StandardOutputEncoding = Encoding.UTF8;
        startInfo.StandardErrorEncoding = Encoding.UTF8;

        using Process process = Process.Start(startInfo) ?? throw new InvalidOperationException($"'{fileName}' could not be started.");
        using CancellationTokenSource timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);

        Task<string> errorTask = process.StandardError.ReadToEndAsync(timeoutSource.Token);
        StringBuilder record = new StringBuilder();
        char[] buffer = new char[ReadBufferSize];

        try
        {
            while (true)
            {
                int read = await process.StandardOutput.ReadAsync(buffer.AsMemory(), timeoutSource.Token);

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
    private static ProcessStartInfo CreateStartInfo(string fileName, IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string> environment, string? workingDirectory)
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

        return startInfo;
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
