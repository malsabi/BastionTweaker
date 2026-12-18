using Bastion.Core.Interfaces;
using Bastion.Core.Models;

namespace Bastion.Tests.Doubles;

/// <summary>
/// Sign-in tasks held in memory; enabling or disabling one changes only its state.
/// </summary>
public sealed class FakeScheduledTaskService : IScheduledTaskService
{
    #region Properties
    public List<ScheduledTaskInfo> Tasks { get; } = [];

    public List<(string Path, bool Enabled)> Changes { get; } = [];
    #endregion

    #region Public Methods
    public IReadOnlyList<ScheduledTaskInfo> GetSignInTasks()
    {
        return Tasks.ToList();
    }

    public void SetEnabled(string taskPath, bool enabled)
    {
        int index = Tasks.FindIndex(task => string.Equals(task.Path, taskPath, StringComparison.OrdinalIgnoreCase));

        if (index < 0)
            throw new InvalidOperationException($"No task '{taskPath}'.");

        Tasks[index] = Tasks[index] with { IsEnabled = enabled };
        Changes.Add((taskPath, enabled));
    }
    #endregion
}
