using System.Collections.ObjectModel;
using System.Reflection;
using Bastion.Core.Enums;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;
using Bastion.Presentation.Constants;
using Bastion.Presentation.Interfaces;
using Bastion.Presentation.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Bastion.Presentation.ViewModels;

/// <summary>
/// The Settings page: exclusions, build folders, theme and About.
///
/// Exclusions are the same list the agent's "exclude" command keeps, with Bastion's own
/// repository shown beside them because it is always excluded. Build folders are where
/// build output is looked for; while none is added, each profile's source folder is used,
/// and those defaults are listed with a note. Adding a folder then keeps the defaults in
/// the list so nothing silently stops being scanned.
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
    private readonly DisplayFormatter formatter;
    private bool isLoading;
    #endregion

    #region Bindable Properties
    [ObservableProperty]
    public partial int ThemeIndex { get; set; }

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

    public SettingsViewModel(IExclusionStore exclusionStore, IEnumerable<IAutomaticExclusionSource> automaticExclusions, ISettingsStore settingsStore, IStorageLocationsProvider locationsProvider, IFolderPicker folderPicker, IThemeService themeService, ILocalizedStrings strings)
    {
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
