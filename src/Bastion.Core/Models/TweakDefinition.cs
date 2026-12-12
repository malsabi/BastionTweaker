using Bastion.Core.Enums;

namespace Bastion.Core.Models;

/// <summary>
/// Describes one tweak as data: what it is called, what it does and how careful
/// the user should be with it. The steps that apply and revert the tweak are added
/// to this model when the first tweak is implemented.
/// </summary>
public sealed class TweakDefinition
{
    #region Properties
    /// <summary>
    /// Stable identifier in dotted lowercase form, such as "gaming.game-mode".
    /// It never changes once published, because saved state refers to it.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// Short English name shown in lists.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// One or two English sentences that explain the effect of the tweak.
    /// </summary>
    public required string Description { get; init; }

    /// <summary>
    /// Category identifier used to group tweaks, such as "gaming" or "privacy".
    /// </summary>
    public required string Category { get; init; }

    /// <summary>
    /// How much the tweak can disturb the system.
    /// </summary>
    public TweakRisk Risk { get; init; }

    /// <summary>
    /// True when applying or reverting the tweak needs administrator rights,
    /// which means the work is handed to the agent.
    /// </summary>
    public bool RequiresElevation { get; init; }

    /// <summary>
    /// True when the change takes effect only after a restart.
    /// </summary>
    public bool RequiresRestart { get; init; }
    #endregion
}
