using Bastion.Agent.Commands;
using Bastion.Agent.Interfaces;
using Bastion.Core.Interfaces;
using Bastion.Core.Services;
using Bastion.Windows.Cleaning;
using Bastion.Windows.Processes;
using Bastion.Windows.Security;
using Bastion.Windows.Storage;
using Bastion.Windows.Storage.Detectors;
using Bastion.Windows.Storage.Sources;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Bastion.Agent.Hosting;

/// <summary>
/// Composes the agent's services. Commands are registered here as
/// <see cref="IAgentCommand"/> singletons, and the storage scan as one
/// <see cref="IStorageDetector"/> per category over replaceable sources.
/// Tests call <see cref="Create"/> and replace services before building.
/// </summary>
public static class AgentHostBuilder
{
    #region Static Methods
    public static HostApplicationBuilder Create(string[] arguments)
    {
        HostApplicationBuilderSettings settings = new HostApplicationBuilderSettings
        {
            Args = arguments,
            ContentRootPath = AppContext.BaseDirectory
        };

        HostApplicationBuilder builder = Host.CreateApplicationBuilder(settings);
        builder.Services.AddSingleton<IElevationService, ElevationService>();
        builder.Services.AddSingleton<IAgentConsole, SystemAgentConsole>();
        builder.Services.AddSingleton<IElevatedRelauncher, ProcessElevatedRelauncher>();
        builder.Services.AddSingleton<AgentApplication>();
        AddStorageScan(builder.Services);
        builder.Services.AddSingleton<IAgentCommand, ScanCommand>();
        AddCleaning(builder.Services);
        builder.Services.AddSingleton<IAgentCommand, CleanCommand>();
        builder.Services.AddSingleton<IAgentCommand, JournalCommand>();
        builder.Services.AddSingleton<IAgentCommand, ExcludeCommand>();
        return builder;
    }

    private static void AddStorageScan(IServiceCollection services)
    {
        services.AddSingleton<IDiskMap, DiskMap>();
        services.AddSingleton<FolderMeasurer>();
        services.AddSingleton<IProcessRunner, ProcessRunner>();

        // Git is looked up once, at start-up, on PATH only.
        string? gitPath = GitExecutableLocator.Find(Environment.GetEnvironmentVariable("PATH"));
        services.AddSingleton<IGitRepository>(provider => new GitCommandRepository(provider.GetRequiredService<IProcessRunner>(), provider.GetRequiredService<IElevationService>(), gitPath));
        services.AddSingleton<IStorageLocationsProvider, WindowsStorageLocationsProvider>();
        services.AddSingleton<INuGetLocator, NuGetLocalsLocator>();
        services.AddSingleton<IComponentStoreAnalyzer, DismComponentStoreAnalyzer>();
        services.AddSingleton<ISystemFileSettings, WindowsSystemFileSettings>();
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
        services.AddSingleton<IStorageDetector, ComponentStoreDetector>();
        services.AddSingleton<IStorageDetector, SystemFileDetector>();
        services.AddSingleton<IStorageDetector, VirtualMachineDetector>();
        services.AddSingleton<IStorageDetector, GameInstallDetector>();
        services.AddSingleton<IStorageDetector, ProtectedFolderDetector>();
        services.AddSingleton<StorageScanner>();
    }

    private static void AddCleaning(IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IAppDataFolder, LocalAppDataFolder>();
        services.AddSingleton<ICleanPlanStore, CleanPlanStore>();
        services.AddSingleton<ICleanPlanner, CleanPlanner>();
        services.AddSingleton<ICleanExecutor, CleanExecutor>();
        services.AddSingleton<ICleanJournal, CleanJournal>();
        services.AddSingleton<IExclusionStore, ExclusionStore>();
        services.AddSingleton<ExclusionResolver>();

        // The repository the agent runs from is never planned or deleted.
        services.AddSingleton<IAutomaticExclusionSource>(provider => new RunningRepositoryExclusion(provider.GetRequiredService<IGitRepository>(), AppContext.BaseDirectory));
    }
    #endregion
}
