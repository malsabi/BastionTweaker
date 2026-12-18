using Bastion.Core.Models;

namespace Bastion.Core.Interfaces;

/// <summary>
/// Reads scheduled tasks that start at sign-in, and enables or disables them.
/// </summary>
public interface IScheduledTaskService
{
    public IReadOnlyList<ScheduledTaskInfo> GetSignInTasks();

    /// <summary>
    /// Throws <see cref="UnauthorizedAccessException"/> without the rights to change it.
    /// </summary>
    public void SetEnabled(string taskPath, bool enabled);
}
