namespace Bastion.Core.Enums;

public enum ElevatedRunResult
{
    Succeeded,

    /// <summary>
    /// The user declined the administrator prompt.
    /// </summary>
    Declined,

    Failed
}
