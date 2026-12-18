using System.Security.AccessControl;
using System.Security.Principal;
using Bastion.Tests.Doubles;
using Bastion.Tests.Fixtures;
using Bastion.Windows.Security;

namespace Bastion.Tests.Windows;

/// <summary>
/// Rule 1: what an elevated run reads back lives in a folder only administrators and
/// SYSTEM can change, the folder is checked on every start, and Bastion refuses it when
/// anyone else could write to it.
/// </summary>
public sealed class TrustedStorageWorkflowTests
{
    #region Static Fields
    private static readonly SecurityIdentifier administrators = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
    private static readonly SecurityIdentifier users = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null);
    private static readonly SecurityIdentifier creatorOwner = new SecurityIdentifier(WellKnownSidType.CreatorOwnerSid, null);
    #endregion

    #region Public Methods
    [Fact]
    public void TheAccessListBastionCreatesLetsOnlyAdministratorsAndSystemWrite()
    {
        DirectorySecurity security = AdministratorsOnlyPolicy.CreateSecurity();

        Assert.Null(AdministratorsOnlyPolicy.FindProblem(security));
        Assert.True(security.AreAccessRulesProtected);
        Assert.Equal(administrators, security.GetOwner(typeof(SecurityIdentifier)));
    }

    [Fact]
    public void AFolderUsersCanWriteToIsRefused()
    {
        DirectorySecurity security = AdministratorsOnlyPolicy.CreateSecurity();
        security.AddAccessRule(new FileSystemAccessRule(users, FileSystemRights.Modify, AccessControlType.Allow));

        Assert.NotNull(AdministratorsOnlyPolicy.FindProblem(security));
    }

    [Fact]
    public void AFolderWhereUsersMayOnlyAddFilesIsRefused()
    {
        DirectorySecurity security = AdministratorsOnlyPolicy.CreateSecurity();
        security.AddAccessRule(new FileSystemAccessRule(users, FileSystemRights.CreateFiles, AccessControlType.Allow));

        Assert.NotNull(AdministratorsOnlyPolicy.FindProblem(security));
    }

    [Fact]
    public void AnEntryThatOnlyAppliesToNewFilesStillCounts()
    {
        DirectorySecurity security = AdministratorsOnlyPolicy.CreateSecurity();
        security.AddAccessRule(new FileSystemAccessRule(creatorOwner, FileSystemRights.FullControl, InheritanceFlags.ObjectInherit, PropagationFlags.InheritOnly, AccessControlType.Allow));

        Assert.NotNull(AdministratorsOnlyPolicy.FindProblem(security));
    }

    [Fact]
    public void AFolderOwnedByAnotherAccountIsRefused()
    {
        DirectorySecurity security = AdministratorsOnlyPolicy.CreateSecurity();
        security.SetOwner(users);

        Assert.Contains("owned by", AdministratorsOnlyPolicy.FindProblem(security), StringComparison.Ordinal);
    }

    [Fact]
    public void ADenyEntryDoesNotMakeAFolderUntrusted()
    {
        DirectorySecurity security = AdministratorsOnlyPolicy.CreateSecurity();
        security.AddAccessRule(new FileSystemAccessRule(users, FileSystemRights.Write, AccessControlType.Deny));

        Assert.Null(AdministratorsOnlyPolicy.FindProblem(security));
    }

    [Fact]
    public void AnExistingFolderTheUserOwnsIsRefusedBeforeAnythingIsRead()
    {
        using TemporaryFolder folder = new TemporaryFolder();
        string root = folder.CreateFolder("Bastion Tweaker");
        folder.WriteText(@"Bastion Tweaker\settings\settings.json", "{}");
        TrustedDataFolder data = new TrustedDataFolder(root, null, new FixedElevationService(true));

        TrustedStorageException exception = Assert.Throws<TrustedStorageException>(() => data.GetFolder("settings"));

        Assert.Equal(root, exception.FolderPath);
    }

    [Fact]
    public void WithoutAdministratorRightsTheFolderIsNeverCreated()
    {
        using TemporaryFolder folder = new TemporaryFolder();
        string root = folder.PathOf("Bastion Tweaker");
        TrustedDataFolder data = new TrustedDataFolder(root, null, new FixedElevationService(false));

        string settings = data.GetFolder("settings");

        Assert.Equal(Path.Join(root, "settings"), settings);
        Assert.False(Directory.Exists(root));
    }

    [Fact]
    public void AFolderNameCannotLeaveTheDataFolder()
    {
        using TemporaryFolder folder = new TemporaryFolder();
        TrustedDataFolder data = new TrustedDataFolder(folder.PathOf("Bastion Tweaker"), null, new FixedElevationService(false));

        Assert.Throws<ArgumentException>(() => data.GetFolder(@"..\elsewhere"));
        Assert.Throws<ArgumentException>(() => data.GetFolder(@"journal\..\..\elsewhere"));
        Assert.Throws<ArgumentException>(() => data.GetFolder(@"C:\elsewhere"));
        Assert.Throws<ArgumentException>(() => data.GetFolder(@"journal\\startup"));
    }

    [Fact]
    public void AJournalFolderTwoLevelsDownIsHandedOutLikeAnyOther()
    {
        using TemporaryFolder folder = new TemporaryFolder();
        string root = folder.PathOf("Bastion Tweaker");
        TrustedDataFolder data = new TrustedDataFolder(root, null, new FixedElevationService(false));

        Assert.Equal(Path.Join(root, "journal", "startup"), data.GetFolder(@"journal\startup"));
        Assert.False(Directory.Exists(root));
    }

    [Fact]
    public void ElevatedTheFolderIsCreatedWithItsAccessListBeforeAnythingIsWritten()
    {
        if (!new ElevationService().IsProcessElevated())
            Assert.Skip("Creating an administrators-only folder needs an elevated test run.");

        using TemporaryFolder folder = new TemporaryFolder();
        string root = folder.PathOf("Bastion Tweaker");
        folder.WriteText(@"Bastion\journal\clean-1.json", "{\"id\":1}");
        TrustedDataFolder data = new TrustedDataFolder(root, folder.PathOf("Bastion"), new FixedElevationService(true));

        string journal = data.GetFolder("journal");
        string startup = data.GetFolder(@"journal\startup");

        Assert.Null(AdministratorsOnlyPolicy.FindProblem(new DirectoryInfo(root).GetAccessControl()));
        Assert.Null(AdministratorsOnlyPolicy.FindProblem(new DirectoryInfo(journal).GetAccessControl()));
        Assert.Null(AdministratorsOnlyPolicy.FindProblem(new DirectoryInfo(startup).GetAccessControl()));
        Assert.Equal("{\"id\":1}", File.ReadAllText(Path.Join(journal, "clean-1.json")));
        Assert.False(Directory.Exists(folder.PathOf("Bastion")));
    }

    [Fact]
    public void OldDataIsMovedOnceAndNeverOverwritesNewerData()
    {
        using TemporaryFolder folder = new TemporaryFolder();
        string legacy = folder.CreateFolder("Bastion");
        folder.WriteText(@"Bastion\exclusions\exclusions.json", "old");
        folder.WriteText(@"Bastion\plans\plan-a.json", "plan");
        folder.WriteText(@"Trusted\exclusions\exclusions.json", "new");
        string outside = folder.CreateFolder("Outside");
        folder.WriteText(@"Outside\secret.txt", "secret");
        folder.CreateJunction(@"Bastion\linked", outside);
        List<string> verified = [];

        int copied = LegacyDataMigration.Move(legacy, folder.PathOf("Trusted"), verified.Add);

        Assert.Equal(1, copied);
        Assert.Equal("new", File.ReadAllText(folder.PathOf(@"Trusted\exclusions\exclusions.json")));
        Assert.Equal("plan", File.ReadAllText(folder.PathOf(@"Trusted\plans\plan-a.json")));
        Assert.False(Directory.Exists(folder.PathOf(@"Trusted\linked")));
        Assert.True(File.Exists(folder.PathOf(@"Outside\secret.txt")));
        Assert.False(Directory.Exists(legacy));
        Assert.Equal(2, verified.Count);
    }
    #endregion
}
