using Bastion.Core.Enums;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;
using Bastion.Core.Services;
using Bastion.Presentation.ViewModels;
using Bastion.Tests.Doubles;
using Bastion.Tests.Fixtures;
using Bastion.Windows.Startup;

namespace Bastion.Tests.Startup;

/// <summary>
/// Reading and toggling startup entries against a fake registry and task source.
///
/// Run keys and Startup folder items are turned off and on through Task Manager's
/// StartupApproved values, scheduled tasks are disabled and enabled, and nothing is ever
/// deleted. Every change is journaled and can be undone. Entries that need administrator
/// rights are handed to the elevated agent; when the prompt is declined, the toggle goes
/// back and says so.
/// </summary>
public sealed class StartupWorkflowTests : IDisposable
{
    #region Constants
    private const string SteamPath = @"D:\Steam\steam.exe";
    private const string NotesPath = @"C:\Tools\notes.exe";
    #endregion

    #region Static Fields
    private static readonly DateTimeOffset now = new DateTimeOffset(2026, 12, 18, 9, 30, 0, TimeSpan.Zero);
    #endregion

    #region Fields
    private readonly TemporaryFolder folder = new TemporaryFolder();
    private readonly FakeRegistry registry = new FakeRegistry();
    private readonly FakeScheduledTaskService tasks = new FakeScheduledTaskService();
    private readonly FixedFileDescriber describer = new FixedFileDescriber();
    private readonly FixedShortcutReader shortcuts = new FixedShortcutReader();
    private readonly RecordingElevatedAgentRunner agent = new RecordingElevatedAgentRunner();
    private readonly FixedTimeProvider time = new FixedTimeProvider(now);
    private readonly StartupJournal journal;
    private readonly StartupFolderPaths startupFolders;
    private readonly string userStartupFolder;
    #endregion

    public StartupWorkflowTests()
    {
        journal = new StartupJournal(new FixedAppDataFolder(folder.CreateFolder("BastionData")));
        userStartupFolder = folder.CreateFolder(@"Users\alice\Startup");
        startupFolders = new StartupFolderPaths(userStartupFolder, folder.CreateFolder(@"ProgramData\StartUp"));

        registry.SetString(RegistryRoot.CurrentUser, RegistryRunSource.RunKey, "Steam", $"\"{SteamPath}\" -silent");
        registry.SetString(RegistryRoot.CurrentUser, RegistryRunSource.RunKey, "Fabrikam Chat", @"C:\Users\alice\AppData\Local\Fabrikam\chat.exe --minimized");
        registry.WriteBinary(RegistryRoot.CurrentUser, StartupApproval.RunKey, "Fabrikam Chat", StartupApproval.Create(false, now.AddDays(-5)));
        registry.SetString(RegistryRoot.LocalMachine, RegistryRunSource.RunKey, "ContosoTray", @"%ProgramFiles%\Contoso\ContosoTray.exe");
        registry.SetString(RegistryRoot.LocalMachine, RegistryRunSource.Run32Key, "VMware User Process", "\"C:\\Program Files (x86)\\Litware\\helper.exe\" /background");
        registry.WriteBinary(RegistryRoot.LocalMachine, StartupApproval.Run32Key, "VMware User Process", StartupApproval.Create(false, now.AddDays(-5)));
        describer.Descriptions[SteamPath] = new FileDescription("Steam", "Valve Corporation");
        describer.Descriptions[Environment.ExpandEnvironmentVariables(@"%ProgramFiles%\Contoso\ContosoTray.exe")] = new FileDescription("Contoso tray", "Contoso Ltd");

        folder.WriteText(@"Users\alice\Startup\Notes.lnk", "shortcut");
        folder.WriteText(@"Users\alice\Startup\desktop.ini", "[.ShellClassInfo]");
        shortcuts.Targets["Notes.lnk"] = NotesPath;

        tasks.Tasks.Add(new ScheduledTaskInfo { Path = @"\Samsung Magician", Name = "Samsung Magician", Command = "\"C:\\Program Files (x86)\\Samsung\\Samsung Magician\\SamsungMagician.exe\"", Author = "SamsungMagician", IsEnabled = true, NeedsAdministrator = true });
        tasks.Tasks.Add(new ScheduledTaskInfo { Path = @"\ExitLag", Name = "ExitLag", Command = @"C:\Program Files\ExitLag\exitlag_autostart.exe", IsEnabled = true });
        registry.ResetWriteCount();
    }

    #region Public Methods
    [Fact]
    public async Task EveryEntryIsReadIntoItsGroupWithItsStateAndSource()
    {
        StartupViewModel startup = await LoadAsync(CreateManager(false));

        Assert.Equal(["Contoso tray", "Fabrikam Chat", "Steam", "VMware User Process"], startup.Groups[0].Entries.Select(row => row.Name));
        StartupEntryViewModel steam = Row(startup, "Steam");
        Assert.Equal(("Valve Corporation", "Registry, this user", true, false), (steam.Publisher, steam.SourceText, steam.IsEnabled, steam.NeedsAdministrator));
        StartupEntryViewModel chat = Row(startup, "Fabrikam Chat");
        Assert.Equal(("Unknown publisher", false), (chat.Publisher, chat.IsEnabled));
        StartupEntryViewModel security = Row(startup, "Contoso tray");
        Assert.Equal(("Contoso Ltd", "Registry, all users", true, true), (security.Publisher, security.SourceText, security.IsEnabled, security.NeedsAdministrator));
        StartupEntryViewModel vmware = Row(startup, "VMware User Process");
        Assert.Equal(("Registry, all users (32-bit)", false, true), (vmware.SourceText, vmware.IsEnabled, vmware.NeedsAdministrator));

        StartupEntryViewModel notes = Assert.Single(startup.Groups[1].Entries);
        Assert.Equal(("Notes", NotesPath, "Startup folder, this user", true, false), (notes.Name, notes.Command, notes.SourceText, notes.IsEnabled, notes.NeedsAdministrator));

        Assert.Equal(["ExitLag", "Samsung Magician"], startup.Groups[2].Entries.Select(row => row.Name));
        Assert.Equal(("Unknown publisher", "Scheduled task, at sign-in", false), (Row(startup, "ExitLag").Publisher, Row(startup, "ExitLag").SourceText, Row(startup, "ExitLag").NeedsAdministrator));
        Assert.Equal(("SamsungMagician", true), (Row(startup, "Samsung Magician").Publisher, Row(startup, "Samsung Magician").NeedsAdministrator));
        Assert.Equal("5 of 7 turned on", startup.CountText);
    }

    [Fact]
    public async Task TurningARunEntryOffAndOnUsesTaskManagersValueAndKeepsTheEntry()
    {
        StartupViewModel startup = await LoadAsync(CreateManager(false));
        StartupEntryViewModel steam = Row(startup, "Steam");

        steam.IsEnabled = false;

        byte[] off = registry.ReadBinary(RegistryRoot.CurrentUser, StartupApproval.RunKey, "Steam")!;
        Assert.Equal(12, off.Length);
        Assert.Equal(3, off[0]);
        Assert.Equal(now.ToFileTime(), BitConverter.ToInt64(off, 4));
        Assert.Contains(registry.ReadStrings(RegistryRoot.CurrentUser, RegistryRunSource.RunKey), value => value.Name == "Steam");
        StartupChange change = Assert.Single(journal.ReadAll());
        Assert.Equal(("RegistryCurrentUser:Steam", "Steam", true, false), (change.EntryId, change.EntryName, change.WasEnabled, change.IsEnabled));
        Assert.Equal("4 of 7 turned on", startup.CountText);

        steam.IsEnabled = true;

        Assert.Equal([2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], registry.ReadBinary(RegistryRoot.CurrentUser, StartupApproval.RunKey, "Steam"));
        Assert.Equal(2, journal.ReadAll().Count);
        Assert.Empty(agent.Runs);
        Assert.False(startup.HasMessage);
    }

    [Fact]
    public async Task AnAllUsersEntryIsChangedByTheElevatedAgent()
    {
        StartupViewModel startup = await LoadAsync(CreateManager(false));
        StartupEntryViewModel security = Row(startup, "Contoso tray");

        security.IsEnabled = false;

        Assert.Equal(["startup", "set", "RegistryAllUsers:ContosoTray", "off"], Assert.Single(agent.Runs));
        Assert.Equal(0, registry.WriteCount);
        Assert.False(security.IsEnabled);
        Assert.False(startup.HasMessage);
    }

    [Fact]
    public async Task DecliningTheAdministratorPromptPutsTheToggleBack()
    {
        agent.Result = ElevatedRunResult.Declined;
        StartupViewModel startup = await LoadAsync(CreateManager(false));
        StartupEntryViewModel vmware = Row(startup, "VMware User Process");

        vmware.IsEnabled = true;

        Assert.False(vmware.IsEnabled);
        Assert.True(vmware.CanToggle);
        Assert.Equal("VMware User Process was not changed: administrator approval was declined.", startup.MessageText);
        Assert.Equal(0, registry.WriteCount);
        Assert.Empty(journal.ReadAll());
    }

    [Fact]
    public async Task AWriteWindowsRefusesIsHandedToTheElevatedAgent()
    {
        registry.RefusedRoots.Add(RegistryRoot.CurrentUser);
        StartupViewModel startup = await LoadAsync(CreateManager(false));

        Row(startup, "Steam").IsEnabled = false;

        Assert.Equal(["startup", "set", "RegistryCurrentUser:Steam", "off"], Assert.Single(agent.Runs));
        Assert.Empty(journal.ReadAll());
    }

    [Fact]
    public async Task TheElevatedAgentChangesAllUsersEntriesItselfAndJournalsThem()
    {
        StartupManager elevated = CreateManager(true);

        StartupChangeResult result = await elevated.SetEnabledAsync("RegistryAllUsers:ContosoTray", false, TestContext.Current.CancellationToken);

        Assert.Equal(StartupChangeResult.Changed, result);
        Assert.Equal(3, registry.ReadBinary(RegistryRoot.LocalMachine, StartupApproval.RunKey, "ContosoTray")![0]);
        Assert.Equal("RegistryAllUsers:ContosoTray", Assert.Single(journal.ReadAll()).EntryId);
        Assert.Empty(agent.Runs);
    }

    [Fact]
    public async Task ScheduledTasksAreDisabledAndEnabledNeverDeleted()
    {
        StartupViewModel startup = await LoadAsync(CreateManager(false));

        Row(startup, "ExitLag").IsEnabled = false;
        Row(startup, "Samsung Magician").IsEnabled = false;

        Assert.Equal([(@"\ExitLag", false)], tasks.Changes);
        Assert.Equal(2, tasks.Tasks.Count);
        Assert.Equal(StartupLocation.ScheduledTask, Assert.Single(journal.ReadAll()).Location);
        Assert.Equal(["startup", "set", @"ScheduledTask:\Samsung Magician", "off"], Assert.Single(agent.Runs));
    }

    [Fact]
    public async Task AStartupFolderItemIsTurnedOffWithoutTouchingTheShortcut()
    {
        StartupViewModel startup = await LoadAsync(CreateManager(false));

        Row(startup, "Notes").IsEnabled = false;

        Assert.Equal(3, registry.ReadBinary(RegistryRoot.CurrentUser, StartupApproval.StartupFolderKey, "Notes.lnk")![0]);
        Assert.True(File.Exists(Path.Join(userStartupFolder, "Notes.lnk")));
        Assert.Equal("StartupFolderCurrentUser:Notes.lnk", Assert.Single(journal.ReadAll()).EntryId);
    }

    [Fact]
    public async Task AJournaledChangeCanBeUndone()
    {
        StartupManager manager = CreateManager(false);
        await manager.SetEnabledAsync("RegistryCurrentUser:Steam", false, TestContext.Current.CancellationToken);
        StartupChange change = Assert.Single(journal.ReadAll());

        StartupChangeResult result = await manager.UndoAsync(change.Id, TestContext.Current.CancellationToken);

        Assert.Equal(StartupChangeResult.Changed, result);
        Assert.Equal(2, registry.ReadBinary(RegistryRoot.CurrentUser, StartupApproval.RunKey, "Steam")![0]);
        StartupChange undo = journal.ReadAll().Single(entry => entry.Id != change.Id);
        Assert.Equal((change.Id, false, true), (undo.RevertsChangeId, undo.WasEnabled, undo.IsEnabled));
        Assert.True(manager.ReadAll().Single(entry => entry.Key == "Steam").IsEnabled);
    }

    [Fact]
    public async Task SearchNarrowsEveryGroupAndSaysWhenNothingMatches()
    {
        StartupViewModel startup = await LoadAsync(CreateManager(false));

        startup.SearchText = "valve";

        Assert.Equal(["Steam"], startup.Groups[0].Entries.Select(row => row.Name));
        Assert.False(startup.Groups[1].HasEntries);
        Assert.Equal("No startup apps match your search.", startup.Groups[1].EmptyText);
        Assert.Equal("5 of 7 turned on", startup.CountText);

        startup.SearchText = string.Empty;

        Assert.Equal(4, startup.Groups[0].Entries.Count);
    }
    #endregion

    #region Private Methods
    private StartupManager CreateManager(bool isElevated)
    {
        List<IStartupSource> sources =
        [
            new RegistryRunSource(registry, describer, time),
            new StartupFolderSource(startupFolders, registry, shortcuts, describer, time),
            new ScheduledTaskSource(tasks, describer)
        ];

        return new StartupManager(sources, journal, new FixedElevationService(isElevated), agent, time);
    }
    #endregion

    #region Static Methods
    private static async Task<StartupViewModel> LoadAsync(StartupManager manager)
    {
        StartupViewModel startup = new StartupViewModel(manager, new ResourceFileStrings());
        await startup.LoadAsync();
        return startup;
    }

    private static StartupEntryViewModel Row(StartupViewModel startup, string name)
    {
        return startup.Groups.SelectMany(group => group.Entries).Single(row => row.Name == name);
    }
    #endregion

    #region Interface Implementations
    void IDisposable.Dispose()
    {
        ((IDisposable)folder).Dispose();
    }
    #endregion
}
