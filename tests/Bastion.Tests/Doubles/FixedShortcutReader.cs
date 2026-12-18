using Bastion.Core.Interfaces;

namespace Bastion.Tests.Doubles;

/// <summary>
/// Resolves the shortcuts a test lists by file name.
/// </summary>
public sealed class FixedShortcutReader : IShortcutReader
{
    #region Properties
    public Dictionary<string, string> Targets { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    #endregion

    #region Public Methods
    public string? GetTarget(string shortcutPath)
    {
        return Targets.GetValueOrDefault(Path.GetFileName(shortcutPath));
    }
    #endregion
}
