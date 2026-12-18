using System.Security;
using Bastion.Core.Enums;
using Bastion.Windows.Install;

namespace Bastion.Windows.AutoScan;

/// <summary>
/// The Task Scheduler XML of an automatic scan task. The program is always
/// Bastion.Agent.exe in the installed folder and the arguments are fixed ("auto-scan
/// sign-in" or "auto-scan weekly"): nothing in the command line comes from a folder a
/// normal process can change. The task runs for administrators with highest privileges,
/// so no permission prompt appears, and never twice at once.
/// </summary>
public static class AutoScanTaskDefinition
{
    #region Constants
    public const string FolderPath = @"\Bastion Tweaker";
    public const string SignInTaskName = "Scan at sign-in";
    public const string WeeklyTaskName = "Weekly scan";
    public const string SignInArguments = "auto-scan sign-in";
    public const string WeeklyArguments = "auto-scan weekly";
    private const string AdministratorsSid = "S-1-5-32-544";
    #endregion

    #region Static Methods
    public static string TaskName(AutoScanTrigger trigger)
    {
        return trigger == AutoScanTrigger.SignIn ? SignInTaskName : WeeklyTaskName;
    }

    public static string Arguments(AutoScanTrigger trigger)
    {
        return trigger == AutoScanTrigger.SignIn ? SignInArguments : WeeklyArguments;
    }

    /// <summary>
    /// The task for the trigger, starting the agent in <paramref name="installedFolder"/>,
    /// which callers take only from <see cref="InstallLocation.InstalledFolder"/>.
    /// </summary>
    public static string Build(AutoScanTrigger trigger, string installedFolder)
    {
        string agent = SecurityElement.Escape(Path.Join(installedFolder, InstallLocation.AgentFileName));
        string folder = SecurityElement.Escape(installedFolder);
        string triggerXml = trigger == AutoScanTrigger.SignIn
            ? "<LogonTrigger><Enabled>true</Enabled><Delay>PT1M</Delay></LogonTrigger>"
            : "<CalendarTrigger><StartBoundary>2026-01-04T10:00:00</StartBoundary><Enabled>true</Enabled><ScheduleByWeek><DaysOfWeek><Sunday /></DaysOfWeek><WeeksInterval>1</WeeksInterval></ScheduleByWeek></CalendarTrigger>";

        return $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <RegistrationInfo>
                <Author>Bastion Tweaker</Author>
                <Description>Scans for space Bastion Tweaker can clean and shows what it found.</Description>
              </RegistrationInfo>
              <Triggers>{triggerXml}</Triggers>
              <Principals>
                <Principal id="Administrators">
                  <GroupId>{AdministratorsSid}</GroupId>
                  <RunLevel>HighestAvailable</RunLevel>
                </Principal>
              </Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <StartWhenAvailable>true</StartWhenAvailable>
                <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
                <AllowStartOnDemand>true</AllowStartOnDemand>
                <Enabled>true</Enabled>
                <Hidden>false</Hidden>
                <ExecutionTimeLimit>PT2H</ExecutionTimeLimit>
                <Priority>7</Priority>
              </Settings>
              <Actions Context="Administrators">
                <Exec>
                  <Command>"{agent}"</Command>
                  <Arguments>{Arguments(trigger)}</Arguments>
                  <WorkingDirectory>{folder}</WorkingDirectory>
                </Exec>
              </Actions>
            </Task>
            """;
    }
    #endregion
}
