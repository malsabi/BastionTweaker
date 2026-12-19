using Bastion.Catalog;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;
using Bastion.Core.Services;
using Bastion.Windows.Apps;
using Bastion.Windows.AutoScan;
using Bastion.Windows.Cleaning;
using Bastion.Windows.Install;
using Bastion.Windows.Machine;
using Bastion.Windows.Processes;
using Bastion.Windows.Security;
using Bastion.Windows.Services;
using Bastion.Windows.Settings;
using Bastion.Windows.Startup;
using Bastion.Windows.Storage;
using Bastion.Windows.Storage.Detectors;
using Bastion.Windows.Storage.Sources;
using Bastion.Windows.Tweaks;
using Bastion.Windows.Unlock;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Bastion.Windows.Hosting;

/// <summary>
/// Registers the Windows implementations the agent and the app share, so both run the
/// same scan, plan and clean. Tests replace single services after calling these.
/// </summary>
public static class BastionServices
{
    #region Static Methods
    /// <summary>
    /// Bastion's data folder under %ProgramData%, which only administrators and SYSTEM can
    /// change. Registered once; tests replace it with a fixture folder.
    /// </summary>
    public static IServiceCollection AddTrustedData(this IServiceCollection services)
    {
        services.TryAddSingleton<IElevationService, ElevationService>();
        services.TryAddSingleton<IAppDataFolder>(provider => new TrustedDataFolder(provider.GetRequiredService<IElevationService>()));
        return services;
    }

    /// <summary>
    /// The account signed in to the desktop, from the shell's token. Per-user changes go to it.
    /// </summary>
    public static IServiceCollection AddDesktopUser(this IServiceCollection services)
    {
        services.TryAddSingleton<IDesktopUser, ShellDesktopUser>();
        return services;
    }

    /// <summary>
    /// The storage scan: one detector per category over replaceable sources.
    /// </summary>
    public static IServiceCollection AddBastionStorageScan(this IServiceCollection services)
    {
        services.TryAddSingleton<IElevationService, ElevationService>();
        services.AddSingleton<IDiskMap, DiskMap>();
        services.AddSingleton<FolderMeasurer>();
        services.TryAddSingleton<IProcessRunner, ProcessRunner>();

        // Git is looked up once, at start-up, on PATH only.
        string? gitPath = GitExecutableLocator.Find(Environment.GetEnvironmentVariable("PATH"));
        // Git runs with the user's own rights, also when Bastion is elevated.
        services.AddSingleton<IGitRepository>(provider => new GitCommandRepository(UserRightsProcessRunner.Create(provider.GetRequiredService<IElevationService>()), gitPath));
        services.AddSingleton<IStorageLocationsProvider, WindowsStorageLocationsProvider>();
        services.AddSingleton<INuGetLocator, NuGetLocalsLocator>();
        services.AddSingleton<IComponentStoreAnalyzer, DismComponentStoreAnalyzer>();
        services.AddSingleton<IComponentStoreCleaner, DismComponentStoreCleaner>();
        services.TryAddSingleton<ISystemFileSettings, WindowsSystemFileSettings>();
        services.AddSingleton<IVirtualMachineInventory, HypervisorInventory>();
        services.AddSingleton<IInstalledGameSource, SteamGameSource>();
        services.AddSingleton<IInstalledGameSource, EpicGameSource>();
        services.AddSingleton<IInstalledGameSource, XboxGameSource>();
        services.AddSingleton<IInstalledGameSource, UninstallRegistryGameSource>();
        services.AddSingleton<IStorageDetector, NuGetCacheDetector>();
        services.AddSingleton<IStorageDetector, BuildOutputDetector>();
        services.AddSingleton<IStorageDetector, AndroidEmulatorDetector>();
        services.AddSingleton<IStorageDetector, DeveloperKitDetector>();
        services.AddSingleton<IStorageDetector, TemporaryFilesDetector>();
        services.AddSingleton<IStorageDetector, WindowsTempDetector>();
        services.AddSingleton<IStorageDetector, OtherUsersTempDetector>();
        services.AddSingleton<IStorageDetector, ComponentStoreDetector>();
        services.AddSingleton<IStorageDetector, SystemFileDetector>();
        services.AddSingleton<IStorageDetector, VirtualMachineDetector>();
        services.AddSingleton<IStorageDetector, GameInstallDetector>();
        services.AddSingleton<IStorageDetector, ProtectedFolderDetector>();
        services.AddSingleton<StorageScanner>();
        return services;
    }

    /// <summary>
    /// Planning, applying and journaling cleans, and the exclusion list. The repository
    /// that holds the running program (found from <paramref name="programFolder"/>) is
    /// never planned or deleted.
    /// </summary>
    public static IServiceCollection AddBastionCleaning(this IServiceCollection services, string programFolder)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddTrustedData();
        services.AddSingleton<ICleanPlanStore, CleanPlanStore>();
        services.AddSingleton<IComponentStoreMeasurementStore, ComponentStoreMeasurementStore>();
        services.AddSingleton<ICleanPlanner, CleanPlanner>();
        services.AddSingleton<ICleanExecutor, CleanExecutor>();
        services.AddSingleton<ICleanJournal, CleanJournal>();
        services.AddSingleton<IExclusionStore, ExclusionStore>();
        services.AddSingleton<ExclusionResolver>();
        services.AddSingleton<IAutomaticExclusionSource>(provider => new RunningRepositoryExclusion(provider.GetRequiredService<IGitRepository>(), programFolder));
        services.AddSingleton<ISettingsStore, SettingsStore>();
        services.AddSingleton<ICleaningEngine, CleaningEngine>();
        return services;
    }

    /// <summary>
    /// Facts about the machine shown on the Home page: drives and running processes.
    /// </summary>
    public static IServiceCollection AddBastionMachine(this IServiceCollection services)
    {
        services.AddSingleton<IDriveSummaryProvider, DriveSummaryProvider>();
        services.AddSingleton<IProcessCounter, ProcessCounter>();
        return services;
    }

    /// <summary>
    /// Reading and changing startup entries. The host adds the <see cref="IElevatedAgentRunner"/>
    /// that hands administrator changes to an elevated agent.
    /// </summary>
    public static IServiceCollection AddBastionStartup(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddTrustedData();
        services.TryAddSingleton<IElevationService, ElevationService>();
        services.TryAddSingleton<IRegistryAccess, WindowsRegistryAccess>();
        services.TryAddSingleton<IFileDescriber, VersionInfoFileDescriber>();
        services.AddSingleton<IShortcutReader, ShellShortcutReader>();
        services.TryAddSingleton<IScheduledTaskService, WindowsScheduledTaskService>();
        services.AddDesktopUser();
        // The user's Startup folder is the desktop user's, not the elevating account's.
        services.AddSingleton(provider => new StartupFolderPaths(provider.GetRequiredService<IDesktopUser>().Find()?.StartupFolder ?? string.Empty, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup)));
        services.AddSingleton<IStartupSource, RegistryRunSource>();
        services.AddSingleton<IStartupSource, StartupFolderSource>();
        services.AddSingleton<IStartupSource, ScheduledTaskSource>();
        services.AddSingleton<IStartupJournal, StartupJournal>();
        services.AddSingleton<StartupManager>();
        return services;
    }

    /// <summary>
    /// Recommendations for services and apps, and reading and changing services.
    /// </summary>
    public static IServiceCollection AddBastionServices(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddTrustedData();
        services.TryAddSingleton<ICatalogSource, EmbeddedCatalogSource>();
        services.TryAddSingleton<IFileDescriber, VersionInfoFileDescriber>();
        services.TryAddSingleton<IHardwareInventory, WmiHardwareInventory>();
        services.TryAddSingleton<RecommendationEngine>();
        services.AddSingleton<IServiceSource, WindowsServiceSource>();
        services.AddSingleton<IServiceController, WindowsServiceController>();
        services.AddSingleton<IServiceJournal, ServiceJournal>();
        services.AddSingleton<ServiceManager>();
        return services;
    }

    /// <summary>
    /// Tweaks from the catalog: one handler per kind of change, the record of previous
    /// values, the journal and the measurements tweaks show.
    /// </summary>
    public static IServiceCollection AddBastionTweaks(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddTrustedData();
        services.AddDesktopUser();
        services.TryAddSingleton<ICatalogSource, EmbeddedCatalogSource>();
        services.TryAddSingleton<IProcessRunner, ProcessRunner>();
        services.TryAddSingleton<IRegistryAccess, WindowsRegistryAccess>();
        services.TryAddSingleton<IScheduledTaskService, WindowsScheduledTaskService>();
        services.TryAddSingleton<ISystemFileSettings, WindowsSystemFileSettings>();
        services.TryAddSingleton<IPowerSettings, WindowsPowerSettings>();
        services.TryAddSingleton<IOptionalFeatures, DismOptionalFeatures>();
        services.TryAddSingleton<IWindowsVersionSource, WindowsVersionSource>();
        services.TryAddSingleton<ITweakMeasurements, SystemTweakMeasurements>();
        services.AddSingleton<ITweakOperationHandler, RegistryTweakHandler>();
        services.AddSingleton<ITweakOperationHandler, PowerSettingTweakHandler>();
        services.AddSingleton<ITweakOperationHandler, ScheduledTaskTweakHandler>();
        services.AddSingleton<ITweakOperationHandler, OptionalFeatureTweakHandler>();
        services.AddSingleton<ITweakStateStore, TweakStateStore>();
        services.AddSingleton<ITweakJournal, TweakJournal>();
        services.AddSingleton<TweakManager>();
        return services;
    }

    /// <summary>
    /// Unlock: finding holders, the refusal policy, deleting with the cleaner's deleter and
    /// the queue the installed sign-in task empties.
    /// </summary>
    public static IServiceCollection AddBastionUnlock(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddTrustedData();
        services.TryAddSingleton<IInstallLocation, InstallLocation>();
        services.TryAddSingleton<IHolderFinder>(_ => new WindowsHolderFinder());
        services.TryAddSingleton<IUnlockFileSystem, WindowsUnlockFileSystem>();
        services.TryAddSingleton(provider => new UnlockPolicy(UnlockLocationsReader.Read(provider.GetRequiredService<IStorageLocationsProvider>(), provider.GetRequiredService<IInstallLocation>())));
        services.TryAddSingleton<IPendingDeleteStore, PendingDeleteStore>();
        services.TryAddSingleton<IUnlockJournal, UnlockJournal>();
        services.TryAddSingleton<UnlockManager>();
        return services;
    }

    /// <summary>
    /// Installed apps: the Uninstall keys, the current user's packages, last use from
    /// Prefetch, uninstalling and the journal History reads.
    /// </summary>
    public static IServiceCollection AddBastionApps(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddTrustedData();
        services.TryAddSingleton<ICatalogSource, EmbeddedCatalogSource>();
        services.TryAddSingleton<IHardwareInventory, WmiHardwareInventory>();
        services.TryAddSingleton<RecommendationEngine>();
        services.AddSingleton<IUninstallRegistry, WindowsUninstallRegistry>();
        services.AddSingleton<IStorePackageSource, StorePackageSource>();
        services.AddSingleton<IProgramRunHistory>(provider => new PrefetchRunHistory(provider.GetRequiredService<TimeProvider>()));
        services.AddSingleton<IInstalledAppSource, WindowsInstalledAppSource>();
        services.AddSingleton<IAppUninstaller, WindowsAppUninstaller>();
        services.AddSingleton<IAppJournal, AppJournal>();
        services.AddSingleton<AppManager>();
        return services;
    }

    /// <summary>
    /// Installing for all users and automatic scans: the installed folder, the installer
    /// with this build's file list, the scheduled tasks and the last scan's summary.
    /// Call after <see cref="AddBastionCleaning"/>, <see cref="AddBastionTweaks"/> and
    /// <see cref="AddBastionUnlock"/>.
    /// </summary>
    public static IServiceCollection AddBastionAutoScan(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddTrustedData();
        services.TryAddSingleton<IInstallLocation, InstallLocation>();
        services.TryAddSingleton<ISecuredFolderFactory, AdministratorsOnlyFolderFactory>();
        services.TryAddSingleton<IInstallRegistration, WindowsInstallRegistration>();
        services.TryAddSingleton<IAppInstaller>(provider => new PackageInstaller(provider.GetRequiredService<IElevationService>(), provider.GetRequiredService<IInstallLocation>(), provider.GetRequiredService<IInstallRegistration>(), provider.GetRequiredService<ISecuredFolderFactory>(), IntegrityManifest.Running, AppContext.BaseDirectory));
        services.TryAddSingleton<IAutoScanScheduler, WindowsAutoScanScheduler>();
        services.TryAddSingleton<IAutoScanSummaryStore, AutoScanSummaryStore>();
        services.TryAddSingleton<AutoScanManager>();
        services.TryAddSingleton<AutoScanRunner>();
        services.TryAddSingleton<UserRightsLauncher>();
        return services;
    }
    #endregion
}
