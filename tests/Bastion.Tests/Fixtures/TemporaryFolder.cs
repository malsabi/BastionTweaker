using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;

namespace Bastion.Tests.Fixtures;

/// <summary>
/// A folder under the temporary directory that tests fill with files, junctions and
/// unreadable folders. Disposing it restores the access rules it changed, removes the
/// junctions without touching their targets and deletes the folder.
/// </summary>
public sealed class TemporaryFolder : IDisposable
{
    #region Fields
    private readonly List<string> deniedFolders = [];
    private readonly List<string> junctions = [];
    #endregion

    #region Properties
    public string Root { get; }
    #endregion

    public TemporaryFolder()
    {
        Root = Path.Join(Path.GetTempPath(), "bastion-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
    }

    #region Public Methods
    public string PathOf(string relativePath)
    {
        return Path.Join(Root, relativePath);
    }

    public string CreateFolder(string relativePath)
    {
        string path = PathOf(relativePath);
        Directory.CreateDirectory(path);
        return path;
    }

    public string CreateFile(string relativePath, int size)
    {
        string path = PathOf(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, new byte[size]);
        return path;
    }

    public string WriteText(string relativePath, string text)
    {
        string path = PathOf(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    /// <summary>
    /// Creates a directory junction with mklink /J, which needs no administrator rights.
    /// </summary>
    public string CreateJunction(string linkRelativePath, string targetPath)
    {
        string linkPath = PathOf(linkRelativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(linkPath)!);

        ProcessStartInfo startInfo = new ProcessStartInfo("cmd.exe") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        startInfo.ArgumentList.Add("/c");
        startInfo.ArgumentList.Add("mklink");
        startInfo.ArgumentList.Add("/J");
        startInfo.ArgumentList.Add(linkPath);
        startInfo.ArgumentList.Add(targetPath);

        using Process process = Process.Start(startInfo)!;
        process.WaitForExit();

        if (process.ExitCode != 0 || !Directory.Exists(linkPath))
            throw new InvalidOperationException($"mklink /J failed: {process.StandardError.ReadToEnd()}");

        junctions.Add(linkPath);
        return linkPath;
    }

    /// <summary>
    /// Denies the current account the right to list the folder, so reading it fails with
    /// access denied while its attributes stay readable.
    /// </summary>
    public string DenyListing(string relativePath)
    {
        string path = CreateFolder(relativePath);
        ChangeListingRule(path, true);
        deniedFolders.Add(path);
        return path;
    }
    #endregion

    #region Private Methods
    private static void ChangeListingRule(string path, bool deny)
    {
        DirectoryInfo folder = new DirectoryInfo(path);
        DirectorySecurity security = folder.GetAccessControl();
        SecurityIdentifier user = WindowsIdentity.GetCurrent().User!;
        FileSystemAccessRule rule = new FileSystemAccessRule(user, FileSystemRights.ListDirectory, AccessControlType.Deny);

        if (deny)
        {
            security.AddAccessRule(rule);
        }
        else
        {
            security.RemoveAccessRule(rule);
        }

        folder.SetAccessControl(security);
    }
    #endregion

    #region Interface Implementations
    void IDisposable.Dispose()
    {
        foreach (string deniedFolder in deniedFolders)
        {
            ChangeListingRule(deniedFolder, false);
        }

        // A recursive delete cannot remove a junction without administrator rights, so
        // each link is removed on its own first; removing a link leaves its target alone.
        // A test may already have removed it.
        foreach (string junction in junctions.Where(junction => new DirectoryInfo(junction).Exists))
        {
            Directory.Delete(junction, false);
        }

        try
        {
            Directory.Delete(Root, true);
            string parent = Path.GetDirectoryName(Root)!;

            if (!Directory.EnumerateFileSystemEntries(parent).Any())
                Directory.Delete(parent);
        }
        catch (IOException)
        {
            // A file still open elsewhere, or another test's folder appeared meanwhile.
        }
    }
    #endregion
}
