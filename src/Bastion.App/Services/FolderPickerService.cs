using Bastion.App.Views;
using Bastion.Presentation.Interfaces;
using Microsoft.Windows.Storage.Pickers;

namespace Bastion.App.Services;

/// <summary>
/// The Windows folder and file pickers, owned by the shell window. This is the Windows App SDK
/// picker, which works when Bastion runs as administrator; the older WinRT picker does not.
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

    public async Task<string?> PickFileAsync()
    {
        FileOpenPicker picker = new FileOpenPicker(shellWindow.AppWindow.Id);
        picker.FileTypeFilter.Add("*");
        PickFileResult? result = await picker.PickSingleFileAsync();

        if (result == null || string.IsNullOrEmpty(result.Path))
            return null;

        return result.Path;
    }
    #endregion
}
