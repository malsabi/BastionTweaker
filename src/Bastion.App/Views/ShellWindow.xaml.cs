using Bastion.App.Services;
using Bastion.Presentation.Enums;
using Bastion.Presentation.ViewModels;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Graphics;

namespace Bastion.App.Views;

/// <summary>
/// The main window: a Mica backdrop, the custom title bar and the navigation pane, with
/// the pages shown in its frame. It opens at 1280 by 800, the size the design uses.
/// </summary>
public sealed partial class ShellWindow : Window
{
    #region Constants
    private const int DesignWidth = 1280;
    private const int DesignHeight = 800;
    private const string IconFile = @"Assets\Bastion.ico";
    #endregion

    #region Fields
    private readonly NavigationService navigation;
    private bool isSyncingSelection;
    #endregion

    #region Properties
    public ShellViewModel ViewModel { get; }
    #endregion

    public ShellWindow(ShellViewModel viewModel, NavigationService navigation)
    {
        ViewModel = viewModel;
        this.navigation = navigation;
        InitializeComponent();

        Title = viewModel.Title;
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(ShellTitleBar);
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        AppWindow.SetIcon(Path.Join(AppContext.BaseDirectory, IconFile));

        navigation.Attach(ContentFrame);
        navigation.Navigated += OnNavigated;
        RootGrid.Loaded += OnRootLoaded;
    }

    #region Private Methods
    private void SizeToDesign()
    {
        double scale = RootGrid.XamlRoot?.RasterizationScale ?? 1d;
        AppWindow.Resize(new SizeInt32((int)Math.Round(DesignWidth * scale), (int)Math.Round(DesignHeight * scale)));
    }

    private NavigationViewItem? FindItem(AppPage page)
    {
        if (page == AppPage.Settings)
            return ShellNavigationView.SettingsItem as NavigationViewItem;

        string tag = page.ToString();
        return ShellNavigationView.MenuItems.OfType<NavigationViewItem>().FirstOrDefault(item => string.Equals(item.Tag as string, tag, StringComparison.Ordinal));
    }
    #endregion

    #region Event Handlers
    private void OnRootLoaded(object sender, RoutedEventArgs e)
    {
        RootGrid.Loaded -= OnRootLoaded;
        SizeToDesign();
        navigation.NavigateTo(AppPage.Home, null);
        _ = ViewModel.CheckDriftAsync(CancellationToken.None);
    }

    private void OnNavigationSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (isSyncingSelection)
            return;

        if (args.IsSettingsSelected)
        {
            navigation.NavigateTo(AppPage.Settings, null);
            return;
        }

        if (args.SelectedItem is NavigationViewItem item && Enum.TryParse(item.Tag as string, out AppPage page))
            navigation.NavigateTo(page, null);
    }

    private void OnNavigated(object? sender, AppPage page)
    {
        isSyncingSelection = true;
        ShellNavigationView.SelectedItem = FindItem(page);
        isSyncingSelection = false;
    }
    #endregion
}
