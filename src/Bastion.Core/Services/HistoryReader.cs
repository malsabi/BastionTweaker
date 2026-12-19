using Bastion.Core.Enums;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;

namespace Bastion.Core.Services;

/// <summary>
/// Merges the clean, startup, service, app, tweak and Unlock journals into one list,
/// newest first.
///
/// Only cleans that deleted something are changes; planned and refused runs are left
/// out. An undo is not listed on its own: the change it reverts shows as Undone. A
/// startup or service change can be undone while nothing has changed the same thing
/// since; a service's start type and its running state count as separate things. A tweak
/// change can be undone while it is the latest change to that tweak; Unlock actions,
/// deletions above all, can't be undone.
/// </summary>
public sealed class HistoryReader
{
    #region Fields
    private readonly ICleanJournal cleanJournal;
    private readonly IStartupJournal startupJournal;
    private readonly IServiceJournal serviceJournal;
    private readonly IAppJournal appJournal;
    private readonly ITweakJournal tweakJournal;
    private readonly IUnlockJournal unlockJournal;
    #endregion

    public HistoryReader(ICleanJournal cleanJournal, IStartupJournal startupJournal, IServiceJournal serviceJournal, IAppJournal appJournal, ITweakJournal tweakJournal, IUnlockJournal unlockJournal)
    {
        this.cleanJournal = cleanJournal;
        this.startupJournal = startupJournal;
        this.serviceJournal = serviceJournal;
        this.appJournal = appJournal;
        this.tweakJournal = tweakJournal;
        this.unlockJournal = unlockJournal;
    }

    #region Public Methods
    public IReadOnlyList<HistoryEntry> ReadAll()
    {
        List<HistoryEntry> entries = [];
        entries.AddRange(ReadCleans());
        entries.AddRange(ReadStartup());
        entries.AddRange(ReadServices());
        entries.AddRange(ReadApps());
        entries.AddRange(ReadTweaks());
        entries.AddRange(ReadUnlock());
        return entries.OrderByDescending(entry => entry.At).ToList();
    }
    #endregion

    #region Private Methods
    private IEnumerable<HistoryEntry> ReadCleans()
    {
        return cleanJournal.ReadAll()
            .Where(run => run.Mode == CleanMode.Apply && run.Outcome == CleanOutcome.Completed && (run.BytesFreed > 0 || run.Deleted.Count > 0))
            .Select(run => new HistoryEntry { Id = run.Id, Category = HistoryCategory.Clean, At = run.FinishedAt, State = HistoryState.CantBeUndone, Clean = CleanRunSummary.From(run) });
    }

    private IEnumerable<HistoryEntry> ReadStartup()
    {
        IReadOnlyList<StartupChange> changes = startupJournal.ReadAll();
        HashSet<string> reverted = changes.Where(change => change.RevertsChangeId != null).Select(change => change.RevertsChangeId!).ToHashSet(StringComparer.Ordinal);
        Dictionary<string, string> latest = changes
            .GroupBy(change => change.EntryId, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.MaxBy(change => change.ChangedAt)!.Id, StringComparer.Ordinal);

        foreach (StartupChange change in changes.Where(change => change.RevertsChangeId == null))
        {
            HistoryState state = StateOf(change.Id, reverted, string.Equals(latest[change.EntryId], change.Id, StringComparison.Ordinal));
            yield return new HistoryEntry { Id = change.Id, Category = HistoryCategory.Startup, At = change.ChangedAt, State = state, Startup = change };
        }
    }

    private IEnumerable<HistoryEntry> ReadServices()
    {
        IReadOnlyList<ServiceChange> changes = serviceJournal.ReadAll();
        HashSet<string> reverted = changes.Where(change => change.RevertsChangeId != null).Select(change => change.RevertsChangeId!).ToHashSet(StringComparer.Ordinal);
        Dictionary<(string, bool), string> latest = changes
            .GroupBy(change => (change.ServiceName.ToUpperInvariant(), change.Kind == ServiceChangeKind.StartType))
            .ToDictionary(group => group.Key, group => group.MaxBy(change => change.ChangedAt)!.Id);

        foreach (ServiceChange change in changes.Where(change => change.RevertsChangeId == null))
        {
            string latestId = latest[(change.ServiceName.ToUpperInvariant(), change.Kind == ServiceChangeKind.StartType)];
            HistoryState state = StateOf(change.Id, reverted, string.Equals(latestId, change.Id, StringComparison.Ordinal));
            yield return new HistoryEntry { Id = change.Id, Category = HistoryCategory.Service, At = change.ChangedAt, State = state, Service = change };
        }
    }

    private IEnumerable<HistoryEntry> ReadApps()
    {
        return appJournal.ReadAll()
            .Select(change => new HistoryEntry { Id = change.Id, Category = HistoryCategory.App, At = change.RemovedAt, State = HistoryState.CantBeUndone, App = change });
    }

    private IEnumerable<HistoryEntry> ReadTweaks()
    {
        IReadOnlyList<TweakChange> changes = tweakJournal.ReadAll();
        HashSet<string> reverted = changes.Where(change => change.RevertsChangeId != null).Select(change => change.RevertsChangeId!).ToHashSet(StringComparer.Ordinal);
        Dictionary<string, string> latest = changes
            .GroupBy(change => change.TweakId, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.MaxBy(change => change.ChangedAt)!.Id, StringComparer.Ordinal);

        foreach (TweakChange change in changes.Where(change => change.RevertsChangeId == null))
        {
            HistoryState state = StateOf(change.Id, reverted, string.Equals(latest[change.TweakId], change.Id, StringComparison.Ordinal));
            yield return new HistoryEntry { Id = change.Id, Category = HistoryCategory.Tweak, At = change.ChangedAt, State = state, Tweak = change };
        }
    }

    private IEnumerable<HistoryEntry> ReadUnlock()
    {
        return unlockJournal.ReadAll()
            .Select(change => new HistoryEntry { Id = change.Id, Category = HistoryCategory.Unlock, At = change.ChangedAt, State = change.Kind == UnlockChangeKind.MovedToRecycleBin ? HistoryState.InRecycleBin : HistoryState.CantBeUndone, Unlock = change });
    }
    #endregion

    #region Static Methods
    private static HistoryState StateOf(string id, HashSet<string> reverted, bool isLatest)
    {
        if (reverted.Contains(id))
            return HistoryState.Undone;

        return isLatest ? HistoryState.CanUndo : HistoryState.ChangedLater;
    }
    #endregion
}
