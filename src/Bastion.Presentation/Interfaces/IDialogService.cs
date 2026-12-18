namespace Bastion.Presentation.Interfaces;

/// <summary>
/// Shows dialogs over the app window.
/// </summary>
public interface IDialogService
{
    /// <summary>
    /// Asks the user to confirm. Returns true only when the confirm button is pressed.
    /// </summary>
    public Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText);
}
