namespace Bastion.Windows.Install;

/// <summary>
/// Checks a folder against a build's file list: every listed file is there, is a plain
/// file and has the listed SHA-256, and the folder holds nothing else.
/// </summary>
public static class PackageVerifier
{
    #region Static Methods
    /// <summary>
    /// Null when the folder matches; otherwise the first problem, naming the file.
    /// </summary>
    public static string? FindMismatch(string folder, IntegrityManifest manifest)
    {
        foreach (KeyValuePair<string, string> file in manifest.Files.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
        {
            string path = Path.Join(folder, file.Key);
            FileInfo info = new FileInfo(path);

            if (!info.Exists)
                return $"{file.Key} is missing.";

            if (info.LinkTarget != null || info.Attributes.HasFlag(FileAttributes.ReparsePoint))
                return $"{file.Key} is a link.";

            if (!string.Equals(IntegrityManifest.HashFile(path), file.Value, StringComparison.OrdinalIgnoreCase))
                return $"{file.Key} does not match this build.";
        }

        System.IO.EnumerationOptions options = new System.IO.EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0, IgnoreInaccessible = false };

        foreach (string path in Directory.EnumerateFileSystemEntries(folder, "*", options))
        {
            string relativePath = Path.GetRelativePath(folder, path);

            if (File.Exists(path) && !manifest.Files.ContainsKey(relativePath))
                return $"{relativePath} is not part of this build.";

            if (Directory.Exists(path) && new DirectoryInfo(path).LinkTarget != null)
                return $"{relativePath} is a link.";
        }

        return null;
    }
    #endregion
}
