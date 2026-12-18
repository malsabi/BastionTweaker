using Bastion.Core.Constants;
using Bastion.Core.Enums;
using Bastion.Core.Models;
using Bastion.Presentation.Constants;
using Bastion.Presentation.Enums;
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
    private const string InUseGlyph = "\uE72E";
    private const string ChangedGlyph = "\uE70F";
    private const string AccessDeniedGlyph = "\uE8D7";
    private const string RecentGlyph = "\uE823";
    private const string SkippedGlyph = "\uE946";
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
        [StorageExplanationKeys.BuildOutputGitTimedOut] = StringKeys.CleanReasonBuildOutputGitTimedOut,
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

    private static readonly Dictionary<CleanSkipReason, string> skipPhrases = new Dictionary<CleanSkipReason, string>
    {
        [CleanSkipReason.NotAllowed] = StringKeys.CleanSkippedBecauseNotAllowed,
        [CleanSkipReason.OutsideAllowedRoot] = StringKeys.CleanSkippedBecauseOutsideAllowedRoot,
        [CleanSkipReason.Protected] = StringKeys.CleanSkippedBecauseProtected,
        [CleanSkipReason.Excluded] = StringKeys.CleanSkippedBecauseExcluded,
        [CleanSkipReason.Missing] = StringKeys.CleanSkippedBecauseMissing,
        [CleanSkipReason.InUse] = StringKeys.CleanSkippedBecauseInUse,
        [CleanSkipReason.AccessDenied] = StringKeys.CleanSkippedBecauseAccessDenied,
        [CleanSkipReason.TooRecent] = StringKeys.CleanSkippedBecauseTooRecent,
        [CleanSkipReason.NoProjectFile] = StringKeys.CleanSkippedBecauseNoProjectFile,
        [CleanSkipReason.NoBuildEvidence] = StringKeys.CleanSkippedBecauseNoBuildEvidence,
        [CleanSkipReason.SpecialFile] = StringKeys.CleanSkippedBecauseSpecialFile,
        [CleanSkipReason.Changed] = StringKeys.CleanSkippedBecauseChanged,
        [CleanSkipReason.Failed] = StringKeys.CleanSkippedBecauseFailed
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
                StorageCategory.BuildOutput => CreateGroup(BuildOutputGlyph, StringKeys.CleanGroupBuildOutput, formatter.FormatPlural(rows.Count, StringKeys.CleanGroupBuildOutputCountOne, StringKeys.CleanGroupBuildOutputCount, DisplayFormatter.FormatNumber(rows.Count)), StringKeys.CleanShowAllFolders, rows),
                StorageCategory.NuGetCache => CreateGroup(NuGetGlyph, StringKeys.CleanGroupNuGetCache, formatter.FormatPlural(rows.Count, StringKeys.CleanGroupNuGetCacheCountOne, StringKeys.CleanGroupNuGetCacheCount, DisplayFormatter.FormatNumber(rows.Count)), StringKeys.CleanShowAllItems, rows),
                StorageCategory.WindowsTemporaryFiles => CreateGroup(TemporaryGlyph, StringKeys.CleanGroupWindowsTemp, formatter.FormatPlural(fileCount, StringKeys.CleanGroupWindowsTempCountOne, StringKeys.CleanGroupWindowsTempCount, DisplayFormatter.FormatNumber(fileCount)), StringKeys.CleanShowAllItems, rows),
                StorageCategory.OtherUsersTemporaryFiles => CreateGroup(TemporaryGlyph, StringKeys.CleanGroupOtherUsersTemp, formatter.FormatPlural(fileCount, StringKeys.CleanGroupOtherUsersTempCountOne, StringKeys.CleanGroupOtherUsersTempCount, DisplayFormatter.FormatNumber(fileCount)), StringKeys.CleanShowAllItems, rows),
                _ => CreateGroup(TemporaryGlyph, StringKeys.CleanGroupTemporaryFiles, formatter.FormatPlural(rows.Count, StringKeys.CleanGroupTemporaryFilesCountOne, StringKeys.CleanGroupTemporaryFilesCount, DisplayFormatter.FormatNumber(rows.Count)), StringKeys.CleanShowAllItems, rows)
            });
        }

        return Order(groups);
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
            CreateReviewGroup(VirtualMachineGlyph, StringKeys.CleanGroupVirtualMachines, formatter.FormatPlural(virtualMachines.Count, StringKeys.CleanGroupVirtualMachinesCountOne, StringKeys.CleanGroupVirtualMachinesCount, DisplayFormatter.FormatNumber(virtualMachines.Count)), virtualMachines),
            CreateReviewGroup(NuGetGlyph, StringKeys.CleanGroupNuGetPackages, formatter.GetString(StringKeys.CleanGroupNuGetPackagesCount), nuGet),
            CreateReviewGroup(SystemFileGlyph, StringKeys.CleanGroupSystemFiles, formatter.FormatPlural(systemFiles.Count, StringKeys.CleanGroupSystemFilesCountOne, StringKeys.CleanGroupSystemFilesCount, DisplayFormatter.FormatNumber(systemFiles.Count)), systemFiles),
            CreateReviewGroup(AndroidGlyph, StringKeys.CleanGroupAndroid, formatter.Format(StringKeys.CleanGroupAndroidCount, formatter.FormatPlural(devices, StringKeys.CleanAndroidDevicesOne, StringKeys.CleanAndroidDevices, DisplayFormatter.FormatNumber(devices)), formatter.FormatPlural(android.Count - devices, StringKeys.CleanAndroidSystemImagesOne, StringKeys.CleanAndroidSystemImages, DisplayFormatter.FormatNumber(android.Count - devices))), android),
            CreateReviewGroup(DeveloperKitGlyph, StringKeys.CleanGroupDeveloperKits, formatter.FormatPlural(kits.Count, StringKeys.CleanGroupDeveloperKitsCountOne, StringKeys.CleanGroupDeveloperKitsCount, DisplayFormatter.FormatNumber(kits.Count)), kits),
            CreateReviewGroup(BuildOutputGlyph, StringKeys.CleanGroupBuildOutput, formatter.FormatPlural(buildOutput.Count, StringKeys.CleanGroupBuildOutputReviewCountOne, StringKeys.CleanGroupBuildOutputReviewCount, DisplayFormatter.FormatNumber(buildOutput.Count)), buildOutput),
            CreateReviewGroup(GameGlyph, StringKeys.CleanGroupGames, formatter.FormatPlural(games.Count, StringKeys.CleanGroupGamesCountOne, StringKeys.CleanGroupGamesCount, DisplayFormatter.FormatNumber(games.Count)), games)
        ];

        // What is left belongs to no designed group, such as a component store DISM could not
        // size. It is listed only when there is some.
        if (findings.Count > 0)
            groups.Add(CreateReviewGroup(OtherGlyph, StringKeys.CleanGroupOther, formatter.FormatPlural(findings.Count, StringKeys.CleanGroupOtherCountOne, StringKeys.CleanGroupOtherCount, DisplayFormatter.FormatNumber(findings.Count)), findings));

        return Order(groups);
    }

    /// <summary>
    /// The items a clean left alone, one collapsed group per reason, largest first. A group
    /// shows 50 rows when opened and 50 more after "Show more".
    /// </summary>
    public IReadOnlyList<CategoryGroupViewModel> BuildSkippedGroups(CleanRun run)
    {
        return GroupSkipped(run)
            .Select(group =>
            {
                List<FindingRowViewModel> rows = group.Items
                    .Select(skip => new FindingRowViewModel(GetName(skip.Item.Path, skip.Kind == SkippedItemKind.Folder), skip.Item.Path, formatter.GetString(skipReasons[group.Reason]), formatter.FormatItemSize(skip.Size), skip.Size, openFolder))
                    .OrderByDescending(row => row.SizeOnDisk)
                    .ThenBy(row => row.Path, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                return CategoryGroupViewModel.CreatePaged(GetSkipGlyph(group.Reason), formatter.GetString(skipReasons[group.Reason]), FormatSkippedCount(group.Items.Count, group.Kind), formatter.FormatTotalSize(group.Size), group.Size, formatter.GetString(StringKeys.CleanShowMore), rows);
            })
            .ToList();
    }

    /// <summary>
    /// One sentence on what a clean left alone, such as "823 temporary files were in use and
    /// were left alone", or for several reasons "828 items were left alone: 823 temporary
    /// files were in use and 5 items had changed since the scan".
    /// </summary>
    public string BuildSkippedSentence(CleanRun run)
    {
        List<SkippedGroup> groups = GroupSkipped(run);

        if (groups.Count == 0)
            return formatter.GetString(StringKeys.CleanFinishedNoneSkipped);

        if (groups.Count == 1)
        {
            SkippedGroup only = groups[0];
            return formatter.FormatPlural(only.Items.Count, StringKeys.CleanFinishedSkippedOneReasonOne, StringKeys.CleanFinishedSkippedOneReason, FormatSkippedCount(only.Items.Count, only.Kind), FormatPhrase(only));
        }

        List<string> parts = groups.Select(group => formatter.Format(StringKeys.CleanSkippedPart, FormatSkippedCount(group.Items.Count, group.Kind), FormatPhrase(group))).ToList();
        string list = string.Join(formatter.GetString(StringKeys.CleanListSeparator), parts.Take(parts.Count - 1)) + formatter.GetString(StringKeys.CleanListLastSeparator) + parts[^1];
        int total = groups.Sum(group => group.Items.Count);
        SkippedItemKind kind = groups.All(group => group.Kind == groups[0].Kind) ? groups[0].Kind : SkippedItemKind.Item;
        return formatter.Format(StringKeys.CleanFinishedSkippedReasons, FormatSkippedCount(total, kind), list);
    }
    #endregion

    #region Private Methods
    private string FormatPhrase(SkippedGroup group)
    {
        string key = skipPhrases[group.Reason];
        return formatter.FormatPlural(group.Items.Count, key + DisplayFormatter.OneSuffix, key);
    }

    private string FormatSkippedCount(int count, SkippedItemKind kind)
    {
        string number = DisplayFormatter.FormatNumber(count);
        return kind switch
        {
            SkippedItemKind.TemporaryFile => formatter.FormatPlural(count, StringKeys.CleanSkippedCountTemporaryOne, StringKeys.CleanSkippedCountTemporary, number),
            SkippedItemKind.Folder => formatter.FormatPlural(count, StringKeys.CleanSkippedCountFoldersOne, StringKeys.CleanSkippedCountFolders, number),
            _ => formatter.FormatPlural(count, StringKeys.CleanSkippedCountItemsOne, StringKeys.CleanSkippedCountItems, number)
        };
    }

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
        return new CategoryGroupViewModel(glyph, formatter.GetString(nameKey), countText, formatter.FormatTotalSize(size), size, formatter.Format(showAllKey, DisplayFormatter.FormatNumber(ordered.Count)), ordered);
    }
    #endregion

    #region Static Methods
    /// <summary>
    /// Groups the skipped items by reason, with the size the plan measured for each, largest
    /// group first.
    /// </summary>
    private static List<SkippedGroup> GroupSkipped(CleanRun run)
    {
        Dictionary<string, CleanPlanItem> planned = new Dictionary<string, CleanPlanItem>(StringComparer.OrdinalIgnoreCase);

        foreach (CleanPlanItem item in run.Plan?.Items ?? [])
            planned.TryAdd(Trim(item.Path), item);

        return run.Skipped
            .Select(skip =>
            {
                CleanPlanItem? item = planned.GetValueOrDefault(Trim(skip.Path));
                return new SkippedEntry(skip, item?.SizeOnDisk ?? 0, KindOf(item));
            })
            .GroupBy(entry => entry.Item.Reason)
            .Select(group =>
            {
                List<SkippedEntry> items = group.ToList();
                SkippedItemKind kind = items.All(entry => entry.Kind == items[0].Kind) ? items[0].Kind : SkippedItemKind.Item;
                return new SkippedGroup(group.Key, items, items.Sum(entry => entry.Size), kind);
            })
            .OrderByDescending(group => group.Size)
            .ThenByDescending(group => group.Items.Count)
            .ToList();
    }

    private static SkippedItemKind KindOf(CleanPlanItem? item)
    {
        if (item == null)
            return SkippedItemKind.Item;

        if (item.Kind == CleanItemKind.BuildOutputFolder)
            return SkippedItemKind.Folder;

        return item.Category is StorageCategory.TemporaryFiles or StorageCategory.WindowsTemporaryFiles or StorageCategory.OtherUsersTemporaryFiles ? SkippedItemKind.TemporaryFile : SkippedItemKind.Item;
    }

    private static string GetSkipGlyph(CleanSkipReason reason)
    {
        return reason switch
        {
            CleanSkipReason.InUse => InUseGlyph,
            CleanSkipReason.Changed => ChangedGlyph,
            CleanSkipReason.AccessDenied => AccessDeniedGlyph,
            CleanSkipReason.TooRecent => RecentGlyph,
            _ => SkippedGlyph
        };
    }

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

    private sealed record SkippedEntry(CleanSkip Item, long Size, SkippedItemKind Kind);

    private sealed record SkippedGroup(CleanSkipReason Reason, List<SkippedEntry> Items, long Size, SkippedItemKind Kind);
}
