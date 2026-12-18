using Bastion.Presentation.Interfaces;

namespace Bastion.Tests.Doubles;

/// <summary>
/// Answers confirmations as a test says and records what was asked.
/// </summary>
public sealed class ScriptedDialogService : IDialogService
{
    #region Properties
    public bool Answer { get; set; }

    public List<(string Title, string Message, string ConfirmText, string CancelText)> Asked { get; } = [];

    /// <summary>
    /// The titles of the confirmations whose default button was Cancel.
    /// </summary>
    public List<string> AskedAgainstAdvice { get; } = [];
    #endregion

    #region Public Methods
    public Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText)
    {
        Asked.Add((title, message, confirmText, cancelText));
        return Task.FromResult(Answer);
    }

    public Task<bool> ConfirmAgainstAdviceAsync(string title, string message, string confirmText, string cancelText)
    {
        AskedAgainstAdvice.Add(title);
        return ConfirmAsync(title, message, confirmText, cancelText);
    }
    #endregion
}
