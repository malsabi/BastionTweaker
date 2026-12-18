using Bastion.Core.Constants;
using Bastion.Core.Enums;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;

namespace Bastion.App.SampleData;

/// <summary>
/// Clean on the fictional PC: a scan that finds caches, build output and temporary files
/// to clean and larger things to review, a component store measured a few days ago, and
/// a clean that deletes nothing and reports what a real one would, skipped items included.
/// </summary>
public sealed class SampleCleaningEngine : ICleaningEngine
{
    #region Constants
    private const long Megabyte = 1L << 20;
    private const long Gigabyte = 1L << 30;
    private const string UserTemp = @"C:\Users\alex\AppData\Local\Temp";
    private const string WindowsTemp = @"C:\Windows\Temp";
    private const string NuGetPackages = @"C:\Users\alex\.nuget\packages";
    private const string WebProject = @"C:\Users\alex\source\repos\Contoso.Web\src\Contoso.Web";
    private const string ApiProject = @"C:\Users\alex\source\repos\Fabrikam.Api\src\Fabrikam.Api";
    private const int InUseCount = 823;
    private const int ChangedCount = 12;
    #endregion

    #region Static Fields
    private static readonly TimeSpan scanTime = TimeSpan.FromSeconds(2);
    #endregion

    #region Fields
    private readonly TimeProvider timeProvider;
    private ComponentStoreMeasurement measurement;
    #endregion

    public SampleCleaningEngine(TimeProvider timeProvider)
    {
        this.timeProvider = timeProvider;
        measurement = Measure(timeProvider.GetUtcNow().AddDays(-3));
    }

    #region Public Methods
    public async Task<CleanScanResult> ScanAsync(IProgress<StorageScanProgress>? progress, CancellationToken cancellationToken)
    {
        progress?.Report(new StorageScanProgress { Category = StorageCategory.TemporaryFiles, RunningCategories = [StorageCategory.TemporaryFiles, StorageCategory.NuGetCache], CompletedCount = 3, TotalCount = 12 });
        await Task.Delay(scanTime, cancellationToken);
        List<CleanPlanItem> items =
        [
            Item(CleanItemKind.TemporaryEntry, StorageCategory.TemporaryFiles, UserTemp + @"\Contoso Studio", UserTemp, 2_140 * Megabyte, 18_420, true),
            Item(CleanItemKind.TemporaryEntry, StorageCategory.TemporaryFiles, UserTemp + @"\fabrikam-drive-update.msi", UserTemp, 984 * Megabyte, 1, false),
            Item(CleanItemKind.TemporaryEntry, StorageCategory.WindowsTemporaryFiles, WindowsTemp + @"\WinSAT", WindowsTemp, 640 * Megabyte, 2_311, true),
            Item(CleanItemKind.CacheEntry, StorageCategory.NuGetCache, NuGetPackages, NuGetPackages, 4_812 * Megabyte, 61_208, true),
            Item(CleanItemKind.BuildOutputFolder, StorageCategory.BuildOutput, WebProject + @"\bin", WebProject, 1_228 * Megabyte, 3_904, true),
            Item(CleanItemKind.BuildOutputFolder, StorageCategory.BuildOutput, WebProject + @"\obj", WebProject, 386 * Megabyte, 1_716, true),
            Item(CleanItemKind.BuildOutputFolder, StorageCategory.BuildOutput, ApiProject + @"\bin", ApiProject, 702 * Megabyte, 2_008, true)
        ];
        List<StorageFinding> findings =
        [
            .. items.Select(item => Finding(item.Category, item.Path, item.SizeOnDisk, StorageSafety.Safe, ExplanationOf(item.Category), StorageAction.Delete)),
            Finding(StorageCategory.AndroidEmulator, @"C:\Users\alex\.android\avd\Pixel_8_API_35.avd", 9_830 * Megabyte, StorageSafety.Review, StorageExplanationKeys.AndroidDevice, StorageAction.None),
            Finding(StorageCategory.DeveloperKit, @"C:\Program Files\dotnet\sdk\8.0.404", 912 * Megabyte, StorageSafety.Review, StorageExplanationKeys.DotNetSdk, StorageAction.None),
            Finding(StorageCategory.VirtualMachine, @"D:\Virtual Machines\Fabrikam Test\fabrikam-test.vhdx", 38 * Gigabyte, StorageSafety.Review, StorageExplanationKeys.VirtualDisk, StorageAction.None),
            Finding(StorageCategory.GameInstall, @"D:\Games\Adventure Works Racing", 64 * Gigabyte, StorageSafety.Review, StorageExplanationKeys.GameInstall, StorageAction.None),
            Finding(StorageCategory.SystemFile, @"C:\hiberfil.sys", 12_800 * Megabyte, StorageSafety.Review, StorageExplanationKeys.HibernationFile, StorageAction.SettingsChange),
            Finding(StorageCategory.ProtectedFolder, @"C:\ProgramData\Package Cache", 3_400 * Megabyte, StorageSafety.Protected, StorageExplanationKeys.ProtectedPackageCache, StorageAction.None)
        ];
        CleanPlan plan = new CleanPlan { Id = Guid.NewGuid().ToString("N"), CreatedAt = timeProvider.GetUtcNow(), Items = items, TotalSizeOnDisk = items.Sum(item => item.SizeOnDisk), TotalFileCount = items.Sum(item => item.FileCount) };
        StorageScanReport report = new StorageScanReport { StartedAt = timeProvider.GetUtcNow() - scanTime, Elapsed = scanTime, IsElevated = true, Findings = findings };
        return new CleanScanResult { Request = new StorageScanRequest(), Report = report, Plan = plan };
    }

    public ComponentStoreMeasurement? LoadComponentStoreMeasurement()
    {
        return measurement;
    }

    public async Task<ComponentStoreMeasurement> MeasureComponentStoreAsync(CancellationToken cancellationToken)
    {
        await Task.Delay(scanTime, cancellationToken);
        measurement = Measure(timeProvider.GetUtcNow());
        return measurement;
    }

    /// <summary>
    /// Reports a finished clean without deleting anything: every planned item counts as
    /// removed, except temporary files another program had open and a few that changed.
    /// </summary>
    public Task<CleanRun> CleanAsync(CleanScanResult scan, ComponentStoreMeasurement? componentStore, CancellationToken cancellationToken)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        List<CleanDeletion> deleted = scan.Plan.Items.Select(item => new CleanDeletion { Path = item.Path, Kind = item.Kind, Removed = true, FileCount = item.FileCount, BytesFreed = item.SizeOnDisk }).ToList();
        List<CleanSkip> skipped =
        [
            .. Enumerable.Range(1, InUseCount).Select(index => new CleanSkip { Path = $@"{UserTemp}\Contoso Studio\cache\chunk-{index:D4}.tmp", Reason = CleanSkipReason.InUse }),
            .. Enumerable.Range(1, ChangedCount).Select(index => new CleanSkip { Path = $@"{UserTemp}\fabrikam-{index:D2}.log", Reason = CleanSkipReason.Changed })
        ];
        CleanRun run = new CleanRun { Id = Guid.NewGuid().ToString("N"), Mode = CleanMode.Apply, Outcome = CleanOutcome.Completed, StartedAt = now, FinishedAt = now, PlanId = scan.Plan.Id, Plan = scan.Plan, Deleted = deleted, Skipped = skipped, BytesFreed = deleted.Sum(deletion => deletion.BytesFreed) };
        return Task.FromResult(run);
    }
    #endregion

    #region Static Methods
    private static ComponentStoreMeasurement Measure(DateTimeOffset measuredAt)
    {
        StorageFinding finding = Finding(StorageCategory.ComponentStore, @"C:\Windows\WinSxS", 6_340 * Megabyte, StorageSafety.Safe, StorageExplanationKeys.ComponentStore, StorageAction.Compact);
        return new ComponentStoreMeasurement { Finding = finding, MeasuredAt = measuredAt };
    }

    private static CleanPlanItem Item(CleanItemKind kind, StorageCategory category, string path, string allowedRoot, long size, long fileCount, bool isFolder)
    {
        return new CleanPlanItem { Kind = kind, Category = category, Path = path, AllowedRoot = allowedRoot, ResolvedAllowedRoot = allowedRoot, IsFolder = isFolder, SizeOnDisk = size, FileCount = fileCount };
    }

    private static StorageFinding Finding(StorageCategory category, string path, long size, StorageSafety safety, string explanationKey, StorageAction action)
    {
        return new StorageFinding { Category = category, Path = path, SizeOnDisk = size, LogicalSize = size, Safety = safety, ExplanationKey = explanationKey, Action = action };
    }

    private static string ExplanationOf(StorageCategory category)
    {
        return category switch
        {
            StorageCategory.NuGetCache => StorageExplanationKeys.NuGetGlobalPackages,
            StorageCategory.BuildOutput => StorageExplanationKeys.BuildOutput,
            StorageCategory.WindowsTemporaryFiles => StorageExplanationKeys.WindowsTemp,
            _ => StorageExplanationKeys.UserTemp
        };
    }
    #endregion
}
