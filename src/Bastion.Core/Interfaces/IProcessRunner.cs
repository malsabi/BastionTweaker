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
}
