using Bastion.Core.Enums;
using Bastion.Core.Models;
using Bastion.Presentation.ViewModels;
using Bastion.Tests.Doubles;
using Bastion.Tests.Fixtures;
using Bastion.Windows.Cleaning;
using Bastion.Windows.Settings;

namespace Bastion.Tests.Presentation;

/// <summary>
/// The Settings page against the real exclusion and settings files in a temporary folder:
/// what is listed, what can be removed, how folders are added and removed, and the theme.
/// </summary>
public sealed class SettingsViewModelTests : IDisposable
{
    #region Fields
    private readonly TemporaryFolder folder = new TemporaryFolder();
    private readonly ExclusionStore exclusions;
    private readonly SettingsStore settings;
    private readonly ScriptedFolderPicker picker = new ScriptedFolderPicker();
    private readonly RecordingThemeService themes = new RecordingThemeService();
    private readonly string repository;
    private readonly string defaultSource;
    #endregion

    public SettingsViewModelTests()
    {
        FixedAppDataFolder appData = new FixedAppDataFolder(folder.CreateFolder("BastionData"));
        exclusions = new ExclusionStore(appData);
        settings = new SettingsStore(appData);
        repository = folder.CreateFolder(@"repos\BastionTweaker");
        defaultSource = folder.CreateFolder(@"Users\alice\source");
    }

    #region Public Methods
    [Fact]
    public async Task ChosenExclusionsCanBeRemovedAndBastionsOwnRepositoryCannot()
    {
        string artifacts = folder.CreateFolder(@"repos\App\artifacts");
        exclusions.Add(artifacts);
        SettingsViewModel viewModel = await LoadAsync();

        Assert.Equal([artifacts, repository], viewModel.Exclusions.Select(row => row.Path));
        Assert.True(viewModel.Exclusions[0].CanRemove);
        Assert.Equal(artifacts, viewModel.Exclusions[0].Text);
        Assert.False(viewModel.Exclusions[1].CanRemove);
        Assert.False(viewModel.Exclusions[1].RemoveCommand.CanExecute(null));
        Assert.Equal($"{repository}  (Bastion\u2019s own repository, always excluded)", viewModel.Exclusions[1].Text);
        Assert.Equal("Version 0.1.0", viewModel.VersionText);
    }

    [Fact]
    public async Task AnExclusionIsAddedFromThePickerAndRemovedAgain()
    {
        string downloads = folder.CreateFolder(@"Users\alice\Downloads");
        SettingsViewModel viewModel = await LoadAsync();
        picker.Folders.Enqueue(null);
        picker.Folders.Enqueue(downloads);

        await viewModel.AddExclusionCommand.ExecuteAsync(null);
        Assert.Empty(exclusions.Load());

        await viewModel.AddExclusionCommand.ExecuteAsync(null);
        Assert.Equal([downloads], exclusions.Load());
        Assert.Equal([downloads, repository], viewModel.Exclusions.Select(row => row.Path));

        viewModel.Exclusions[0].RemoveCommand.Execute(null);
        Assert.Empty(exclusions.Load());
        Assert.Equal([repository], viewModel.Exclusions.Select(row => row.Path));
    }

    [Fact]
    public async Task DefaultBuildFoldersAreListedAndKeptWhenAFolderIsAdded()
    {
        string work = folder.CreateFolder(@"D\work");
        SettingsViewModel viewModel = await LoadAsync();

        PathRowViewModel fallback = Assert.Single(viewModel.BuildFolders);
        Assert.Equal((defaultSource, false), (fallback.Path, fallback.CanRemove));
        Assert.Equal($"{defaultSource}  (default while no build folder is added)", fallback.Text);

        picker.Folders.Enqueue(work);
        await viewModel.AddBuildFolderCommand.ExecuteAsync(null);

        Assert.Equal([defaultSource, work], settings.Load().BuildFolders);
        Assert.All(viewModel.BuildFolders, row => Assert.True(row.CanRemove));

        viewModel.BuildFolders[1].RemoveCommand.Execute(null);
        viewModel.BuildFolders[0].RemoveCommand.Execute(null);

        Assert.Empty(settings.Load().BuildFolders);
        Assert.False(Assert.Single(viewModel.BuildFolders).CanRemove);
    }

    [Fact]
    public async Task ChoosingAThemeSavesItAndAppliesIt()
    {
        settings.Save(new AppSettings { Theme = AppTheme.Dark });
        SettingsViewModel viewModel = await LoadAsync();

        Assert.Equal(2, viewModel.ThemeIndex);
        Assert.Empty(themes.Applied);

        viewModel.ThemeIndex = 1;

        Assert.Equal(AppTheme.Light, settings.Load().Theme);
        Assert.Equal([AppTheme.Light], themes.Applied);
    }
    #endregion

    #region Private Methods
    private async Task<SettingsViewModel> LoadAsync()
    {
        StorageLocations locations = new StorageLocations { SystemDrive = "C:", WindowsDirectory = @"C:\Windows", ProgramFiles = @"C:\Program Files", ProgramFilesX86 = @"C:\Program Files (x86)", ProgramData = @"C:\ProgramData", BuildRoots = [defaultSource] };
        SettingsViewModel viewModel = new SettingsViewModel(exclusions, [new FixedAutomaticExclusions([repository])], settings, new FixedLocationsProvider(locations), picker, themes, new ResourceFileStrings());
        await viewModel.LoadAsync(TestContext.Current.CancellationToken);
        return viewModel;
    }
    #endregion

    #region Interface Implementations
    void IDisposable.Dispose()
    {
        ((IDisposable)folder).Dispose();
    }
    #endregion
}
