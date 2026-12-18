using Bastion.Core.Enums;

namespace Bastion.Core.Models;

/// <summary>
/// The app's saved choices. Exclusions are kept on their own, shared with the agent.
/// </summary>
public sealed record AppSettings
{
    #region Properties
    /// <summary>
    /// Folders searched for bin and obj folders; empty means the default locations.
    /// </summary>
    public IReadOnlyList<string> BuildFolders { get; init; } = [];

    public AppTheme Theme { get; init; } = AppTheme.System;

    public bool ScanAtSignIn { get; init; }

    public bool ScanWeekly { get; init; }

    /// <summary>
    /// After an automatic scan, clean the safe items with the same plan and apply path as
    /// Clean now. Off by default.
    /// </summary>
    public bool CleanSafeItemsAutomatically { get; init; }
    #endregion
}
