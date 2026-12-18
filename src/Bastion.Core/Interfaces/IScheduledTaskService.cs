using Bastion.Core.Models;

namespace Bastion.Core.Interfaces;

/// <summary>
/// Reads third-party scheduled tasks, those that start at sign-in and those that run in
/// the background, and enables or disables them.
/// </summary>
public interface IScheduledTaskService
{
    public IReadOnlyList<ScheduledTaskInfo> GetTasks();

    /// <summary>
    /// Throws <see cref="UnauthorizedAccessException"/> without the rights to change it.
    /// </summary>
    public void SetEnabled(string taskPath, bool enabled);
}
