using Bastion.Presentation.Interfaces;

namespace Bastion.Tests.Doubles;

/// <summary>
/// Returns the folders queued by the test, one per pick; null stands for a closed picker.
/// </summary>
public sealed class ScriptedFolderPicker : IFolderPicker
{
    #region Properties
    public Queue<string?> Folders { get; } = [];
    #endregion

    #region Public Methods
    public Task<string?> PickFolderAsync()
    {
        return Task.FromResult(Folders.Count > 0 ? Folders.Dequeue() : null);
    }
    #endregion
}
