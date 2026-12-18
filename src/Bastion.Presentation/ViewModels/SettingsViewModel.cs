using System.Collections.ObjectModel;
using System.Reflection;
using Bastion.Core.Enums;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;
using Bastion.Core.Services;
using Bastion.Presentation.Constants;
using Bastion.Presentation.Interfaces;
using Bastion.Presentation.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Bastion.Presentation.ViewModels;

/// <summary>
/// The Settings page: exclusions, build folders, automatic scans, theme and About.
///
/// Exclusions are the same list the agent's "exclude" command keeps, with Bastion's own
/// repository shown beside them because it is always excluded. Build folders are where
/// build output is looked for; while none is added, each profile's source folder is used,
/// and those defaults are listed with a note. Adding a folder then keeps the defaults in
/// the list so nothing silently stops being scanned.
///
/// Automatic scans need Bastion installed for all users: the Install card copies it to
/// Program Files, and the three switches can be changed only from that installed copy.
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    #region Constants
    public const string RepositoryUrl = "https://github.com/malsabi/BastionTweaker";
    #endregion

    #region Static Fields
    private static readonly AppTheme[] themes = [AppTheme.System, AppTheme.Light, AppTheme.Dark];
    #endregion

    #region Fields
    private readonly IExclusionStore exclusionStore;
    private readonly IEnumerable<IAutomaticExclusionSource> automaticExclusions;
    private readonly ISettingsStore settingsStore;
    private readonly IStorageLocationsProvider locationsProvider;
    private readonly IFolderPicker folderPicker;
    private readonly IThemeService themeService;
    private readonly AutoScanManager autoScans;
    private readonly IAppInstaller installer;
    private readonly IInstallLocation installLocation;
    private readonly IDialogService dialogs;
    private readonly DisplayFormatter formatter;
    private bool isLoading;
    #endregion

    #region Bindable Properties
    [ObservableProperty]
    public partial int ThemeIndex { get; set; }

    [ObservableProperty]
    public partial bool ScanAtSignIn { get; set; }

    [ObservableProperty]
    public partial bool ScanWeekly { get; set; }

    [ObservableProperty]
    public partial bool CleanSafeItems { get; set; }

    [ObservableProperty]
    public partial bool CanChangeAutoScans { get; set; }

    [ObservableProperty]
    public partial bool CanInstall { get; set; }

    [ObservableProperty]
    public partial bool IsInstalling { get; set; }

    [ObservableProperty]
    public partial string InstallTitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string InstallDetail { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string MessageText { get; set; } = string.Empty;
    #endregion

    #region Properties
    public ObservableCollection<PathRowViewModel> Exclusions { get; } = [];

    public ObservableCollection<PathRowViewModel> BuildFolders { get; } = [];

    public string VersionText { get; }

    public Uri RepositoryUri { get; } = new Uri(RepositoryUrl);

    public bool HasMessage
    {
        get
        {
            return MessageText.Length > 0;
        }
    }
    #endregion

    public SettingsViewModel(IExclusionStore exclusionStore, IEnumerable<IAutomaticExclusionSource> automaticExclusions, ISettingsStore settingsStore, IStorageLocationsProvider locationsProvider, IFolderPicker folderPicker, IThemeService themeService, AutoScanManager autoScans, IAppInstaller installer, IInstallLocation installLocation, IDialogService dialogs, ILocalizedStrings strings)
    {
        this.autoScans = autoScans;
        this.installer = installer;
        this.installLocation = installLocation;
        this.dialogs = dialogs;
        this.exclusionStore = exclusionStore;
        this.automaticExclusions = automaticExclusions;
        this.settingsStore = settingsStore;
        this.locationsProvider = locationsProvider;
        this.folderPicker = folderPicker;
        this.themeService = themeService;
        formatter = new DisplayFormatter(strings);
        VersionText = formatter.Format(StringKeys.SettingsVersion, GetVersion());
    }

    #region Public Methods
    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        isLoading = true;
        MessageText = string.Empty;
        AppSettings settings = settingsStore.Load();
        ThemeIndex = Math.Max(0, Array.IndexOf(themes, settings.Theme));
        ShowAutoScans();
        isLoading = false;

        ShowBuildFolders(settings);
        await ShowExclusionsAsync(cancellationToken);
    }
    #endregion

    #region Private Methods
    private async Task ShowExclusionsAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<string> chosen = exclusionStore.Load();
        List<string> automatic = [];

        foreach (IAutomaticExclusionSource source in automaticExclusions)
            automatic.AddRange(await source.GetExclusionsAsync(cancellationToken));

        string note = formatter.GetString(StringKeys.SettingsAutomaticExclusion);
        Exclusions.Clear();

        foreach (string path in chosen)
            Exclusions.Add(new PathRowViewModel(path, string.Empty, RemoveExclusion));

        foreach (string path in automatic.Distinct(StringComparer.OrdinalIgnoreCase).Where(path => !chosen.Contains(path, StringComparer.OrdinalIgnoreCase)))
            Exclusions.Add(new PathRowViewModel(path, note, null));
    }

    private void ShowBuildFolders(AppSettings settings)
    {
        BuildFolders.Clear();

        if (settings.BuildFolders.Count > 0)
        {
            foreach (string path in settings.BuildFolders)
                BuildFolders.Add(new PathRowViewModel(path, string.Empty, RemoveBuildFolder));

            return;
        }

        string note = formatter.GetString(StringKeys.SettingsDefaultBuildFolder);

        foreach (string path in locationsProvider.GetLocations(new StorageScanRequest()).BuildRoots)
            BuildFolders.Add(new PathRowViewModel(path, note, null));
    }

    /// <summary>
    /// The Install card and the switches, as this copy of Bastion can change them.
    /// </summary>
    private void ShowAutoScans()
    {
        AutoScanSettings choices = autoScans.Read();
        ScanAtSignIn = choices.ScanAtSignIn;
        ScanWeekly = choices.ScanWeekly;
        CleanSafeItems = choices.CleanSafeItems;
        CanChangeAutoScans = autoScans.CanSchedule();
        CanInstall = installer.CanInstall();

        if (installLocation.IsInstalled())
        {
            InstallTitle = formatter.GetString(StringKeys.SettingsInstalledTitle);
            InstallDetail = formatter.Format(installLocation.IsRunningInstalled() ? StringKeys.SettingsInstalledDetail : StringKeys.SettingsInstalledElsewhereDetail, installLocation.InstalledFolder);
            CanInstall = false;
            return;
        }

        InstallTitle = formatter.GetString(StringKeys.SettingsInstallTitle);
        InstallDetail = formatter.GetString(CanInstall ? StringKeys.SettingsInstallDetail : StringKeys.SettingsInstallNoManifestDetail);
    }

    private void SaveAutoScans()
    {
        if (isLoading)
            return;

        AutoScanSaveResult result = autoScans.Save(new AutoScanSettings(ScanAtSignIn, ScanWeekly, CleanSafeItems));

        if (result == AutoScanSaveResult.Saved)
        {
            MessageText = string.Empty;
            return;
        }

        MessageText = formatter.GetString(result switch
        {
            AutoScanSaveResult.NeedsInstall => StringKeys.SettingsAutoScanNeedsInstall,
            AutoScanSaveResult.AgentNotVerified => StringKeys.SettingsAutoScanAgentNotVerified,
            _ => StringKeys.SettingsAutoScanFailed
        });
        isLoading = true;
        ShowAutoScans();
        isLoading = false;
    }

    [RelayCommand]
    private async Task InstallAsync()
    {
        string folder = installLocation.InstalledFolder;
        bool confirmed = await dialogs.ConfirmAsync(formatter.GetString(StringKeys.SettingsInstallConfirmTitle), formatter.Format(StringKeys.SettingsInstallConfirmMessage, folder), formatter.GetString(StringKeys.SettingsInstallConfirm), formatter.GetString(StringKeys.SettingsInstallCancel));

        if (!confirmed)
            return;

        IsInstalling = true;
        InstallOutcome outcome = await Task.Run(installer.Install);
        IsInstalling = false;

        MessageText = outcome.Result switch
        {
            InstallResult.Installed => string.Empty,
            InstallResult.Mismatch => formatter.Format(StringKeys.SettingsInstallMismatch, outcome.Detail ?? string.Empty),
            _ => formatter.Format(StringKeys.SettingsInstallFailed, outcome.Detail ?? string.Empty)
        };
        isLoading = true;
        ShowAutoScans();
        isLoading = false;
    }

    [RelayCommand]
    private async Task AddExclusionAsync(CancellationToken cancellationToken)
    {
        string? path = await folderPicker.PickFolderAsync();

        if (path == null)
            return;

        if (TrySave(() => exclusionStore.Add(path)))
            await ShowExclusionsAsync(cancellationToken);
    }

    [RelayCommand]
    private async Task AddBuildFolderAsync()
    {
        string? path = await folderPicker.PickFolderAsync();

        if (path == null)
            return;

        List<string> folders = BuildFolders.Select(row => row.Path).ToList();

        if (folders.Contains(path, StringComparer.OrdinalIgnoreCase))
            return;

        folders.Add(path);
        SaveBuildFolders(folders);
    }

    private async void RemoveExclusion(PathRowViewModel row)
    {
        if (TrySave(() => exclusionStore.Remove(row.Path)))
            await ShowExclusionsAsync(CancellationToken.None);
    }

    private void RemoveBuildFolder(PathRowViewModel row)
    {
        SaveBuildFolders(BuildFolders.Where(other => other.CanRemove && !ReferenceEquals(other, row)).Select(other => other.Path).ToList());
    }

    private void SaveBuildFolders(List<string> folders)
    {
        AppSettings settings = settingsStore.Load() with { BuildFolders = folders };

        if (TrySave(() => settingsStore.Save(settings)))
            ShowBuildFolders(settings);
    }

    private bool TrySave(Action save)
    {
        try
        {
            save();
            MessageText = string.Empty;
            return true;
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException)
        {
            MessageText = formatter.Format(StringKeys.SettingsSaveFailed, exception.Message);
            return false;
        }
    }
    #endregion

    #region Partial Methods
    partial void OnScanAtSignInChanged(bool value)
    {
        SaveAutoScans();
    }

    partial void OnScanWeeklyChanged(bool value)
    {
        SaveAutoScans();
    }

    partial void OnCleanSafeItemsChanged(bool value)
    {
        SaveAutoScans();
    }

    partial void OnThemeIndexChanged(int value)
    {
        if (isLoading || value < 0 || value >= themes.Length)
            return;

        AppTheme theme = themes[value];
        AppSettings settings = settingsStore.Load() with { Theme = theme };

        if (TrySave(() => settingsStore.Save(settings)))
            themeService.Apply(theme);
    }
    #endregion

    #region Static Methods
    private static string GetVersion()
    {
        Version? version = typeof(SettingsViewModel).Assembly.GetName().Version;

        if (version == null)
            return string.Empty;

        return version.ToString(3);
    }
    #endregion
}
