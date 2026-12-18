using Bastion.Core.Constants;
using Bastion.Core.Enums;
using Bastion.Core.Models;
using Bastion.Presentation.Constants;
using Bastion.Presentation.ViewModels;

namespace Bastion.Presentation.Services;

/// <summary>
/// Turns a scan into the Clean page's groups, in the design's words.
///
/// Safe groups hold what the plan would delete, one group per cleanable category. The
/// component store's cleanup is not a group: the page shows it as its own item, off
/// unless ticked. Review groups hold every review finding, plus safe findings the plan
/// does not cover (one the planner left out, such as an unreadable temporary folder).
/// Protected findings are not listed. Groups are ordered by size, largest first, and so
/// are rows.
/// </summary>
public sealed class CleanResultsBuilder
{
    #region Constants
    private const string BuildOutputGlyph = "\uE943";
    private const string NuGetGlyph = "\uE7B8";
    private const string TemporaryGlyph = "\uE8A5";
    private const string VirtualMachineGlyph = "\uE7F4";
    private const string SystemFileGlyph = "\uE7E8";
    private const string AndroidGlyph = "\uE8EA";
    private const string DeveloperKitGlyph = "\uE90F";
    private const string GameGlyph = "\uE7FC";
    private const string OtherGlyph = "\uE8B7";
    private const string HypervisorFact = "hypervisor";
    private const string HyperV = "Hyper-V";
    private const string VMware = "VMware";
    #endregion

    #region Static Fields
    private static readonly StorageCategory[] safeCategories = [StorageCategory.BuildOutput, StorageCategory.NuGetCache, StorageCategory.TemporaryFiles, StorageCategory.WindowsTemporaryFiles, StorageCategory.OtherUsersTemporaryFiles];

    private static readonly Dictionary<StorageCategory, string> categoryNames = new Dictionary<StorageCategory, string>
    {
        [StorageCategory.NuGetCache] = StringKeys.CleanCategoryNuGetCache,
        [StorageCategory.BuildOutput] = StringKeys.CleanCategoryBuildOutput,
        [StorageCategory.AndroidEmulator] = StringKeys.CleanCategoryAndroidEmulator,
        [StorageCategory.DeveloperKit] = StringKeys.CleanCategoryDeveloperKit,
        [StorageCategory.TemporaryFiles] = StringKeys.CleanCategoryTemporaryFiles,
        [StorageCategory.ComponentStore] = StringKeys.CleanCategoryComponentStore,
        [StorageCategory.SystemFile] = StringKeys.CleanCategorySystemFile,
        [StorageCategory.VirtualMachine] = StringKeys.CleanCategoryVirtualMachine,
        [StorageCategory.GameInstall] = StringKeys.CleanCategoryGameInstall,
        [StorageCategory.ProtectedFolder] = StringKeys.CleanCategoryProtectedFolder,
        [StorageCategory.WindowsTemporaryFiles] = StringKeys.CleanCategoryWindowsTemporaryFiles,
        [StorageCategory.OtherUsersTemporaryFiles] = StringKeys.CleanCategoryOtherUsersTemporaryFiles
    };

    private static readonly Dictionary<string, string> reviewReasons = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [StorageExplanationKeys.BuildOutput] = StringKeys.CleanReasonBuildOutputItem,
        [StorageExplanationKeys.BuildOutputUnverified] = StringKeys.CleanReasonBuildOutputUnverified,
        [StorageExplanationKeys.BuildOutputTracked] = StringKeys.CleanReasonBuildOutputTracked,
        [StorageExplanationKeys.BuildOutputUnchecked] = StringKeys.CleanReasonBuildOutputUnchecked,
        [StorageExplanationKeys.NuGetGlobalPackages] = StringKeys.CleanReasonNuGetGlobalPackages,
        [StorageExplanationKeys.NuGetHttpCache] = StringKeys.CleanReasonCacheEntry,
        [StorageExplanationKeys.NuGetTemp] = StringKeys.CleanReasonNuGetTemp,
        [StorageExplanationKeys.NuGetPluginsCache] = StringKeys.CleanReasonNuGetPluginsCache,
        [StorageExplanationKeys.NuGetOther] = StringKeys.CleanReasonNuGetOther,
        [StorageExplanationKeys.AndroidDevice] = StringKeys.CleanReasonAndroidDevice,
        [StorageExplanationKeys.AndroidSystemImage] = StringKeys.CleanReasonAndroidSystemImage,
        [StorageExplanationKeys.DotNetSdk] = StringKeys.CleanReasonDotNetSdk,
        [StorageExplanationKeys.DotNetPack] = StringKeys.CleanReasonDotNetPack,
        [StorageExplanationKeys.WindowsKit] = StringKeys.CleanReasonWindowsKit,
        [StorageExplanationKeys.UserTemp] = StringKeys.CleanReasonUserTemp,
        [StorageExplanationKeys.WindowsTemp] = StringKeys.CleanReasonWindowsTemp,
        [StorageExplanationKeys.OtherUserTemp] = StringKeys.CleanReasonUserTemp,
        [StorageExplanationKeys.ComponentStore] = StringKeys.CleanReasonComponentStore,
        [StorageExplanationKeys.PageFile] = StringKeys.CleanReasonPageFile,
        [StorageExplanationKeys.HibernationFile] = StringKeys.CleanReasonHibernationFile,
        [StorageExplanationKeys.VirtualCheckpoint] = StringKeys.CleanReasonVirtualCheckpoint,
        [StorageExplanationKeys.GameInstall] = StringKeys.CleanReasonGameInstall
    };

    private static readonly Dictionary<CleanSkipReason, string> skipReasons = new Dictionary<CleanSkipReason, string>
    {
        [CleanSkipReason.NotAllowed] = StringKeys.CleanSkipNotAllowed,
        [CleanSkipReason.OutsideAllowedRoot] = StringKeys.CleanSkipOutsideAllowedRoot,
        [CleanSkipReason.Protected] = StringKeys.CleanSkipProtected,
        [CleanSkipReason.Excluded] = StringKeys.CleanSkipExcluded,
        [CleanSkipReason.Missing] = StringKeys.CleanSkipMissing,
        [CleanSkipReason.InUse] = StringKeys.CleanSkipInUse,
        [CleanSkipReason.AccessDenied] = StringKeys.CleanSkipAccessDenied,
        [CleanSkipReason.TooRecent] = StringKeys.CleanSkipTooRecent,
        [CleanSkipReason.NoProjectFile] = StringKeys.CleanSkipNoProjectFile,
        [CleanSkipReason.NoBuildEvidence] = StringKeys.CleanSkipNoBuildEvidence,
        [CleanSkipReason.SpecialFile] = StringKeys.CleanSkipSpecialFile,
        [CleanSkipReason.Changed] = StringKeys.CleanSkipChanged,
        [CleanSkipReason.Failed] = StringKeys.CleanSkipFailed
    };
    #endregion

    #region Fields
    private readonly DisplayFormatter formatter;
    private readonly Action<string> openFolder;
    #endregion

    public CleanResultsBuilder(DisplayFormatter formatter, Action<string> openFolder)
    {
        this.formatter = formatter;
        this.openFolder = openFolder;
    }

    #region Public Methods
    public string GetCategoryName(StorageCategory category)
    {
        return formatter.GetString(categoryNames[category]);
    }

    public IReadOnlyList<CategoryGroupViewModel> BuildSafeGroups(CleanPlan plan)
    {
        List<CategoryGroupViewModel> groups = [];

        foreach (StorageCategory category in safeCategories)
        {
            List<CleanPlanItem> items = plan.Items.Where(item => item.Category == category).ToList();

            if (items.Count == 0)
                continue;

            List<FindingRowViewModel> rows = items.Select(CreateRow).ToList();
            long fileCount = items.Sum(item => item.FileCount);
            groups.Add(category switch
            {
                StorageCategory.BuildOutput => CreateGroup(BuildOutputGlyph, StringKeys.CleanGroupBuildOutput, formatter.FormatPlural(rows.Count, StringKeys.CleanGroupBuildOutputCountOne, StringKeys.CleanGroupBuildOutputCount, rows.Count), StringKeys.CleanShowAllFolders, rows),
                StorageCategory.NuGetCache => CreateGroup(NuGetGlyph, StringKeys.CleanGroupNuGetCache, formatter.FormatPlural(rows.Count, StringKeys.CleanGroupNuGetCacheCountOne, StringKeys.CleanGroupNuGetCacheCount, rows.Count), StringKeys.CleanShowAllItems, rows),
                StorageCategory.WindowsTemporaryFiles => CreateGroup(TemporaryGlyph, StringKeys.CleanGroupWindowsTemp, formatter.FormatPlural(fileCount, StringKeys.CleanGroupWindowsTempCountOne, StringKeys.CleanGroupWindowsTempCount, fileCount), StringKeys.CleanShowAllItems, rows),
                StorageCategory.OtherUsersTemporaryFiles => CreateGroup(TemporaryGlyph, StringKeys.CleanGroupOtherUsersTemp, formatter.FormatPlural(fileCount, StringKeys.CleanGroupOtherUsersTempCountOne, StringKeys.CleanGroupOtherUsersTempCount, fileCount), StringKeys.CleanShowAllItems, rows),
                _ => CreateGroup(TemporaryGlyph, StringKeys.CleanGroupTemporaryFiles, formatter.FormatPlural(rows.Count, StringKeys.CleanGroupTemporaryFilesCountOne, StringKeys.CleanGroupTemporaryFilesCount, rows.Count), StringKeys.CleanShowAllItems, rows)
            });
        }

        return Order(groups);
    }

    /// <summary>
    /// The component store finding the page offers as its own opt-in item, or null when
    /// the scan has none to offer: DISM could not run, or there is nothing to reclaim.
    /// </summary>
    public static StorageFinding? FindComponentStore(StorageScanReport report)
    {
        return report.Findings.FirstOrDefault(IsComponentStoreItem);
    }

    public IReadOnlyList<CategoryGroupViewModel> BuildReviewGroups(CleanScanResult scan)
    {
        HashSet<string> covered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (CleanPlanItem item in scan.Plan.Items)
        {
            covered.Add(Trim(item.Path));
            covered.Add(Trim(item.AllowedRoot));
        }

        List<StorageFinding> findings = scan.Report.Findings.Where(finding => IsForReview(finding, covered)).ToList();
        List<StorageFinding> virtualMachines = Take(findings, StorageCategory.VirtualMachine);
        List<StorageFinding> nuGet = Take(findings, StorageCategory.NuGetCache);
        List<StorageFinding> systemFiles = Take(findings, StorageCategory.SystemFile);
        List<StorageFinding> android = Take(findings, StorageCategory.AndroidEmulator);
        List<StorageFinding> kits = Take(findings, StorageCategory.DeveloperKit);
        List<StorageFinding> buildOutput = Take(findings, StorageCategory.BuildOutput);
        List<StorageFinding> games = Take(findings, StorageCategory.GameInstall);
        int devices = android.Count(finding => string.Equals(finding.ExplanationKey, StorageExplanationKeys.AndroidDevice, StringComparison.Ordinal));

        List<CategoryGroupViewModel> groups =
        [
            CreateReviewGroup(VirtualMachineGlyph, StringKeys.CleanGroupVirtualMachines, formatter.Format(StringKeys.CleanGroupVirtualMachinesCount, virtualMachines.Count), virtualMachines),
            CreateReviewGroup(NuGetGlyph, StringKeys.CleanGroupNuGetPackages, formatter.GetString(StringKeys.CleanGroupNuGetPackagesCount), nuGet),
            CreateReviewGroup(SystemFileGlyph, StringKeys.CleanGroupSystemFiles, formatter.FormatPlural(systemFiles.Count, StringKeys.CleanGroupSystemFilesCountOne, StringKeys.CleanGroupSystemFilesCount, systemFiles.Count), systemFiles),
            CreateReviewGroup(AndroidGlyph, StringKeys.CleanGroupAndroid, formatter.Format(StringKeys.CleanGroupAndroidCount, devices, android.Count - devices), android),
            CreateReviewGroup(DeveloperKitGlyph, StringKeys.CleanGroupDeveloperKits, formatter.FormatPlural(kits.Count, StringKeys.CleanGroupDeveloperKitsCountOne, StringKeys.CleanGroupDeveloperKitsCount, kits.Count), kits),
            CreateReviewGroup(BuildOutputGlyph, StringKeys.CleanGroupBuildOutput, formatter.FormatPlural(buildOutput.Count, StringKeys.CleanGroupBuildOutputReviewCountOne, StringKeys.CleanGroupBuildOutputReviewCount, buildOutput.Count), buildOutput),
            CreateReviewGroup(GameGlyph, StringKeys.CleanGroupGames, formatter.FormatPlural(games.Count, StringKeys.CleanGroupGamesCountOne, StringKeys.CleanGroupGamesCount, games.Count), games)
        ];

        // What is left belongs to no designed group, such as a component store DISM could not
        // size. It is listed only when there is some.
        if (findings.Count > 0)
            groups.Add(CreateReviewGroup(OtherGlyph, StringKeys.CleanGroupOther, formatter.FormatPlural(findings.Count, StringKeys.CleanGroupOtherCountOne, StringKeys.CleanGroupOtherCount, findings.Count), findings));

        return Order(groups);
    }

    public IReadOnlyList<FindingRowViewModel> BuildSkippedRows(CleanRun run)
    {
        Dictionary<string, CleanPlanItem> planned = new Dictionary<string, CleanPlanItem>(StringComparer.OrdinalIgnoreCase);

        foreach (CleanPlanItem item in run.Plan?.Items ?? [])
            planned.TryAdd(Trim(item.Path), item);

        return run.Skipped
            .Select(skip =>
            {
                long size = planned.TryGetValue(Trim(skip.Path), out CleanPlanItem? item) ? item.SizeOnDisk : 0;
                bool isBuildOutput = item != null && item.Kind == CleanItemKind.BuildOutputFolder;
                return new FindingRowViewModel(GetName(skip.Path, isBuildOutput), skip.Path, formatter.GetString(skipReasons[skip.Reason]), formatter.FormatItemSize(size), size, openFolder);
            })
            .OrderByDescending(row => row.SizeOnDisk)
            .ToList();
    }
    #endregion

    #region Private Methods
    private FindingRowViewModel CreateRow(CleanPlanItem item)
    {
        string reasonKey = item.Kind switch
        {
            CleanItemKind.BuildOutputFolder => StringKeys.CleanReasonBuildOutputItem,
            CleanItemKind.CacheEntry => StringKeys.CleanReasonCacheEntry,
            _ => StringKeys.CleanReasonTemporaryEntry
        };

        return new FindingRowViewModel(GetName(item.Path, item.Kind == CleanItemKind.BuildOutputFolder), item.Path, formatter.GetString(reasonKey), formatter.FormatItemSize(item.SizeOnDisk), item.SizeOnDisk, openFolder);
    }

    private FindingRowViewModel CreateRow(StorageFinding finding)
    {
        return new FindingRowViewModel(GetName(finding.Path, finding.Category == StorageCategory.BuildOutput), finding.Path, formatter.GetString(GetReasonKey(finding)), formatter.FormatItemSize(finding.SizeOnDisk), finding.SizeOnDisk, openFolder);
    }

    private CategoryGroupViewModel CreateReviewGroup(string glyph, string nameKey, string countText, List<StorageFinding> findings)
    {
        string caption = findings.Count == 0 ? formatter.GetString(StringKeys.CleanNoneFound) : countText;
        string showAllKey = findings.Any(finding => finding.Category != StorageCategory.BuildOutput) ? StringKeys.CleanShowAllItems : StringKeys.CleanShowAllFolders;
        return CreateGroup(glyph, nameKey, caption, showAllKey, findings.Select(CreateRow).ToList());
    }

    private CategoryGroupViewModel CreateGroup(string glyph, string nameKey, string countText, string showAllKey, List<FindingRowViewModel> rows)
    {
        List<FindingRowViewModel> ordered = rows.OrderByDescending(row => row.SizeOnDisk).ThenBy(row => row.Path, StringComparer.OrdinalIgnoreCase).ToList();
        long size = ordered.Sum(row => row.SizeOnDisk);
        return new CategoryGroupViewModel(glyph, formatter.GetString(nameKey), countText, formatter.FormatTotalSize(size), size, formatter.Format(showAllKey, ordered.Count), ordered);
    }
    #endregion

    #region Static Methods
    private static List<CategoryGroupViewModel> Order(List<CategoryGroupViewModel> groups)
    {
        List<CategoryGroupViewModel> ordered = groups.OrderByDescending(group => group.SizeOnDisk).ToList();

        if (ordered.Count > 0 && ordered[0].AllRows.Count > 0)
            ordered[0].IsExpanded = true;

        return ordered;
    }

    private static bool IsForReview(StorageFinding finding, HashSet<string> covered)
    {
        if (finding.Category == StorageCategory.ProtectedFolder || finding.Safety == StorageSafety.Protected)
            return false;

        if (IsComponentStoreItem(finding))
            return false;

        return finding.Safety == StorageSafety.Review || !covered.Contains(Trim(finding.Path));
    }

    private static bool IsComponentStoreItem(StorageFinding finding)
    {
        return finding.Category == StorageCategory.ComponentStore && finding.Safety == StorageSafety.Safe && finding.Action == StorageAction.Compact && finding.SizeOnDisk > 0;
    }

    /// <summary>
    /// Removes the findings of one category from the list and returns them.
    /// </summary>
    private static List<StorageFinding> Take(List<StorageFinding> findings, StorageCategory category)
    {
        List<StorageFinding> taken = findings.Where(finding => finding.Category == category).ToList();
        findings.RemoveAll(finding => finding.Category == category);
        return taken;
    }

    private static string GetReasonKey(StorageFinding finding)
    {
        if (string.Equals(finding.ExplanationKey, StorageExplanationKeys.VirtualDisk, StringComparison.Ordinal))
        {
            string? hypervisor = finding.Facts.GetValueOrDefault(HypervisorFact);

            if (string.Equals(hypervisor, HyperV, StringComparison.OrdinalIgnoreCase))
                return StringKeys.CleanReasonVirtualDiskHyperV;

            if (string.Equals(hypervisor, VMware, StringComparison.OrdinalIgnoreCase))
                return StringKeys.CleanReasonVirtualDiskVMware;

            return StringKeys.CleanReasonVirtualDisk;
        }

        return reviewReasons.GetValueOrDefault(finding.ExplanationKey, StringKeys.CleanReasonOther);
    }

    /// <summary>
    /// A build folder is named with its project folder, such as App.Tests\bin; anything
    /// else by its own name.
    /// </summary>
    private static string GetName(string path, bool isBuildOutput)
    {
        string trimmed = Trim(path);
        string name = Path.GetFileName(trimmed);

        if (string.IsNullOrEmpty(name))
            return path;

        if (!isBuildOutput)
            return name;

        string? project = Path.GetFileName(Path.GetDirectoryName(trimmed));
        return string.IsNullOrEmpty(project) ? name : Path.Join(project, name);
    }

    private static string Trim(string path)
    {
        return path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }
    #endregion
}
