namespace Bastion.Core.Models;

/// <summary>
/// What a finished child process returned.
/// </summary>
public sealed class ProcessResult
{
    #region Properties
    public int ExitCode { get; init; }

    public string Output { get; init; } = string.Empty;

    public string ErrorOutput { get; init; } = string.Empty;

    /// <summary>
    /// True when the caller stopped the process after the first record of its output,
    /// so the exit code and error output are not meaningful.
    /// </summary>
    public bool StoppedEarly { get; init; }
    #endregion
}
