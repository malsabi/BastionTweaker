namespace Bastion.Core.Enums;

/// <summary>
/// How installing Bastion Tweaker went.
/// </summary>
public enum InstallResult
{
    Installed,

    /// <summary>
    /// Installing was not started, for the reason given.
    /// </summary>
    Refused,

    /// <summary>
    /// A copied file did not match the build's file list; the installed folder was removed.
    /// </summary>
    Mismatch,

    Failed
}
