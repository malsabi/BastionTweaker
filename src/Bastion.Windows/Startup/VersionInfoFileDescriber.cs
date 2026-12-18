using System.Diagnostics;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;

namespace Bastion.Windows.Startup;

/// <summary>
/// Reads a program's description and company from its version resource.
/// </summary>
public sealed class VersionInfoFileDescriber : IFileDescriber
{
    #region Public Methods
    public FileDescription? Describe(string path)
    {
        if (!File.Exists(path))
            return null;

        try
        {
            FileVersionInfo info = FileVersionInfo.GetVersionInfo(path);
            string? description = Clean(info.FileDescription);
            string? company = Clean(info.CompanyName);
            return description == null && company == null ? null : new FileDescription(description, company);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
    }
    #endregion

    #region Static Methods
    private static string? Clean(string? text)
    {
        string? trimmed = text?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
    #endregion
}
