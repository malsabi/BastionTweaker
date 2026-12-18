namespace Bastion.Core.Enums;

/// <summary>
/// What a clean plan item is, which decides the rules applied when it is deleted.
/// </summary>
public enum CleanItemKind
{
    /// <summary>
    /// A bin or obj folder. It is deleted only while a project file still sits beside it.
    /// </summary>
    BuildOutputFolder,

    /// <summary>
    /// An entry directly inside the NuGet HTTP cache.
    /// </summary>
    CacheEntry,

    /// <summary>
    /// An entry directly inside a temporary folder: the current user's, Windows\Temp or
    /// another account's. Anything in it written or created in the last 24 hours is left
    /// alone.
    /// </summary>
    TemporaryEntry,

    /// <summary>
    /// Windows' own standard component cleanup of the component store, run by DISM. It is
    /// never the reset-base cleanup, takes several minutes, cannot be stopped once started
    /// and always runs after every other item.
    /// </summary>
    ComponentStoreCleanup
}
