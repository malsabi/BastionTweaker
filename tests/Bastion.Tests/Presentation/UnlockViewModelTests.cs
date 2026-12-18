using Bastion.Core.Enums;
using Bastion.Core.Models;
using Bastion.Core.Services;
using Bastion.Presentation.Enums;
using Bastion.Presentation.ViewModels;
using Bastion.Tests.Doubles;
using Bastion.Tests.Fixtures;
using Bastion.Windows.Services;
using Bastion.Windows.Unlock;

namespace Bastion.Tests.Presentation;

/// <summary>
/// The Unlock page's four states in the design's words: nothing chosen, nothing holding
/// it, held (apps and services apart) and refused with the reason. "Delete at next
/// restart" needs Bastion installed and says so, and "End process" asks first, naming the
/// app, before anything is ended.
/// </summary>
public sealed class UnlockViewModelTests : IDisposable
{
    #region Constants
    private const string Video = @"C:\Users\alex\Videos\Fabrikam launch.mp4";
    private const string HostsFile = @"C:\Windows\System32\drivers\etc\hosts";
    #endregion

    #region Fields
    private readonly TemporaryFolder folder = new TemporaryFolder();
    private readonly FakeUnlockMachine machine = new FakeUnlockMachine();
    private readonly ScriptedDialogService dialogs = new ScriptedDialogService();
    private readonly UnlockViewModel unlock;
    #endregion

    public UnlockViewModelTests()
    {
        FixedAppDataFolder appData = new FixedAppDataFolder(folder.Root);
        FixedTimeProvider clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 18, 10, 0, 0, TimeSpan.Zero));
        FakeServiceHost serviceHost = new FakeServiceHost(new ServiceInfo { Name = "FabrikamSync", DisplayName = "Fabrikam Sync Service", StartType = ServiceStartType.Automatic, State = ServiceState.Running });
        UnlockLocations locations = new UnlockLocations
        {
            WindowsDirectory = @"C:\Windows",
            ProgramFilesFolders = [@"C:\Program Files"],
            ProtectedFolders = [],
            BastionFolders = [@"C:\ProgramData\Bastion Tweaker"],
            BastionProcessId = 4242,
            AntivirusFolders = []
        };
        UnlockManager manager = new UnlockManager(machine, machine, new UnlockPolicy(locations), new ServiceManager(serviceHost, serviceHost, new ServiceJournal(appData), clock), new PendingDeleteStore(appData), new UnlockJournal(appData), machine, clock);
        unlock = new UnlockViewModel(manager, new ScriptedFolderPicker(), dialogs, new ResourceFileStrings());
        machine.FinalPaths[Video] = Video;
        machine.FinalPaths[HostsFile] = HostsFile;
    }

    #region Public Methods
    [Fact]
    public async Task AnEmptyPathIsNothingChosenAndAFileNobodyHoldsCanBeDeletedAsync()
    {
        await unlock.InspectAsync("  ");

        Assert.True(unlock.IsNothingChosen);

        await unlock.InspectAsync(Video);

        Assert.Equal(UnlockPageState.NothingHolding, unlock.State);
        Assert.Equal("Delete Fabrikam launch.mp4", unlock.DeleteTitle);
        Assert.True(unlock.CanDelete);
        Assert.False(unlock.CanDeleteAtRestart);
    }

    [Fact]
    public async Task APathInsideTheWindowsFolderIsRefusedWithTheReasonAsync()
    {
        await unlock.InspectAsync(HostsFile);

        Assert.Equal(UnlockPageState.Refused, unlock.State);
        Assert.Equal("Bastion won't unlock this file", unlock.RefusalTitle);
        Assert.StartsWith("It is inside the Windows folder.", unlock.RefusalText, StringComparison.Ordinal);
        Assert.False(unlock.ShowsDeleteCard);
    }

    [Fact]
    public async Task HeldListsAppsAndServicesApartAndDeleteAtRestartNeedsTheInstalledAppAsync()
    {
        machine.Holders.AddRange([new FakeHeldProcess(), new FakeHeldProcess { ProcessId = 2240, Name = "Fabrikam Sync Service", Kind = HolderKind.Service, ServiceName = "FabrikamSync" }]);

        await unlock.InspectAsync(Video);

        Assert.Equal(UnlockPageState.Held, unlock.State);
        Assert.Equal(["Fabrikam Video Editor"], unlock.Apps.Select(row => row.Name));
        Assert.Equal(["Fabrikam Sync Service"], unlock.Services.Select(row => row.Name));
        Assert.Equal((false, false), (unlock.CanDelete, unlock.CanDeleteAtRestart));
        Assert.Contains("needs Bastion installed for all users", unlock.DeleteDetail, StringComparison.Ordinal);

        machine.Installed = true;
        await unlock.InspectAsync(Video);

        Assert.True(unlock.CanDeleteAtRestart);
        Assert.Equal("Close the programs above first, or delete it at the next restart. Deleting can't be undone.", unlock.DeleteDetail);
    }

    [Fact]
    public async Task EndProcessAsksAgainstAdviceNamingTheAppBeforeEndingItAsync()
    {
        FakeHeldProcess editor = new FakeHeldProcess();
        machine.Holders.Add(editor);
        await unlock.InspectAsync(Video);
        HolderRowViewModel row = Assert.Single(unlock.Apps);
        dialogs.Answer = false;

        await unlock.EndProcessCommand.ExecuteAsync(row);

        Assert.Equal(["End Fabrikam Video Editor?"], dialogs.AskedAgainstAdvice);
        Assert.Empty(editor.Actions);

        dialogs.Answer = true;
        await unlock.EndProcessCommand.ExecuteAsync(row);

        Assert.Equal(["terminate"], editor.Actions);
    }
    #endregion

    #region Interface Implementations
    void IDisposable.Dispose()
    {
        unlock.Dispose();
        ((IDisposable)folder).Dispose();
    }
    #endregion
}
