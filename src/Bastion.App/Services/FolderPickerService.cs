using Bastion.App.Views;
using Bastion.Presentation.Interfaces;
using Microsoft.Windows.Storage.Pickers;

namespace Bastion.App.Services;

/// <summary>
/// The Windows folder picker, owned by the shell window.
/// </summary>
public sealed class FolderPickerService : IFolderPicker
{
    #region Fields
    private readonly ShellWindow shellWindow;
    #endregion

    public FolderPickerService(ShellWindow shellWindow)
    {
        this.shellWindow = shellWindow;
    }

    #region Public Methods
    public async Task<string?> PickFolderAsync()
    {
        FolderPicker picker = new FolderPicker(shellWindow.AppWindow.Id);
        PickFolderResult? result = await picker.PickSingleFolderAsync();

        if (result == null || string.IsNullOrEmpty(result.Path))
            return null;

        return result.Path;
    }
    #endregion
}
