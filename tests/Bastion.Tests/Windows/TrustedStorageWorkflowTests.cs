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
    private static readonly SecurityIdentifier guests = new SecurityIdentifier(WellKnownSidType.BuiltinGuestsSid, null);
    #endregion

    #region Public Methods
    [Fact]
    public void TheAccessListBastionCreatesLetsOnlyAdministratorsAndSystemWrite()
    {
        SkipUnlessElevated();
        using TemporaryFolder folder = new TemporaryFolder();

        DirectorySecurity security = CreateRealFolder(folder, "data", _ => { });

        Assert.Null(AdministratorsOnlyPolicy.FindProblem(security));
        Assert.True(security.AreAccessRulesProtected);
        Assert.Equal(administrators, security.GetOwner(typeof(SecurityIdentifier)));
        TrustedDataFolder.Verify(folder.PathOf("data"));
    }

    [Fact]
    public void AFolderUsersCanWriteToIsRefused()
    {
        SkipUnlessElevated();
        using TemporaryFolder folder = new TemporaryFolder();

        CreateRealFolder(folder, "data", security => security.AddAccessRule(new FileSystemAccessRule(users, FileSystemRights.Modify, AccessControlType.Allow)));

        TrustedStorageException exception = Assert.Throws<TrustedStorageException>(() => TrustedDataFolder.Verify(folder.PathOf("data")));
        Assert.Contains("can change it", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AFolderWhereUsersMayOnlyAddFilesIsRefused()
    {
        SkipUnlessElevated();
        using TemporaryFolder folder = new TemporaryFolder();

        CreateRealFolder(folder, "data", security => security.AddAccessRule(new FileSystemAccessRule(users, FileSystemRights.CreateFiles, AccessControlType.Allow)));

        Assert.Throws<TrustedStorageException>(() => TrustedDataFolder.Verify(folder.PathOf("data")));
    }

    [Fact]
    public void AnEntryThatOnlyAppliesToNewFilesStillCounts()
    {
        SkipUnlessElevated();
        using TemporaryFolder folder = new TemporaryFolder();

        CreateRealFolder(folder, "data", security => security.AddAccessRule(new FileSystemAccessRule(creatorOwner, FileSystemRights.FullControl, InheritanceFlags.ObjectInherit, PropagationFlags.InheritOnly, AccessControlType.Allow)));

        Assert.Throws<TrustedStorageException>(() => TrustedDataFolder.Verify(folder.PathOf("data")));
    }

    [Fact]
    public void AWriteEntryInheritedFromTheParentFolderIsRefused()
    {
        SkipUnlessElevated();
        using TemporaryFolder folder = new TemporaryFolder();
        const InheritanceFlags inheritance = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
        CreateRealFolder(folder, "parent", security => security.AddAccessRule(new FileSystemAccessRule(users, FileSystemRights.Modify, inheritance, PropagationFlags.None, AccessControlType.Allow)));
        string child = folder.CreateFolder(@"parent\child");
        DirectoryInfo childFolder = new DirectoryInfo(child);
        DirectorySecurity owned = childFolder.GetAccessControl(AccessControlSections.Owner);
        owned.SetOwner(administrators);
        childFolder.SetAccessControl(owned);

        DirectorySecurity read = childFolder.GetAccessControl(AccessControlSections.Owner | AccessControlSections.Access);

        Assert.Contains(read.GetAccessRules(false, true, typeof(SecurityIdentifier)).OfType<FileSystemAccessRule>(), rule => users.Equals(rule.IdentityReference));
        Assert.Throws<TrustedStorageException>(() => TrustedDataFolder.Verify(child));
    }

    [Fact]
    public void AFolderOwnedByAnotherAccountIsRefused()
    {
        using TemporaryFolder folder = new TemporaryFolder();
        string own = folder.CreateFolder("data");
        SecurityIdentifier me = WindowsIdentity.GetCurrent().User!;
        DirectorySecurity read = new DirectoryInfo(own).GetAccessControl(AccessControlSections.Owner | AccessControlSections.Access);

        if (!me.Equals(read.GetOwner(typeof(SecurityIdentifier))))
            Assert.Skip("An elevated run creates folders owned by the Administrators group.");

        Assert.Contains("owned by", AdministratorsOnlyPolicy.FindProblem(read), StringComparison.Ordinal);
        Assert.Throws<TrustedStorageException>(() => TrustedDataFolder.Verify(own));
    }

    [Fact]
    public void ALinkIsRefusedWhereverItPoints()
    {
        using TemporaryFolder folder = new TemporaryFolder();
        string target = folder.CreateFolder("target");
        string link = folder.CreateJunction("linked", target);

        TrustedStorageException exception = Assert.Throws<TrustedStorageException>(() => TrustedDataFolder.Verify(link));

        Assert.Contains("link", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ADenyEntryDoesNotMakeAFolderUntrusted()
    {
        SkipUnlessElevated();
        using TemporaryFolder folder = new TemporaryFolder();

        DirectorySecurity security = CreateRealFolder(folder, "data", security => security.AddAccessRule(new FileSystemAccessRule(guests, FileSystemRights.Write, AccessControlType.Deny)));

        Assert.Contains(security.GetAccessRules(true, true, typeof(SecurityIdentifier)).OfType<FileSystemAccessRule>(), rule => rule.AccessControlType == AccessControlType.Deny);
        TrustedDataFolder.Verify(folder.PathOf("data"));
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

    #region Private Methods
    /// <summary>
    /// Creates a real folder with Bastion's access list plus the given change, then reads
    /// the owner and access list back from the disk, as the app does.
    /// </summary>
    private static DirectorySecurity CreateRealFolder(TemporaryFolder folder, string name, Action<DirectorySecurity> change)
    {
        DirectorySecurity wanted = AdministratorsOnlyPolicy.CreateSecurity();
        change(wanted);
        DirectoryInfo directory = new DirectoryInfo(folder.PathOf(name));
        directory.Create(wanted);
        return directory.GetAccessControl(AccessControlSections.Owner | AccessControlSections.Access);
    }

    private static void SkipUnlessElevated()
    {
        if (!new ElevationService().IsProcessElevated())
            Assert.Skip("Giving a folder to the Administrators group needs an elevated test run; CI and the end-to-end machine run it.");
    }
    #endregion
}
