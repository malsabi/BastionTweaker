using Bastion.Presentation.Interfaces;

namespace Bastion.Tests.Doubles;

/// <summary>
/// Records the paths that would be shown in File Explorer.
/// </summary>
public sealed class RecordingShellLauncher : IShellLauncher
{
    #region Properties
    public List<string> Shown { get; } = [];
    #endregion

    #region Public Methods
    public void ShowInFolder(string path)
    {
        Shown.Add(path);
    }
    #endregion
}
