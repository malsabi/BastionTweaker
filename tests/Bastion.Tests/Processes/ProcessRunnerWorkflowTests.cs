using System.Diagnostics;
using Bastion.Core.Models;
using Bastion.Windows.Processes;

namespace Bastion.Tests.Processes;

/// <summary>
/// Reading only the first record of a program's output: the program is stopped as soon as
/// the first separator arrives, instead of being read to the end.
/// </summary>
public sealed class ProcessRunnerWorkflowTests
{
    #region Public Methods
    [Fact]
    public async Task TheProgramIsStoppedAfterTheFirstRecordAsync()
    {
        ProcessRunner runner = new ProcessRunner();
        Stopwatch stopwatch = Stopwatch.StartNew();

        // Prints one line, then would keep running for about half a minute.
        ProcessResult result = await runner.RunUntilFirstRecordAsync(CommandShell(), ["/c", "echo first& ping -n 30 127.0.0.1 >nul& echo second"], new Dictionary<string, string>(), Environment.SystemDirectory, '\n', TimeSpan.FromMinutes(1), TestContext.Current.CancellationToken);

        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(15), $"Took {stopwatch.Elapsed}.");
        Assert.True(result.StoppedEarly);
        Assert.Equal("first", result.Output.TrimEnd('\r'));
    }

    [Fact]
    public async Task OutputWithoutASeparatorIsReadToTheEndAsync()
    {
        ProcessRunner runner = new ProcessRunner();

        ProcessResult result = await runner.RunUntilFirstRecordAsync(CommandShell(), ["/c", "echo only"], new Dictionary<string, string>(), Environment.SystemDirectory, '\0', TimeSpan.FromMinutes(1), TestContext.Current.CancellationToken);

        Assert.False(result.StoppedEarly);
        Assert.Equal(0, result.ExitCode);
        Assert.Equal("only", result.Output.Trim());
    }
    #endregion

    #region Static Methods
    private static string CommandShell()
    {
        return Path.Join(Environment.SystemDirectory, "cmd.exe");
    }
    #endregion
}
