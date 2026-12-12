using System.Globalization;
using System.Text;
using Bastion.Agent.Enums;
using Bastion.Agent.Interfaces;
using Bastion.Agent.Serialization;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;

namespace Bastion.Agent.Commands;

/// <summary>
/// "clean storage [--plan] [--build-root &lt;folder&gt;]...": lists exactly what a clean
/// would delete, from the safe findings only, prints it as JSON and saves it so it can
/// be applied later. Planning deletes nothing and is the default.
/// </summary>
public sealed class CleanCommand : IAgentCommand
{
    #region Constants
    private const string StorageSubject = "storage";
    private const string PlanOption = "--plan";
    private const string BuildRootOption = "--build-root";
    private const double BytesPerGibibyte = 1024d * 1024d * 1024d;
    #endregion

    #region Static Fields
    private static readonly CompositeFormat unknownSubjectFormat = CompositeFormat.Parse("Unknown clean subject '{0}'. Use: clean storage [--plan] [--build-root <folder>]...");
    private static readonly CompositeFormat missingValueFormat = CompositeFormat.Parse("The option '{0}' needs a folder after it.");
    private static readonly CompositeFormat repeatedOptionFormat = CompositeFormat.Parse("The option '{0}' is given more than once.");
    private static readonly CompositeFormat unknownOptionFormat = CompositeFormat.Parse("Unknown option '{0}'.");
    private static readonly CompositeFormat plannedFormat = CompositeFormat.Parse("Plan {0}: {1} items, {2} files, {3:0.00} GiB on disk. Nothing was deleted.");
    #endregion

    #region Fields
    private readonly ICleanPlanner planner;
    private readonly ICleanPlanStore planStore;
    private readonly IAgentConsole console;
    #endregion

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
            return "storage [--plan] [--build-root <folder>]...  List what a clean would delete (safe findings only), as JSON. Deletes nothing.";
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

    public CleanCommand(ICleanPlanner planner, ICleanPlanStore planStore, IAgentConsole console)
    {
        this.planner = planner;
        this.planStore = planStore;
        this.console = console;
    }

    #region Public Methods
    public async Task<AgentExitCode> ExecuteAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        if (arguments.Count == 0 || !string.Equals(arguments[0], StorageSubject, StringComparison.OrdinalIgnoreCase))
        {
            console.ErrorOutput.WriteLine(string.Format(CultureInfo.InvariantCulture, unknownSubjectFormat, arguments.Count == 0 ? string.Empty : arguments[0]));
            return AgentExitCode.UsageError;
        }

        StorageScanRequest? request = ParseRequest(arguments.Skip(1).ToList());

        if (request == null)
            return AgentExitCode.UsageError;

        CleanPlan plan = await planner.CreatePlanAsync(request, cancellationToken);
        planStore.Save(plan);

        console.Output.WriteLine(AgentJson.Serialize(plan, AgentJsonContext.Default.CleanPlan));
        console.ErrorOutput.WriteLine(string.Format(CultureInfo.InvariantCulture, plannedFormat, plan.Id, plan.Items.Count, plan.TotalFileCount, plan.TotalSizeOnDisk / BytesPerGibibyte));
        return AgentExitCode.Success;
    }
    #endregion

    #region Private Methods
    private StorageScanRequest? ParseRequest(List<string> options)
    {
        List<string> buildRoots = [];
        bool planSeen = false;

        for (int index = 0; index < options.Count; index++)
        {
            string option = options[index];

            if (string.Equals(option, PlanOption, StringComparison.OrdinalIgnoreCase))
            {
                if (planSeen)
                {
                    console.ErrorOutput.WriteLine(string.Format(CultureInfo.InvariantCulture, repeatedOptionFormat, option));
                    return null;
                }

                planSeen = true;
                continue;
            }

            if (!string.Equals(option, BuildRootOption, StringComparison.OrdinalIgnoreCase))
            {
                console.ErrorOutput.WriteLine(string.Format(CultureInfo.InvariantCulture, unknownOptionFormat, option));
                return null;
            }

            if (index + 1 >= options.Count)
            {
                console.ErrorOutput.WriteLine(string.Format(CultureInfo.InvariantCulture, missingValueFormat, BuildRootOption));
                return null;
            }

            index++;
            buildRoots.Add(options[index]);
        }

        return new StorageScanRequest { BuildRoots = buildRoots };
    }
    #endregion
}
