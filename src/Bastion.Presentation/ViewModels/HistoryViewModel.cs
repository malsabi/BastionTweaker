using System.Collections.ObjectModel;
using System.Globalization;
using Bastion.Core.Enums;
using Bastion.Core.Models;
using Bastion.Core.Services;
using Bastion.Presentation.Constants;
using Bastion.Presentation.Interfaces;
using Bastion.Presentation.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Bastion.Presentation.ViewModels;

/// <summary>
/// History: every clean, startup change, service change and uninstall, newest first,
/// split into Today and Earlier. Startup and service changes can be undone; cleans and
/// uninstalls can't. An undo goes through the same manager as the change, so it is
/// journaled too and the change then shows as Undone.
/// </summary>
public sealed partial class HistoryViewModel : ObservableObject
{
    #region Constants
    private const string CleanGlyph = "\uEA99";
    private const string StartupGlyph = "\uE945";
    private const string ServiceGlyph = "\uE9F5";
    private const string AppGlyph = "\uE71D";
    #endregion

    #region Static Fields
    private static readonly Dictionary<StartupLocation, string> sourceKeys = new Dictionary<StartupLocation, string>
    {
        [StartupLocation.RegistryCurrentUser] = StringKeys.StartupSourceRegistryCurrentUser,
        [StartupLocation.RegistryAllUsers] = StringKeys.StartupSourceRegistryAllUsers,
        [StartupLocation.RegistryAllUsers32] = StringKeys.StartupSourceRegistryAllUsers32,
        [StartupLocation.StartupFolderCurrentUser] = StringKeys.StartupSourceFolderCurrentUser,
        [StartupLocation.StartupFolderAllUsers] = StringKeys.StartupSourceFolderAllUsers,
        [StartupLocation.ScheduledTask] = StringKeys.StartupSourceScheduledTask,
        [StartupLocation.BackgroundTask] = StringKeys.StartupSourceBackgroundTask
    };

    private static readonly Dictionary<ServiceStartType, string> startTypeKeys = new Dictionary<ServiceStartType, string>
    {
        [ServiceStartType.Automatic] = StringKeys.ServicesStartTypeAutomatic,
        [ServiceStartType.Manual] = StringKeys.ServicesStartTypeManual,
        [ServiceStartType.Disabled] = StringKeys.ServicesStartTypeOff
    };
    #endregion

    #region Fields
    private readonly HistoryReader reader;
    private readonly StartupManager startup;
    private readonly ServiceManager services;
    private readonly TimeProvider timeProvider;
    private readonly DisplayFormatter formatter;
    private readonly List<HistoryRowViewModel> allRows = [];
    #endregion

    #region Bindable Properties
    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string CountText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    public partial bool HasToday { get; set; }

    [ObservableProperty]
    public partial bool HasEarlier { get; set; }

    [ObservableProperty]
    public partial bool IsEmpty { get; set; }

    [ObservableProperty]
    public partial string EmptyText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string MessageTitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string MessageText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsMessageOpen { get; set; }
    #endregion

    #region Properties
    public ObservableCollection<HistoryRowViewModel> Today { get; } = [];

    public ObservableCollection<HistoryRowViewModel> Earlier { get; } = [];
    #endregion

    public HistoryViewModel(HistoryReader reader, StartupManager startup, ServiceManager services, ILocalizedStrings strings, TimeProvider timeProvider)
    {
        this.reader = reader;
        this.startup = startup;
        this.services = services;
        this.timeProvider = timeProvider;
        formatter = new DisplayFormatter(strings);
    }

    #region Public Methods
    /// <summary>
    /// Reads every journal again, off the UI thread.
    /// </summary>
    public async Task LoadAsync()
    {
        IsLoading = true;
        IReadOnlyList<HistoryEntry> entries = await Task.Run(reader.ReadAll);
        allRows.Clear();

        foreach (HistoryEntry entry in entries)
            allRows.Add(CreateRow(entry));

        CountText = formatter.Format(StringKeys.HistoryCount, formatter.FormatCount(allRows.Count, StringKeys.HistoryChangeCountOne, StringKeys.HistoryChangeCountOther));
        ApplyFilter();
        IsLoading = false;
    }
    #endregion

    #region Private Methods
    private HistoryRowViewModel CreateRow(HistoryEntry entry)
    {
        (string glyph, string title, string detail) = entry.Category switch
        {
            HistoryCategory.Clean => (CleanGlyph, formatter.Format(StringKeys.HistoryCleaned, formatter.FormatCompactSize(entry.Clean!.BytesFreed)), CleanDetail(entry.Clean)),
            HistoryCategory.Startup => (StartupGlyph, StartupTitle(entry.Startup!), formatter.Format(StringKeys.HistoryStartupDetail, formatter.GetString(sourceKeys[entry.Startup!.Location]))),
            HistoryCategory.Service => (ServiceGlyph, ServiceTitle(entry.Service!), ServiceDetail(entry.Service!)),
            _ => (AppGlyph, formatter.Format(StringKeys.HistoryAppUninstalled, entry.App!.Name), formatter.GetString(entry.App.Kind == AppKind.Store ? StringKeys.HistoryAppStoreDetail : StringKeys.HistoryAppDesktopDetail))
        };
        string state = entry.State switch
        {
            HistoryState.Undone => formatter.GetString(StringKeys.HistoryUndone),
            HistoryState.ChangedLater => formatter.GetString(StringKeys.HistoryChangedLater),
            HistoryState.CantBeUndone => formatter.GetString(StringKeys.HistoryCantBeUndone),
            _ => string.Empty
        };
        return new HistoryRowViewModel(entry, glyph, title, detail, TimeOf(entry.At), entry.State == HistoryState.CanUndo, state, UndoAsync);
    }

    private string CleanDetail(CleanRunSummary clean)
    {
        if (clean.DeletedFileCount == 1)
            return formatter.GetString(StringKeys.HistoryCleanFilesOne);

        return formatter.Format(StringKeys.HistoryCleanFilesOther, clean.DeletedFileCount.ToString("N0", CultureInfo.CurrentCulture));
    }

    private string StartupTitle(StartupChange change)
    {
        if (change.Location == StartupLocation.BackgroundTask)
            return formatter.Format(change.IsEnabled ? StringKeys.HistoryTaskOn : StringKeys.HistoryTaskOff, change.EntryName);

        return formatter.Format(change.IsEnabled ? StringKeys.HistoryStartupOn : StringKeys.HistoryStartupOff, change.EntryName);
    }

    private string ServiceTitle(ServiceChange change)
    {
        return change.Kind switch
        {
            ServiceChangeKind.StartType => formatter.Format(StringKeys.HistoryServiceStartType, change.DisplayName, formatter.GetString(startTypeKeys[change.StartType])),
            ServiceChangeKind.Start => formatter.Format(StringKeys.HistoryServiceStarted, change.DisplayName),
            _ => formatter.Format(StringKeys.HistoryServiceStopped, change.DisplayName)
        };
    }

    private string ServiceDetail(ServiceChange change)
    {
        if (change.Kind == ServiceChangeKind.StartType)
            return formatter.Format(StringKeys.HistoryServiceWas, formatter.GetString(startTypeKeys[change.WasStartType]));

        return formatter.GetString(StringKeys.HistoryServiceStartTypeUnchanged);
    }

    private string TimeOf(DateTimeOffset at)
    {
        DateTimeOffset local = at.ToLocalTime();
        bool isToday = local.Date == timeProvider.GetLocalNow().Date;
        return local.ToString(formatter.GetString(isToday ? StringKeys.HistoryTimeToday : StringKeys.HistoryTimeEarlier), CultureInfo.CurrentCulture);
    }

    private async Task UndoAsync(HistoryRowViewModel row)
    {
        row.IsBusy = true;
        CloseMessage();
        string? failure = row.Entry.Category == HistoryCategory.Startup ? await UndoStartupAsync(row.Entry.Id) : await UndoServiceAsync(row.Entry.Id);
        row.IsBusy = false;

        if (failure != null)
        {
            ShowMessage(formatter.Format(StringKeys.HistoryUndoFailedTitle, row.Title), failure);
            return;
        }

        await LoadAsync();
    }

    private async Task<string?> UndoStartupAsync(string changeId)
    {
        StartupChangeResult result = await startup.UndoAsync(changeId, CancellationToken.None);
        return result switch
        {
            StartupChangeResult.Changed => null,
            StartupChangeResult.Declined => formatter.GetString(StringKeys.HistoryUndoDeclined),
            StartupChangeResult.NeedsAdministrator => formatter.GetString(StringKeys.HistoryUndoNeedsAdministrator),
            StartupChangeResult.Unchanged => formatter.GetString(StringKeys.HistoryUndoAlreadyThatWay),
            _ => formatter.GetString(StringKeys.HistoryUndoFailed)
        };
    }

    private async Task<string?> UndoServiceAsync(string changeId)
    {
        ServiceChangeOutcome outcome = await services.UndoAsync(changeId, CancellationToken.None);
        return outcome.Result switch
        {
            ServiceChangeResult.Changed => null,
            ServiceChangeResult.Unchanged => formatter.GetString(StringKeys.HistoryUndoAlreadyThatWay),
            ServiceChangeResult.NotFound => formatter.GetString(StringKeys.HistoryUndoNotFound),
            ServiceChangeResult.NeededByRunningService => formatter.Format(StringKeys.HistoryUndoNeededBy, outcome.Detail ?? string.Empty),
            ServiceChangeResult.TurnedOff => formatter.GetString(StringKeys.HistoryUndoTurnedOff),
            _ => string.IsNullOrWhiteSpace(outcome.Detail) ? formatter.GetString(StringKeys.HistoryUndoFailed) : outcome.Detail
        };
    }

    [RelayCommand]
    private void CloseMessage()
    {
        IsMessageOpen = false;
        MessageTitle = string.Empty;
        MessageText = string.Empty;
    }

    private void ShowMessage(string title, string message)
    {
        MessageTitle = title;
        MessageText = message;
        IsMessageOpen = true;
    }

    private void ApplyFilter()
    {
        string search = SearchText.Trim();
        DateTime today = timeProvider.GetLocalNow().Date;
        Today.Clear();
        Earlier.Clear();

        foreach (HistoryRowViewModel row in allRows.Where(row => Matches(row, search)))
        {
            if (row.Entry.At.ToLocalTime().Date == today)
                Today.Add(row);
            else
                Earlier.Add(row);
        }

        HasToday = Today.Count > 0;
        HasEarlier = Earlier.Count > 0;
        IsEmpty = !HasToday && !HasEarlier;
        EmptyText = formatter.GetString(allRows.Count == 0 ? StringKeys.HistoryEmpty : StringKeys.HistoryNoMatches);
    }
    #endregion

    #region Partial Methods
    partial void OnSearchTextChanged(string value)
    {
        ApplyFilter();
    }
    #endregion

    #region Static Methods
    private static bool Matches(HistoryRowViewModel row, string search)
    {
        if (search.Length == 0)
            return true;

        return row.Title.Contains(search, StringComparison.CurrentCultureIgnoreCase)
            || row.DetailText.Contains(search, StringComparison.CurrentCultureIgnoreCase);
    }
    #endregion
}
