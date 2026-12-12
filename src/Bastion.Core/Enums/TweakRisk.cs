namespace Bastion.Core.Enums;

/// <summary>
/// How much a tweak can disturb the system if it behaves unexpectedly.
/// The app uses this to decide how loudly to warn before applying a tweak.
/// </summary>
public enum TweakRisk
{
    /// <summary>
    /// Cosmetic or easily noticed and undone, such as a visual setting.
    /// </summary>
    Low,

    /// <summary>
    /// Changes behaviour that other software may rely on, such as a service start type.
    /// </summary>
    Medium,

    /// <summary>
    /// Touches security or stability features, such as virtualization-based security.
    /// </summary>
    High
}
