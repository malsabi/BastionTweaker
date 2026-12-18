using Bastion.Core.Enums;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;
using Bastion.Windows.Security;

namespace Bastion.Windows.Install;

/// <summary>
/// Installs Bastion Tweaker for all users into Program Files\Bastion Tweaker. The release
/// zip stays portable; this runs from inside the app.
///
/// Flow: refuse without administrator rights, from the installed copy itself, or without
/// the build's file list; create the folder with its administrators-only access list
/// first, replacing an earlier installed copy; copy each listed file; check every copied
/// file and the folder against the list, and on any mismatch remove the folder and report
/// the file; only then register the shortcut, the Installed apps entry and the
/// notification's Open action. Scheduled tasks are registered later, from the installed
/// copy, when the user turns automatic scans on.
/// </summary>
public sealed class PackageInstaller : IAppInstaller
{
    #region Constants
    private const string NotElevatedMessage = "Installing needs administrator rights.";
    private const string AlreadyInstalledMessage = "This copy is already the installed one.";
    private const string NoManifestMessage = "This copy of Bastion has no list of its files to check against. Install from a release package.";
    #endregion

    #region Fields
    private readonly IElevationService elevationService;
    private readonly IInstallLocation installLocation;
    private readonly IInstallRegistration registration;
    private readonly ISecuredFolderFactory folders;
    private readonly IntegrityManifest? manifest;
    private readonly string sourceFolder;
    #endregion

    public PackageInstaller(IElevationService elevationService, IInstallLocation installLocation, IInstallRegistration registration, ISecuredFolderFactory folders, IntegrityManifest? manifest, string sourceFolder)
    {
        this.elevationService = elevationService;
        this.installLocation = installLocation;
        this.registration = registration;
        this.folders = folders;
        this.manifest = manifest;
        this.sourceFolder = sourceFolder;
    }

    #region Public Methods
    /// <summary>
    /// True when this copy can install: it carries its file list and is not the installed copy.
    /// </summary>
    public bool CanInstall()
    {
        return manifest != null && !installLocation.IsRunningInstalled();
    }

    public InstallOutcome Install()
    {
        if (!elevationService.IsProcessElevated())
            return new InstallOutcome(InstallResult.Refused, NotElevatedMessage);

        if (installLocation.IsRunningInstalled())
            return new InstallOutcome(InstallResult.Refused, AlreadyInstalledMessage);

        if (manifest == null)
            return new InstallOutcome(InstallResult.Refused, NoManifestMessage);

        string target = installLocation.InstalledFolder;
        bool created = false;

        try
        {
            if (Directory.Exists(target))
            {
                // An earlier copy is replaced only when it is still administrators-only.
                folders.Verify(target);
                folders.Remove(target);
            }

            folders.Create(target);
            created = true;
            folders.Verify(target);
            Copy(target);

            string? mismatch = PackageVerifier.FindMismatch(target, manifest);

            if (mismatch != null)
            {
                folders.Remove(target);
                return new InstallOutcome(InstallResult.Mismatch, mismatch);
            }

            registration.Register(target);
            return new InstallOutcome(InstallResult.Installed, target);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or TrustedStorageException or InvalidOperationException)
        {
            if (created)
                TryRemove(target);

            return new InstallOutcome(InstallResult.Failed, exception.Message);
        }
    }
    #endregion

    #region Private Methods
    private void Copy(string target)
    {
        foreach (string relativePath in manifest!.Files.Keys)
        {
            string source = Path.Join(sourceFolder, relativePath);
            string destination = Path.Join(target, relativePath);
            FileInfo sourceInfo = new FileInfo(source);

            if (sourceInfo.LinkTarget != null)
                throw new IOException($"{relativePath} is a link, so it was not copied.");

            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(source, destination, false);
        }
    }

    private void TryRemove(string target)
    {
        try
        {
            folders.Remove(target);
        }
        catch (IOException)
        {
            // Reported through the outcome; the folder stays administrators-only.
        }
        catch (UnauthorizedAccessException)
        {
            // As above.
        }
    }
    #endregion
}
