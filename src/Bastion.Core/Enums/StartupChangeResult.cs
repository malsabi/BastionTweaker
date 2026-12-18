namespace Bastion.Core.Enums;

public enum StartupChangeResult
{
    Changed,

    /// <summary>
    /// The entry was already in the state asked for.
    /// </summary>
    Unchanged,

    /// <summary>
    /// The change needed administrator rights and the user declined the prompt.
    /// </summary>
    Declined,

    Failed
}
