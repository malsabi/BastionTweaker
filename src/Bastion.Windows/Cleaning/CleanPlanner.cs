using Bastion.Core.Constants;
using Bastion.Core.Enums;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;
using Bastion.Core.Services;
using Bastion.Windows.Storage;

namespace Bastion.Windows.Cleaning;

/// <summary>
/// Builds clean plans from the safe storage findings. Planning only reads.
///
/// Flow: scan with the build output, NuGet and temporary files detectors (so the
/// protected-folder policy applies exactly as in "scan storage"), keep the safe findings
/// a clean may touch, then expand each into the items that would be deleted:
/// - build output: the bin or obj folder itself, allowed inside its project folder;
/// - the NuGet HTTP cache: each entry at the top of the cache;
/// - the current user's temporary folder: each top-level entry holding something
///   neither created nor written in the last 24 hours, counting only those files.
/// Every other finding, including other accounts' temporary folders and Windows\Temp,
/// is left out, and so is any item that is, lies inside or holds an excluded path.
/// </summary>
public sealed class CleanPlanner : ICleanPlanner
{
    #region Constants
    private const int ListingBufferSize = 64 * 1024;
    #endregion

    #region Static Fields
    private static readonly StorageCategory[] cleanableCategories = [StorageCategory.BuildOutput, StorageCategory.NuGetCache, StorageCategory.TemporaryFiles];
    #endregion

    #region Fields
    private readonly StorageScanner scanner;
    private readonly IStorageLocationsProvider locationsProvider;
    private readonly IDiskMap diskMap;
    private readonly TimeProvider timeProvider;
    #endregion

    public CleanPlanner(IEnumerable<IStorageDetector> detectors, IStorageLocationsProvider locationsProvider, IElevationService elevationService, IDiskMap diskMap, TimeProvider timeProvider)
    {
        scanner = new StorageScanner(detectors.Where(detector => cleanableCategories.Contains(detector.Category)), locationsProvider, elevationService);
        this.locationsProvider = locationsProvider;
        this.diskMap = diskMap;
        this.timeProvider = timeProvider;
    }

    #region Public Methods
    public async Task<CleanPlan> CreatePlanAsync(StorageScanRequest request, CancellationToken cancellationToken)
    {
        StorageScanReport report = await scanner.ScanAsync(request, null, cancellationToken);
        return await CreatePlanAsync(report, request, cancellationToken);
    }

    public async Task<CleanPlan> CreatePlanAsync(StorageScanReport report, StorageScanRequest request, CancellationToken cancellationToken)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        StorageLocations locations = locationsProvider.GetLocations(request);
        string? currentUserTemp = CleanRules.GetCurrentUserTempFolder(locations);
        List<CleanPlanItem> items = [];

        foreach (StorageFinding finding in report.Findings.Where(IsCleanable))
        {
            if (finding.Category == StorageCategory.BuildOutput)
            {
                CleanPlanItem? item = await CreateBuildOutputItemAsync(finding, cancellationToken);

                if (item != null)
                    items.Add(item);
            }
            else if (finding.Category == StorageCategory.NuGetCache && string.Equals(finding.ExplanationKey, StorageExplanationKeys.NuGetHttpCache, StringComparison.Ordinal))
            {
                items.AddRange(await ExpandAsync(finding, CleanItemKind.CacheEntry, null, cancellationToken));
            }
            else if (IsCurrentUserTemp(finding, currentUserTemp))
            {
                items.AddRange(await ExpandAsync(finding, CleanItemKind.TemporaryEntry, now, cancellationToken));
            }
        }

        ExclusionList exclusions = new ExclusionList(request.Exclusions);
        List<CleanPlanItem> ordered = items.Where(item => !exclusions.Overlaps(item.Path)).OrderBy(item => item.Path, StringComparer.OrdinalIgnoreCase).ToList();

        return new CleanPlan
        {
            Id = Guid.NewGuid().ToString("N"),
            CreatedAt = now,
            BuildRoots = locations.BuildRoots,
            Exclusions = exclusions.Paths,
            Items = ordered,
            TotalSizeOnDisk = ordered.Sum(item => item.SizeOnDisk),
            TotalFileCount = ordered.Sum(item => item.FileCount)
        };
    }
    #endregion

    #region Private Methods
    private async Task<CleanPlanItem?> CreateBuildOutputItemAsync(StorageFinding finding, CancellationToken cancellationToken)
    {
        string? projectFolder = Path.GetDirectoryName(finding.Path);

        string? resolvedProjectFolder = projectFolder != null ? FinalPath.TryResolve(projectFolder) : null;

        if (projectFolder == null || resolvedProjectFolder == null)
            return null;

        DiskMapResult map = await diskMap.MapAsync(finding.Path, new DiskMapOptions { MaxDepth = 0 }, null, cancellationToken);

        return new CleanPlanItem
        {
            Kind = CleanItemKind.BuildOutputFolder,
            Category = finding.Category,
            Path = finding.Path,
            AllowedRoot = projectFolder,
            ResolvedAllowedRoot = resolvedProjectFolder,
            IsFolder = true,
            SizeOnDisk = map.Root.AllocatedSize,
            FileCount = map.Root.FileCount
        };
    }

    /// <summary>
    /// Turns a folder into one item per top-level entry. When <paramref name="now"/> is
    /// given, only files old enough to delete are counted, and an entry with none is left
    /// out; a folder with no files at all counts by its own age.
    /// </summary>
    private async Task<List<CleanPlanItem>> ExpandAsync(StorageFinding finding, CleanItemKind kind, DateTimeOffset? now, CancellationToken cancellationToken)
    {
        string root = finding.Path;
        List<NativeDirectoryEntry> entries = [];

        string? resolvedRoot = FinalPath.TryResolve(root);

        if (resolvedRoot == null || NativeDirectoryReader.ReadEntries(root, entries, new byte[ListingBufferSize]) != 0)
            return [];

        DiskMapResult map = await diskMap.MapAsync(root, new DiskMapOptions { MaxDepth = 0, FileFilter = AcceptEveryFile }, null, cancellationToken);
        Dictionary<string, EntryTotals> totals = SumByTopLevelEntry(root, map.MatchedFiles, now);
        List<CleanPlanItem> items = [];

        foreach (NativeDirectoryEntry entry in entries)
        {
            bool isLink = entry.IsReparsePoint && DiskMapWalk.IsNameSurrogate(entry.ReparseTag);

            // Other reparse points, such as cloud placeholders, are not deleted.
            if (entry.IsReparsePoint && !isLink)
                continue;

            bool entryIsOld = now == null || CleanRules.IsOldEnough(ToTime(entry.CreationFileTime), ToTime(entry.LastWriteFileTime), now.Value);
            long sizeOnDisk;
            long fileCount;

            if (isLink)
            {
                if (!entryIsOld)
                    continue;

                sizeOnDisk = 0;
                fileCount = 0;
            }
            else if (entry.IsDirectory)
            {
                EntryTotals entryTotals = totals.GetValueOrDefault(entry.Name);

                if (entryTotals.EligibleCount == 0 && (entryTotals.TotalCount > 0 || !entryIsOld))
                    continue;

                sizeOnDisk = entryTotals.EligibleSize;
                fileCount = entryTotals.EligibleCount;
            }
            else
            {
                if (!entryIsOld)
                    continue;

                sizeOnDisk = entry.AllocatedSize;
                fileCount = 1;
            }

            items.Add(new CleanPlanItem
            {
                Kind = kind,
                Category = finding.Category,
                Path = Path.Join(root, entry.Name),
                AllowedRoot = root,
                ResolvedAllowedRoot = resolvedRoot,
                IsFolder = entry.IsDirectory,
                IsLink = isLink,
                SizeOnDisk = sizeOnDisk,
                FileCount = fileCount
            });
        }

        return items;
    }
    #endregion

    #region Static Methods
    private static bool IsCleanable(StorageFinding finding)
    {
        return finding.Safety == StorageSafety.Safe && finding.Action == StorageAction.Delete;
    }

    private static bool IsCurrentUserTemp(StorageFinding finding, string? currentUserTemp)
    {
        if (finding.Category != StorageCategory.TemporaryFiles || currentUserTemp == null)
            return false;

        if (!string.Equals(finding.ExplanationKey, StorageExplanationKeys.UserTemp, StringComparison.Ordinal))
            return false;

        return string.Equals(StoragePath.Normalize(finding.Path), currentUserTemp, StringComparison.OrdinalIgnoreCase);
    }

    private static bool AcceptEveryFile(string fileName)
    {
        return true;
    }

    private static DateTimeOffset ToTime(long fileTime)
    {
        return DiskMapAccumulator.ToDateTimeOffset(fileTime) ?? DateTimeOffset.MinValue;
    }

    /// <summary>
    /// Adds up the files below each top-level folder of the root, keyed by folder name.
    /// </summary>
    private static Dictionary<string, EntryTotals> SumByTopLevelEntry(string root, IReadOnlyList<DiskMapFile> files, DateTimeOffset? now)
    {
        Dictionary<string, EntryTotals> totals = new Dictionary<string, EntryTotals>(StringComparer.OrdinalIgnoreCase);

        foreach (DiskMapFile file in files)
        {
            string relativePath = Path.GetRelativePath(root, file.Path);
            int separator = relativePath.IndexOf(Path.DirectorySeparatorChar, StringComparison.Ordinal);

            // Files directly in the root are items of their own.
            if (separator < 0)
                continue;

            string name = relativePath[..separator];
            bool eligible = now == null || CleanRules.IsOldEnough(file.CreationTime, file.LastWriteTime, now.Value);
            EntryTotals current = totals.GetValueOrDefault(name);
            totals[name] = new EntryTotals(current.TotalCount + 1, current.EligibleCount + (eligible ? 1 : 0), current.EligibleSize + (eligible ? file.AllocatedSize : 0));
        }

        return totals;
    }
    #endregion

    private readonly record struct EntryTotals(long TotalCount, long EligibleCount, long EligibleSize);
}
