using System.Globalization;
using System.Text;
using Bastion.Agent.Enums;
using Bastion.Agent.Interfaces;
using Bastion.Core.Interfaces;

namespace Bastion.Agent.Hosting;

/// <summary>
/// Runs one agent invocation: picks the command named by the first argument,
/// confirms the process is elevated when the command needs it, and runs the command
/// with the remaining arguments. With no arguments, or a help switch, it prints the usage text.
/// </summary>
public sealed class AgentApplication
{
    #region Constants
    private const string UsageHeader = "Usage: Bastion.Agent <command> [arguments]";
    private const string CommandsHeader = "Commands:";
    private const string NoCommandsLine = "  (no commands are available in this version)";
    #endregion

    #region Static Fields
    private static readonly string[] helpSwitches = ["help", "--help", "-h", "/?"];
    private static readonly CompositeFormat unknownCommandFormat = CompositeFormat.Parse("Unknown command '{0}'.");
    private static readonly CompositeFormat notElevatedFormat = CompositeFormat.Parse("The command '{0}' needs administrator rights. Start the agent elevated.");
    private static readonly CompositeFormat commandFailedFormat = CompositeFormat.Parse("The command '{0}' failed: {1}");
    private static readonly CompositeFormat commandLineFormat = CompositeFormat.Parse("  {0,-24}{1}");
    #endregion

    #region Fields
    private readonly List<IAgentCommand> commands;
    private readonly IElevationService elevationService;
    private readonly IAgentConsole console;
    #endregion

    public AgentApplication(IEnumerable<IAgentCommand> commands, IElevationService elevationService, IAgentConsole console)
    {
        this.commands = commands.OrderBy(command => command.Name, StringComparer.OrdinalIgnoreCase).ToList();
        this.elevationService = elevationService;
        this.console = console;
    }

    #region Public Methods
    /// <summary>
    /// Runs the invocation described by the command-line arguments and returns the
    /// exit code for the process.
    /// </summary>
    public async Task<AgentExitCode> RunAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        if (arguments.Count == 0 || IsHelpSwitch(arguments[0]))
        {
            WriteUsage(console.Output);
            return AgentExitCode.Success;
        }

        string commandName = arguments[0];
        IAgentCommand? command = commands.FirstOrDefault(candidate => string.Equals(candidate.Name, commandName, StringComparison.OrdinalIgnoreCase));

        if (command == null)
        {
            console.ErrorOutput.WriteLine(string.Format(CultureInfo.InvariantCulture, unknownCommandFormat, commandName));
            WriteUsage(console.ErrorOutput);
            return AgentExitCode.UsageError;
        }

        if (command.RequiresElevation && !elevationService.IsProcessElevated())
        {
            console.ErrorOutput.WriteLine(string.Format(CultureInfo.InvariantCulture, notElevatedFormat, command.Name));
            return AgentExitCode.NotElevated;
        }

        return await ExecuteCommandAsync(command, arguments.Skip(1).ToList(), cancellationToken);
    }
    #endregion

    #region Private Methods
    private async Task<AgentExitCode> ExecuteCommandAsync(IAgentCommand command, IReadOnlyList<string> commandArguments, CancellationToken cancellationToken)
    {
        try
        {
            return await command.ExecuteAsync(commandArguments, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            console.ErrorOutput.WriteLine(string.Format(CultureInfo.InvariantCulture, commandFailedFormat, command.Name, exception.Message));
            return AgentExitCode.CommandFailed;
        }
    }

    private void WriteUsage(TextWriter writer)
    {
        writer.WriteLine(UsageHeader);
        writer.WriteLine();
        writer.WriteLine(CommandsHeader);

        if (commands.Count == 0)
            writer.WriteLine(NoCommandsLine);

        foreach (IAgentCommand command in commands)
        {
            writer.WriteLine(string.Format(CultureInfo.InvariantCulture, commandLineFormat, command.Name, command.Description));
        }
    }

    private static bool IsHelpSwitch(string argument)
    {
        return helpSwitches.Contains(argument, StringComparer.OrdinalIgnoreCase);
    }
    #endregion
}
