namespace Bastion.Core.Enums;

public enum UnlockActionResult
{
    Done,

    /// <summary>
    /// The app was asked to close and is still running, for example waiting for the user to
    /// save.
    /// </summary>
    StillRunning,

    Refused,

    Failed
}
