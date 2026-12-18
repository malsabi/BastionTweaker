using System.Globalization;
using Bastion.App.SampleData;
using Bastion.App.Services;
using Bastion.App.Views;
using Bastion.Catalog;
using Bastion.Core.Interfaces;
using Bastion.Core.Services;
using Bastion.Presentation.Constants;
using Bastion.Presentation.Interfaces;
using Bastion.Presentation.ViewModels;
using Bastion.Windows.Hosting;
using Bastion.Windows.Install;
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
    private static readonly bool isSampleData = SampleDataMode.IsRequested(Environment.GetCommandLineArgs());
    #endregion

    #region Fields
    private ShellWindow? shellWindow;
    #endregion

    public App()
    {
        InitializeComponent();

        // The file list Install checks copies against, read before anything can change
        // the files next to the app.
        IntegrityManifest.CaptureRunningApp();
        services = ConfigureServices();
    }

    #region Private Methods
    /// <summary>
    /// Creates or checks Bastion's data folder before anything reads from it, and stops
    /// with the reason when an account other than administrators can change it.
    /// </summary>
    private static bool CheckTrustedData()
    {
        if (GetService<IAppDataFolder>() is not TrustedDataFolder folder)
            return true;

        try
        {
            folder.CheckNow();
            return true;
        }
        catch (TrustedStorageException exception)
        {
            ILocalizedStrings strings = GetService<ILocalizedStrings>();
            string message = string.Format(CultureInfo.CurrentCulture, strings.GetString(StringKeys.AppTrustedStorageText), exception.FolderPath, exception.Reason);
            StartupProblem.Show(strings.GetString(StringKeys.AppTrustedStorageTitle), message);
            return false;
        }
    }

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
        collection.AddBastionTweaks();
        collection.AddBastionUnlock();
        collection.AddBastionAutoScan();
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
        collection.AddSingleton<TweaksViewModel>();
        collection.AddSingleton<UnlockViewModel>();
        collection.AddSingleton<HistoryViewModel>();
        collection.AddSingleton<SettingsViewModel>();
        collection.AddSingleton<ShellWindow>();

        if (isSampleData)
            SampleDataMode.Use(collection);

        return collection.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }
    #endregion

    #region Override Methods
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        if (!CheckTrustedData())
        {
            Exit();
            return;
        }

        if (isSampleData)
            Task.Run(() => SampleDataMode.SeedAsync(GetServiceProvider(), CancellationToken.None)).GetAwaiter().GetResult();

        AccentContrastService accent = GetService<AccentContrastService>();
        accent.Start(Resources);
        shellWindow = GetService<ShellWindow>();
        GetService<IThemeService>().Apply(GetService<ISettingsStore>().Load().Theme);

        if (shellWindow.Content is FrameworkElement root)
            accent.Attach(root);

        if (isSampleData)
        {
            shellWindow.Closed += OnSampleWindowClosed;
            _ = GetService<UnlockViewModel>().InspectAsync(SampleUnlockMachine.HeldFile);
        }

        shellWindow.Activate();
    }
    #endregion

    #region Event Handlers
    private static void OnSampleWindowClosed(object sender, WindowEventArgs args)
    {
        SampleDataMode.CleanUp(GetServiceProvider());
    }
    #endregion

    #region Static Methods
    private static ServiceProvider GetServiceProvider()
    {
        return services ?? throw new InvalidOperationException("The app's services are not ready yet.");
    }

    public static T GetService<T>() where T : notnull
    {
        if (services == null)
            throw new InvalidOperationException("The app's services are not ready yet.");

        return services.GetRequiredService<T>();
    }
    #endregion
}
