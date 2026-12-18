using System.Collections.ObjectModel;
using Bastion.Core.Enums;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;
using Bastion.Presentation.Constants;
using Bastion.Presentation.Enums;
using Bastion.Presentation.Interfaces;
using Bastion.Presentation.Messages;
using Bastion.Presentation.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;

namespace Bastion.Presentation.ViewModels;

/// <summary>
/// The Clean page.
///
/// Flow: Scan runs in the background with progress and can be cancelled; the results show
/// what is safe to clean and what needs review. "Clean now" asks for confirmation, then
/// plans again and applies that plan in one step. Review items are only ever listed, with
/// a button to open their folder. The finished screen shows freed space and every skipped
/// item, and tells the rest of the app a clean finished.
/// </summary>
public sealed partial class CleanViewModel : ObservableObject
{
    #region Constants
    private const double FullProgress = 100;
    #endregion

    #region Fields
    private readonly ICleaningEngine engine;
    private readonly ICleanJournal journal;
    private readonly IDialogService dialogs;
    private readonly IMessenger messenger;
    private readonly DisplayFormatter formatter;
    private readonly CleanResultsBuilder builder;
    private CleanScanResult? scan;
    private long foundSafeSize;
    private long foundReviewSize;
    #endregion

    #region Bindable Properties
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsReady), nameof(HasStarted), nameof(IsBusy), nameof(IsScanning), nameof(IsResults), nameof(IsFinished))]
    [NotifyCanExecuteChangedFor(nameof(CleanNowCommand))]
    public partial CleanPageState State { get; set; }

    [ObservableProperty]
    public partial string LastScanText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string ErrorText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ProgressTitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ProgressDetail { get; set; } = string.Empty;

    [ObservableProperty]
    public partial double ProgressValue { get; set; }

    [ObservableProperty]
    public partial bool IsProgressIndeterminate { get; set; }

    [ObservableProperty]
    public partial string FoundSoFarText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SafeSummaryText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CleanNowCommand))]
    public partial bool HasSafeItems { get; set; }

    [ObservableProperty]
    public partial bool IsResultSuccess { get; set; }

    [ObservableProperty]
    public partial string ResultTitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ResultSummary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ResultDetail { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasSkippedItems { get; set; }

    /// <summary>
    /// True when the scan found a component store that Windows' cleanup could shrink.
    /// </summary>
    [ObservableProperty]
    public partial bool HasComponentStore { get; set; }

    [ObservableProperty]
    public partial string ComponentStoreSizeText { get; set; } = string.Empty;

    /// <summary>
    /// Whether Clean now also runs the component store's cleanup. Off after every scan.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CleanNowCommand))]
    public partial bool IsComponentStoreSelected { get; set; }
    #endregion

    #region Properties
    public bool IsReady
    {
        get
        {
            return State == CleanPageState.Ready;
        }
    }

    /// <summary>
    /// Every step after the first, which scroll under the page title.
    /// </summary>
    public bool HasStarted
    {
        get
        {
            return State != CleanPageState.Ready;
        }
    }

    /// <summary>
    /// The progress card shows while scanning and while cleaning.
    /// </summary>
    public bool IsBusy
    {
        get
        {
            return State == CleanPageState.Scanning || State == CleanPageState.Cleaning;
        }
    }

    public bool IsScanning
    {
        get
        {
            return State == CleanPageState.Scanning;
        }
    }

    public bool IsResults
    {
        get
        {
            return State == CleanPageState.Results;
        }
    }

    public bool IsFinished
    {
        get
        {
            return State == CleanPageState.Finished;
        }
    }

    public bool HasError
    {
        get
        {
            return ErrorText.Length > 0;
        }
    }

    public ObservableCollection<CategoryGroupViewModel> SafeGroups { get; } = [];

    public ObservableCollection<CategoryGroupViewModel> ReviewGroups { get; } = [];

    public ObservableCollection<FindingRowViewModel> SkippedRows { get; } = [];
    #endregion

    public CleanViewModel(ICleaningEngine engine, ICleanJournal journal, IDialogService dialogs, IShellLauncher shell, ILocalizedStrings strings, IMessenger messenger)
    {
        this.engine = engine;
        this.journal = journal;
        this.dialogs = dialogs;
        this.messenger = messenger;
        formatter = new DisplayFormatter(strings);
        builder = new CleanResultsBuilder(formatter, shell.ShowInFolder);
        RefreshLastScan();
    }

    #region Public Methods
    /// <summary>
    /// Starts a scan when the page is opened with "Scan now", unless one is running or a
    /// clean is in progress.
    /// </summary>
    public void StartScanFromNavigation()
    {
        if (State == CleanPageState.Cleaning || !ScanCommand.CanExecute(null))
            return;

        ScanCommand.Execute(null);
    }
    #endregion

    #region Private Methods
    [RelayCommand(IncludeCancelCommand = true)]
    private async Task ScanAsync(CancellationToken cancellationToken)
    {
        CleanPageState stateIfCancelled = scan != null ? CleanPageState.Results : CleanPageState.Ready;
        ErrorText = string.Empty;
        foundSafeSize = 0;
        foundReviewSize = 0;
        ProgressTitle = formatter.GetString(StringKeys.CleanScanningTitle);
        ProgressDetail = formatter.GetString(StringKeys.CleanScanStarting);
        ProgressValue = 0;
        IsProgressIndeterminate = false;
        UpdateFoundSoFar();
        State = CleanPageState.Scanning;

        try
        {
            CleanScanResult result = await engine.ScanAsync(new Progress<StorageScanProgress>(OnScanProgress), cancellationToken);
            ShowResults(result);
        }
        catch (OperationCanceledException)
        {
            State = stateIfCancelled;
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is InvalidDataException || exception is InvalidOperationException)
        {
            scan = null;
            ErrorText = formatter.Format(StringKeys.CleanScanFailed, exception.Message);
            State = CleanPageState.Ready;
        }

        RefreshLastScan();
    }

    [RelayCommand(CanExecute = nameof(CanCleanNow))]
    private async Task CleanNowAsync()
    {
        if (scan == null)
            return;

        CleanScanResult current = scan;
        bool includeComponentStore = IsComponentStoreSelected && HasComponentStore;
        int count = current.Plan.Items.Count + (includeComponentStore ? 1 : 0);
        string title = formatter.FormatPlural(count, StringKeys.CleanConfirmTitleOne, StringKeys.CleanConfirmTitle, count);
        string message = formatter.Format(StringKeys.CleanConfirmMessage, formatter.FormatTotalSize(current.Plan.TotalSizeOnDisk));

        if (includeComponentStore)
            message = $"{message} {formatter.GetString(StringKeys.CleanConfirmComponentStore)}";

        bool confirmed = await dialogs.ConfirmAsync(title, message, formatter.GetString(StringKeys.CleanConfirmPrimary), formatter.GetString(StringKeys.CleanConfirmCancel));

        if (!confirmed)
            return;

        ProgressTitle = formatter.FormatPlural(count, StringKeys.CleanCleaningTitleOne, StringKeys.CleanCleaningTitle, count);
        ProgressDetail = formatter.GetString(includeComponentStore ? StringKeys.CleanCleaningDetailComponentStore : StringKeys.CleanCleaningDetail);
        IsProgressIndeterminate = true;
        State = CleanPageState.Cleaning;

        try
        {
            CleanRun run = await engine.CleanAsync(current, includeComponentStore, CancellationToken.None);
            ShowFinished(run);
            messenger.Send(new CleanFinishedMessage(run));
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is InvalidDataException || exception is InvalidOperationException)
        {
            ShowStopped(exception.Message);
        }

        scan = null;
        HasSafeItems = false;
        HasComponentStore = false;
        IsComponentStoreSelected = false;
    }

    private bool CanCleanNow()
    {
        return State == CleanPageState.Results && (HasSafeItems || (HasComponentStore && IsComponentStoreSelected));
    }

    private void ShowResults(CleanScanResult result)
    {
        scan = result;
        Replace(SafeGroups, builder.BuildSafeGroups(result.Plan));
        Replace(ReviewGroups, builder.BuildReviewGroups(result));
        HasSafeItems = result.Plan.Items.Count > 0;
        StorageFinding? componentStore = CleanResultsBuilder.FindComponentStore(result.Report);
        IsComponentStoreSelected = false;
        HasComponentStore = componentStore != null;
        ComponentStoreSizeText = componentStore != null ? formatter.FormatTotalSize(componentStore.SizeOnDisk) : string.Empty;
        SafeSummaryText = HasSafeItems ? formatter.FormatPlural(result.Plan.Items.Count, StringKeys.CleanSafeSummaryOne, StringKeys.CleanSafeSummary, result.Plan.Items.Count, formatter.FormatTotalSize(result.Plan.TotalSizeOnDisk)) : formatter.GetString(StringKeys.CleanNothingSafe);
        State = CleanPageState.Results;
    }

    private void ShowFinished(CleanRun run)
    {
        if (run.Outcome != CleanOutcome.Completed)
        {
            ShowStopped(run.Message ?? string.Empty);
            return;
        }

        IsResultSuccess = true;
        ResultTitle = formatter.GetString(StringKeys.CleanFinishedTitle);
        ResultSummary = formatter.FormatPlural(run.Deleted.Count, StringKeys.CleanFinishedSummaryOne, StringKeys.CleanFinishedSummary, formatter.FormatTotalSize(run.BytesFreed), run.Deleted.Count);
        ResultDetail = run.Skipped.Count > 0 ? formatter.FormatPlural(run.Skipped.Count, StringKeys.CleanFinishedSkippedOne, StringKeys.CleanFinishedSkipped, run.Skipped.Count) : formatter.GetString(StringKeys.CleanFinishedNoneSkipped);
        Replace(SkippedRows, builder.BuildSkippedRows(run));
        HasSkippedItems = SkippedRows.Count > 0;
        State = CleanPageState.Finished;
    }

    private void ShowStopped(string reason)
    {
        IsResultSuccess = false;
        ResultTitle = formatter.GetString(StringKeys.CleanStoppedTitle);
        ResultSummary = reason;
        ResultDetail = formatter.GetString(StringKeys.CleanStoppedDetail);
        SkippedRows.Clear();
        HasSkippedItems = false;
        State = CleanPageState.Finished;
    }

    private void RefreshLastScan()
    {
        CleanRun? latest = journal.ReadAll().Where(run => run.Mode == CleanMode.Plan).MaxBy(run => run.StartedAt);
        LastScanText = latest != null ? formatter.Format(StringKeys.CleanLastScan, formatter.FormatLongDate(latest.StartedAt)) : formatter.GetString(StringKeys.CleanNotScanned);
    }

    private void UpdateFoundSoFar()
    {
        FoundSoFarText = formatter.Format(StringKeys.CleanFoundSoFar, formatter.FormatTotalSize(foundSafeSize), formatter.FormatTotalSize(foundReviewSize));
    }
    #endregion

    #region Event Handlers
    private void OnScanProgress(StorageScanProgress progress)
    {
        // Reports are posted, so one can arrive after the scan has ended.
        if (State != CleanPageState.Scanning)
            return;

        foundSafeSize += progress.SafeSizeOnDisk;
        foundReviewSize += progress.ReviewSizeOnDisk;
        UpdateFoundSoFar();
        ProgressValue = progress.TotalCount == 0 ? FullProgress : FullProgress * progress.CompletedCount / progress.TotalCount;

        if (progress.CompletedCount >= progress.TotalCount)
        {
            ProgressDetail = formatter.GetString(StringKeys.CleanScanPlanning);
            IsProgressIndeterminate = true;
        }
        else
        {
            ProgressDetail = formatter.Format(StringKeys.CleanScanChecking, builder.GetCategoryName(progress.Category), progress.CompletedCount, progress.TotalCount);
        }
    }
    #endregion

    #region Static Methods
    private static void Replace<T>(ObservableCollection<T> collection, IEnumerable<T> items)
    {
        collection.Clear();

        foreach (T item in items)
            collection.Add(item);
    }
    #endregion
}
