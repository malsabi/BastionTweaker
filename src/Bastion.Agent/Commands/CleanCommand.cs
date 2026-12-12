using Bastion.Agent.Enums;
using Bastion.Agent.Interfaces;

namespace Bastion.Agent.Commands;

/// <summary>
/// "clean storage [--plan]": plans the deletion of safe storage findings.
/// </summary>
public sealed class CleanCommand : IAgentCommand
{
    #region Properties
    public string Name
    {
        get
        {
            return "clean";
        }
    }

    public string Description
    {
        get
        {
            return "storage [--plan]  Plan the deletion of safe findings.";
        }
    }

    public bool RequiresElevation
    {
        get
        {
            return false;
        }
    }
    #endregion

    #region Public Methods
    public Task<AgentExitCode> ExecuteAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }
    #endregion
}
