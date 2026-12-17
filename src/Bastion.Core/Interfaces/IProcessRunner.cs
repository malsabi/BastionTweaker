using Bastion.Core.Models;

namespace Bastion.Core.Interfaces;

/// <summary>
/// Runs a command-line tool and captures its output. Detectors use it to ask tools
/// such as dotnet and DISM; tests substitute recorded output.
/// </summary>
public interface IProcessRunner
{
    /// <summary>
    /// Starts the program with the arguments, waits for it to exit and returns its exit
    /// code and output. Environment entries are added to the inherited environment.
    /// Cancelling or exceeding the timeout stops the process and throws.
    /// </summary>
    public Task<ProcessResult> RunAsync(string fileName, IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string> environment, string? workingDirectory, TimeSpan timeout, CancellationToken cancellationToken);

    /// <summary>
    /// Like <see cref="RunAsync"/>, but reads the output only up to the first separator.
    /// When it appears, the process is stopped and the result holds the text before it,
    /// with <see cref="ProcessResult.StoppedEarly"/> set. Otherwise the process runs to
    /// the end and the result is complete.
    /// </summary>
    public Task<ProcessResult> RunUntilFirstRecordAsync(string fileName, IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string> environment, string? workingDirectory, char separator, TimeSpan timeout, CancellationToken cancellationToken);
}
