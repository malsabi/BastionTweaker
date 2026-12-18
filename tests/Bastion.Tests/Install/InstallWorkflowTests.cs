using System.Security.Cryptography;
using System.Text;
using Bastion.Core.Enums;
using Bastion.Core.Models;
using Bastion.Tests.Doubles;
using Bastion.Tests.Fixtures;
using Bastion.Windows.Install;
using Bastion.Windows.Security;

namespace Bastion.Tests.Install;

/// <summary>
/// Installing (rule 9): the folder is created with its access list before anything is
/// copied, every copied file is checked against the build's SHA-256 list, a mismatch
/// removes the folder and names the file, and Windows registration happens only after the
/// check passes.
/// </summary>
public sealed class InstallWorkflowTests : IDisposable
{
    #region Fields
    private readonly TemporaryFolder folder = new TemporaryFolder();
    private readonly string source;
    private readonly string target;
    private readonly RecordingFolderFactory folders = new RecordingFolderFactory();
    private readonly RecordingRegistration registration = new RecordingRegistration();
    #endregion

    public InstallWorkflowTests()
    {
        source = Path.Join(folder.Root, "BastionTweaker-win-x64");
        target = Path.Join(folder.Root, "Program Files", "Bastion Tweaker");
        Write("Bastion.exe", "app host");
        Write("Bastion.dll", "app");
        Write("Bastion.Agent.exe", "agent host");
        Write(@"Assets\Bastion.png", "icon");
    }

    #region Public Methods
    [Fact]
    public void TheFolderIsSecuredFirstEveryFileIsCheckedAndOnlyThenWindowsIsTold()
    {
        InstallOutcome outcome = Installer(ManifestOf(source)).Install();

        Assert.Equal(InstallResult.Installed, outcome.Result);
        Assert.Equal(["create (empty)", "verify"], folders.Calls);
        Assert.Equal("agent host", File.ReadAllText(Path.Join(target, "Bastion.Agent.exe")));
        Assert.Equal("icon", File.ReadAllText(Path.Join(target, "Assets", "Bastion.png")));
        Assert.Equal([target], registration.Registered);
        Assert.True(registration.FolderMatchedWhenRegistered);
    }

    [Fact]
    public void AFileThatDoesNotMatchTheListRemovesTheFolderAndIsNamed()
    {
        IntegrityManifest manifest = ManifestOf(source);
        File.WriteAllText(Path.Join(source, "Bastion.Agent.exe"), "changed after the build");

        InstallOutcome outcome = Installer(manifest).Install();

        Assert.Equal(InstallResult.Mismatch, outcome.Result);
        Assert.Contains("Bastion.Agent.exe", outcome.Detail, StringComparison.Ordinal);
        Assert.False(Directory.Exists(target));
        Assert.Empty(registration.Registered);
    }

    [Fact]
    public void AnEarlierCopyOthersCanChangeIsNeitherUsedNorReplaced()
    {
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Join(target, "Bastion.Agent.exe"), "planted");
        folders.Untrusted.Add(target);

        InstallOutcome outcome = Installer(ManifestOf(source)).Install();

        Assert.Equal(InstallResult.Failed, outcome.Result);
        Assert.Equal("planted", File.ReadAllText(Path.Join(target, "Bastion.Agent.exe")));
        Assert.Empty(registration.Registered);
    }

    [Fact]
    public void WithoutTheBuildsFileListOrAdministratorRightsNothingIsInstalled()
    {
        Assert.Equal(InstallResult.Refused, Installer(null).Install().Result);
        Assert.False(Installer(null).CanInstall());

        PackageInstaller notElevated = new PackageInstaller(new FixedElevationService(false), new InstallLocation(target, source), registration, folders, ManifestOf(source), source);
        Assert.Equal(InstallResult.Refused, notElevated.Install().Result);
        Assert.Empty(folders.Calls);
        Assert.Empty(registration.Registered);
    }

    [Theory]
    [InlineData(@"..\Bastion.exe")]
    [InlineData(@"C:\Windows\System32\evil.dll")]
    [InlineData(@"Assets\..\..\evil.dll")]
    [InlineData(@"Bastion.exe:stream")]
    [InlineData(@"\Bastion.exe")]
    public void AListNamingAPathOutsideTheFolderIsRejected(string relativePath)
    {
        string line = $"{new string('a', 64)}  {relativePath}";

        Assert.Null(IntegrityManifest.Parse(line));
    }

    [Fact]
    public void AnExtraFileInTheInstalledFolderIsReported()
    {
        IntegrityManifest manifest = ManifestOf(source);
        File.WriteAllText(Path.Join(source, "version.dll"), "side-loaded");

        Assert.Equal("version.dll is not part of this build.", PackageVerifier.FindMismatch(source, manifest));
    }

    [Fact]
    public void TheListReadsAsSha256sumWritesIt()
    {
        string hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("agent host")));

        IntegrityManifest? manifest = IntegrityManifest.Parse($"{hash}  Bastion.Agent.exe\r\n{hash.ToUpperInvariant()}  Assets/Bastion.png\n");

        Assert.NotNull(manifest);
        Assert.Equal(hash, manifest.Files["bastion.agent.exe"]);
        Assert.Equal(hash, manifest.Files[@"Assets\Bastion.png"]);
    }
    #endregion

    #region Private Methods
    private PackageInstaller Installer(IntegrityManifest? manifest)
    {
        return new PackageInstaller(new FixedElevationService(true), new InstallLocation(target, source), registration, folders, manifest, source);
    }

    private void Write(string relativePath, string text)
    {
        string path = Path.Join(source, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }
    #endregion

    #region Interface Implementations
    void IDisposable.Dispose()
    {
        ((IDisposable)folder).Dispose();
    }
    #endregion

    #region Static Methods
    private static IntegrityManifest ManifestOf(string folder)
    {
        Dictionary<string, string> files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (string path in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            files[Path.GetRelativePath(folder, path)] = IntegrityManifest.HashFile(path);

        return new IntegrityManifest(files);
    }
    #endregion

    /// <summary>
    /// Plain folders that record what was asked of them; a folder in <see cref="Untrusted"/>
    /// fails the check, as one a non-administrator can write to would.
    /// </summary>
    private sealed class RecordingFolderFactory : ISecuredFolderFactory
    {
        #region Properties
        public List<string> Calls { get; } = [];

        public HashSet<string> Untrusted { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        #endregion

        #region Public Methods
        public void Create(string path)
        {
            Calls.Add(Directory.Exists(path) ? "create (exists)" : "create (empty)");
            Directory.CreateDirectory(path);
        }

        public void Verify(string path)
        {
            if (Untrusted.Contains(path))
                throw new TrustedStorageException(path, "Users can write to it.");

            Calls.Add(Directory.EnumerateFileSystemEntries(path).Any() ? "verify (not empty)" : "verify");
        }

        public void Remove(string path)
        {
            Calls.Add("remove");
            Directory.Delete(path, true);
        }
        #endregion
    }

    private sealed class RecordingRegistration : IInstallRegistration
    {
        #region Properties
        public List<string> Registered { get; } = [];

        public bool FolderMatchedWhenRegistered { get; private set; }
        #endregion

        #region Public Methods
        public void Register(string installedFolder)
        {
            Registered.Add(installedFolder);
            FolderMatchedWhenRegistered = File.Exists(Path.Join(installedFolder, "Bastion.Agent.exe"));
        }

        public void Unregister()
        {
            Registered.Clear();
        }
        #endregion
    }
}
