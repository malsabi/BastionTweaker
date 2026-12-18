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
    #endregion
}
