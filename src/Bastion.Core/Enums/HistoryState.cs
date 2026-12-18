namespace Bastion.Core.Enums;

/// <summary>
/// Whether a change in History can be undone: cleans and uninstalls never can; a change
/// already undone, or changed again since, is not offered.
/// </summary>
public enum HistoryState
{
    CanUndo,
    CantBeUndone,
    Undone,
    ChangedLater
}
