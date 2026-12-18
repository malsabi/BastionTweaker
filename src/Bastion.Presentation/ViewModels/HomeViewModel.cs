using System.Collections.ObjectModel;
using System.Globalization;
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
/// The Home page: a card per fixed drive, the number of running processes, the last
/// clean, and "Scan now". While the page is open, drives and processes refresh every few
/// seconds; everything refreshes as soon as a clean finishes.
/// </summary>
public sealed partial class HomeViewModel : ObservableObject
{
    #region Constants
    private const string ProcessesGlyph = "\uE9F5";
    private const string LastCleanGlyph = "\uE81C";
    #endregion

    #region Fields
    private readonly IDriveSummaryProvider driveProvider;
    private readonly IProcessCounter processCounter;
    private readonly ICleanJournal journal;
    private readonly INavigationService navigation;
    private readonly DisplayFormatter formatter;
    #endregion

    #region Properties
    public ObservableCollection<DriveCardViewModel> Drives { get; } = [];

    public StatCardViewModel Processes { get; }

    public StatCardViewModel LastClean { get; }
    #endregion

    public HomeViewModel(IDriveSummaryProvider driveProvider, IProcessCounter processCounter, ICleanJournal journal, INavigationService navigation, ILocalizedStrings strings, IMessenger messenger)
    {
        this.driveProvider = driveProvider;
        this.processCounter = processCounter;
        this.journal = journal;
        this.navigation = navigation;
        formatter = new DisplayFormatter(strings);
        Processes = new StatCardViewModel { Glyph = ProcessesGlyph, Label = strings.GetString(StringKeys.HomeProcessesLabel) };
        LastClean = new StatCardViewModel { Glyph = LastCleanGlyph, Label = strings.GetString(StringKeys.HomeLastCleanLabel) };
        messenger.Register<HomeViewModel, CleanFinishedMessage>(this, static (recipient, message) => recipient.Refresh());
    }

    #region Public Methods
    /// <summary>
    /// Reads drives, processes and the last clean again.
    /// </summary>
    public void Refresh()
    {
        RefreshDrives();
        RefreshProcesses();
        RefreshLastClean();
    }

    /// <summary>
    /// Reads drives and processes again; the page calls this every few seconds while open.
    /// </summary>
    public void RefreshLiveData()
    {
        RefreshDrives();
        RefreshProcesses();
    }
    #endregion

    #region Private Methods
    [RelayCommand]
    private void ScanNow()
    {
        navigation.NavigateTo(AppPage.Clean, NavigationParameters.StartScan);
    }

    private void RefreshDrives()
    {
        IReadOnlyList<DriveSummary> drives = driveProvider.GetDrives();
        bool sameDrives = drives.Count == Drives.Count && drives.Select(drive => drive.RootPath).SequenceEqual(Drives.Select(card => card.RootPath), StringComparer.OrdinalIgnoreCase);

        if (!sameDrives)
        {
            Drives.Clear();

            foreach (DriveSummary drive in drives)
            {
                Drives.Add(new DriveCardViewModel { RootPath = drive.RootPath });
            }
        }

        for (int index = 0; index < drives.Count; index++)
        {
            Update(Drives[index], drives[index]);
        }
    }

    private void Update(DriveCardViewModel card, DriveSummary drive)
    {
        string label = string.IsNullOrWhiteSpace(drive.Label) ? formatter.GetString(StringKeys.HomeDriveLocalDisk) : drive.Label;
        long used = Math.Max(0, drive.TotalSize - drive.FreeSpace);
        double usedPercent = drive.TotalSize > 0 ? used * 100d / drive.TotalSize : 0d;

        card.Name = formatter.Format(StringKeys.HomeDriveName, label, drive.RootPath.TrimEnd('\\'));
        card.TotalText = formatter.Format(StringKeys.HomeDriveTotal, formatter.FormatWholeSize(drive.TotalSize));
        card.FreeText = formatter.Format(StringKeys.HomeDriveFree, formatter.FormatWholeSize(drive.FreeSpace));
        card.UsedText = formatter.Format(StringKeys.HomeDriveUsed, Math.Round(usedPercent));
        card.UsedPercent = usedPercent;
    }

    private void RefreshProcesses()
    {
        Processes.Value = processCounter.CountProcesses().ToString(CultureInfo.CurrentCulture);
        Processes.Detail = formatter.GetString(StringKeys.HomeProcessesDetail);
    }

    private void RefreshLastClean()
    {
        IReadOnlyList<CleanRun> runs = journal.ReadAll();
        CleanRun? lastClean = runs.FirstOrDefault(run => run.Mode == CleanMode.Apply && run.Outcome == CleanOutcome.Completed);
        CleanRun? lastScan = runs.FirstOrDefault(run => run.Mode == CleanMode.Plan && run.Plan != null);

        if (lastClean != null)
        {
            int cleanedItems = lastClean.Deleted.Count(deletion => deletion.Removed);
            LastClean.Value = formatter.Format(StringKeys.HomeLastCleanFreed, formatter.FormatTotalSize(lastClean.BytesFreed));
            LastClean.Detail = formatter.FormatPlural(cleanedItems, StringKeys.HomeLastCleanOnOne, StringKeys.HomeLastCleanOn, formatter.FormatLongDate(lastClean.StartedAt), cleanedItems);
            return;
        }

        LastClean.Value = formatter.GetString(StringKeys.HomeNotCleaned);

        if (lastScan?.Plan != null)
            LastClean.Detail = formatter.Format(StringKeys.HomeLastScanFound, formatter.FormatShortDate(lastScan.StartedAt), formatter.FormatTotalSize(lastScan.Plan.TotalSizeOnDisk));
        else
            LastClean.Detail = formatter.GetString(StringKeys.HomeNoScanYet);
    }
    #endregion
}
