using Bastion.App.Interfaces;
using Bastion.App.Services;
using Bastion.App.ViewModels;
using Bastion.App.Views;
using Bastion.Catalog;
using Bastion.Core.Interfaces;
using Bastion.Windows.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;

namespace Bastion.App;

public partial class App : Application
{
    #region Fields
    private readonly ServiceProvider services;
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

        collection.AddSingleton<ShellViewModel>();
        collection.AddSingleton<ShellWindow>();

        return collection.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }
    #endregion

    #region Override Methods
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        shellWindow = services.GetRequiredService<ShellWindow>();
        shellWindow.Activate();
    }
    #endregion
}
