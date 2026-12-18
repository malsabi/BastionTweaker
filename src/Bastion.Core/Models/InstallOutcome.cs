using Bastion.Core.Enums;

namespace Bastion.Core.Models;

/// <summary>
/// The result of installing, with the reason or the file that did not match.
/// </summary>
public sealed record InstallOutcome(InstallResult Result, string? Detail);
