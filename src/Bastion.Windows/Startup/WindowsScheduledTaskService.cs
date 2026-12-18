using System.Runtime.InteropServices;
using System.Security.Principal;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;

namespace Bastion.Windows.Startup;

/// <summary>
/// Reads the Task Scheduler through its scripting interface (Schedule.Service).
///
/// A task is listed when one of its triggers starts it at sign-in, for everyone or for
/// this user, and its first action runs a program. Windows' own tasks under
/// \Microsoft\Windows are left out. A task that runs with the highest rights or as
/// another account needs administrator rights to change.
/// </summary>
public sealed class WindowsScheduledTaskService : IScheduledTaskService
{
    #region Constants
    private const string ProgId = "Schedule.Service";
    private const string RootFolder = "\\";
    private const string WindowsFolder = @"\Microsoft\Windows";
    private const int IncludeHidden = 1;
    private const int SignInTrigger = 9;
    private const int RunProgramAction = 0;
    private const int HighestRunLevel = 1;
    #endregion

    #region Public Methods
    public IReadOnlyList<ScheduledTaskInfo> GetSignInTasks()
    {
        List<ScheduledTaskInfo> tasks = [];
        CurrentUser user = CurrentUser.Get();

        try
        {
            dynamic service = Connect();
            AddTasks(service.GetFolder(RootFolder), tasks, user);
        }
        catch (COMException)
        {
            // The Task Scheduler is unavailable; there is nothing to list.
        }

        return tasks;
    }

    public void SetEnabled(string taskPath, bool enabled)
    {
        try
        {
            dynamic service = Connect();
            dynamic task = service.GetFolder(RootFolder).GetTask(taskPath);
            task.Enabled = enabled;
        }
        catch (COMException exception)
        {
            throw new InvalidOperationException($"The task '{taskPath}' could not be changed: {exception.Message}", exception);
        }
    }
    #endregion

    #region Static Methods
    private static dynamic Connect()
    {
        Type type = Type.GetTypeFromProgID(ProgId, true)!;
        dynamic service = Activator.CreateInstance(type)!;
        service.Connect();
        return service;
    }

    private static void AddTasks(dynamic folder, List<ScheduledTaskInfo> tasks, CurrentUser user)
    {
        string folderPath = folder.Path;

        if (folderPath.StartsWith(WindowsFolder, StringComparison.OrdinalIgnoreCase))
            return;

        dynamic registered = folder.GetTasks(IncludeHidden);
        int taskCount = registered.Count;

        for (int index = 1; index <= taskCount; index++)
        {
            ScheduledTaskInfo? task = TryRead(registered[index], user);

            if (task != null)
                tasks.Add(task);
        }

        dynamic subfolders = folder.GetFolders(0);
        int folderCount = subfolders.Count;

        for (int index = 1; index <= folderCount; index++)
            AddTasks(subfolders[index], tasks, user);
    }

    private static ScheduledTaskInfo? TryRead(dynamic task, CurrentUser user)
    {
        try
        {
            dynamic definition = task.Definition;

            if (!StartsAtSignIn(definition.Triggers, user))
                return null;

            dynamic actions = definition.Actions;

            if (actions.Count < 1)
                return null;

            dynamic action = actions[1];

            if ((int)action.Type != RunProgramAction)
                return null;

            string program = ((string?)action.Path ?? string.Empty).Trim().Trim('"');

            if (program.Length == 0)
                return null;

            string arguments = (string?)action.Arguments ?? string.Empty;
            string quoted = program.Contains(' ', StringComparison.Ordinal) ? $"\"{program}\"" : program;
            string command = arguments.Length > 0 ? $"{quoted} {arguments}" : quoted;
            dynamic principal = definition.Principal;
            string? runAs = principal.UserId;

            return new ScheduledTaskInfo
            {
                Path = task.Path,
                Name = task.Name,
                Command = command,
                ExecutablePath = Environment.ExpandEnvironmentVariables(program),
                Author = definition.RegistrationInfo.Author,
                IsEnabled = task.Enabled,
                NeedsAdministrator = (int)principal.RunLevel == HighestRunLevel || !user.Matches(runAs)
            };
        }
        catch (COMException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static bool StartsAtSignIn(dynamic triggers, CurrentUser user)
    {
        int count = triggers.Count;

        for (int index = 1; index <= count; index++)
        {
            dynamic trigger = triggers[index];

            if ((int)trigger.Type == SignInTrigger && (bool)trigger.Enabled && user.Matches((string?)trigger.UserId))
                return true;
        }

        return false;
    }
    #endregion

    /// <summary>
    /// The signed-in account, matched by name, DOMAIN\name or SID. No account means
    /// everyone, which also matches.
    /// </summary>
    private sealed class CurrentUser
    {
        #region Fields
        private readonly string name;
        private readonly string? sid;
        #endregion

        private CurrentUser(string name, string? sid)
        {
            this.name = name;
            this.sid = sid;
        }

        #region Public Methods
        public bool Matches(string? account)
        {
            if (string.IsNullOrWhiteSpace(account))
                return true;

            if (sid != null && string.Equals(account, sid, StringComparison.OrdinalIgnoreCase))
                return true;

            int separator = account.LastIndexOf('\\');
            string accountName = separator >= 0 ? account[(separator + 1)..] : account;
            return string.Equals(accountName, name, StringComparison.OrdinalIgnoreCase);
        }
        #endregion

        #region Static Methods
        public static CurrentUser Get()
        {
            using WindowsIdentity identity = WindowsIdentity.GetCurrent();
            return new CurrentUser(Environment.UserName, identity.User?.Value);
        }
        #endregion
    }
}
