using Bastion.App.Views;
using Bastion.Presentation.Interfaces;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Bastion.App.Services;

/// <summary>
/// Shows ContentDialogs over the shell window, in the window's current theme.
/// </summary>
public sealed class DialogService : IDialogService
{
    #region Constants
    private const string AccentButtonStyleKey = "AccentButtonStyle";
    #endregion

    #region Fields
    private readonly ShellWindow window;
    #endregion

    public DialogService(ShellWindow window)
    {
        this.window = window;
    }

    #region Public Methods
    /// <summary>
    /// The confirm button is styled as the accent button, as designed, but is not the
    /// default button, so Enter never confirms by itself.
    /// </summary>
    public async Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText)
    {
        FrameworkElement root = (FrameworkElement)window.Content;
        ContentDialog dialog = new ContentDialog
        {
            XamlRoot = root.XamlRoot,
            RequestedTheme = root.ActualTheme,
            Title = title,
            Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
            PrimaryButtonText = confirmText,
            PrimaryButtonStyle = (Style)Application.Current.Resources[AccentButtonStyleKey],
            CloseButtonText = cancelText,
            DefaultButton = ContentDialogButton.None
        };

        ContentDialogResult result = await dialog.ShowAsync();
        return result == ContentDialogResult.Primary;
    }
    #endregion
}
