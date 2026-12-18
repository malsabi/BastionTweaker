using Bastion.App.Services;
using Bastion.App.Views;
using Bastion.Catalog;
using Bastion.Core.Interfaces;
using Bastion.Core.Services;
using Bastion.Presentation.Interfaces;
using Bastion.Presentation.ViewModels;
using Bastion.Windows.Hosting;
using Bastion.Windows.Processes;
using Bastion.Windows.Security;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;

namespace Bastion.App;

/// <summary>
/// Composes the app's services and opens the shell window. Pages are created by the
/// frame, so they take their view models from <see cref="GetService{T}"/>.
/// </summary>
public partial class App : Application
{
    #region Static Fields
    private static ServiceProvider? services;
    #endregion

    #region Fields
    private ShellWindow? shellWindow;
    #endregion

    public App()
    {
        InitializeComponent();
        services = ConfigureServices();
    }

    #region Private Methods
    private static ServiceProvider ConfigureServices()
    {
        ServiceCollection collection = new ServiceCollection();

        collection.AddSingleton<ILocalizedStrings, ResourceLoaderStrings>();
        collection.AddSingleton<ICatalogSource, EmbeddedCatalogSource>();
        collection.AddSingleton<IElevationService, ElevationService>();
        collection.AddSingleton<NavigationService>();
        collection.AddSingleton<INavigationService>(provider => provider.GetRequiredService<NavigationService>());
        collection.AddSingleton<IMessenger>(WeakReferenceMessenger.Default);
        collection.AddSingleton<IDialogService, DialogService>();
        collection.AddSingleton<UserRightsLauncher>();
        collection.AddSingleton<IShellLauncher, ShellLauncher>();
        collection.AddBastionStorageScan();
        collection.AddBastionCleaning(AppContext.BaseDirectory);
        collection.AddBastionMachine();
        collection.AddBastionStartup();
        collection.AddBastionServices();
        collection.AddBastionApps();
        collection.AddSingleton<HistoryReader>();
        collection.AddSingleton<ISuggestionSource, SuggestionCounter>();
        collection.AddSingleton<IElevatedAgentRunner, NotElevatedAgentRunner>();
        collection.AddSingleton<ExecutableIconLoader>();
        collection.AddSingleton<IFolderPicker, FolderPickerService>();
        collection.AddSingleton<IThemeService, ThemeService>();
        collection.AddSingleton<AccentContrastService>();

        collection.AddSingleton<ShellViewModel>();
        collection.AddSingleton<HomeViewModel>();
        collection.AddSingleton<CleanViewModel>();
        collection.AddSingleton<StartupViewModel>();
        collection.AddSingleton<ServicesViewModel>();
        collection.AddSingleton<AppsViewModel>();
        collection.AddSingleton<HistoryViewModel>();
        collection.AddSingleton<SettingsViewModel>();
        collection.AddSingleton<ShellWindow>();

        return collection.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }
    #endregion

    #region Override Methods
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        AccentContrastService accent = GetService<AccentContrastService>();
        accent.Start(Resources);
        shellWindow = GetService<ShellWindow>();
        GetService<IThemeService>().Apply(GetService<ISettingsStore>().Load().Theme);

        if (shellWindow.Content is FrameworkElement root)
            accent.Attach(root);

        shellWindow.Activate();
    }
    #endregion

    #region Static Methods
    public static T GetService<T>() where T : notnull
    {
        if (services == null)
            throw new InvalidOperationException("The app's services are not ready yet.");

        return services.GetRequiredService<T>();
    }
    #endregion
}
