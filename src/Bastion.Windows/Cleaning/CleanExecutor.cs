using System.Globalization;
using System.Text;
using Bastion.Core.Enums;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;
using Bastion.Core.Services;

namespace Bastion.Windows.Cleaning;

/// <summary>
/// Applies a clean plan without trusting it.
///
/// Flow: refuse a plan older than ten minutes; work out again, from this machine and
/// this account, which roots a clean may touch; for each item, confirm it sits directly
/// in such a root and that the root still resolves where it did when the plan was made;
/// then hand it to the <see cref="HandleDeleter"/>, which checks each entry once more
/// through its handle as it deletes it, against the protected folders and every
/// exclusion: the plan's, the ones given now and the kept list as it is now. A plan file edited by hand can therefore name
/// nothing beyond what a fresh plan could.
/// </summary>
public sealed class CleanExecutor : ICleanExecutor
{
    #region Constants
    private const string HttpCacheName = "http-cache";
    #endregion

    #region Static Fields
    private static readonly string[] buildOutputNames = ["bin", "obj"];
    private static readonly CompositeFormat tooOldFormat = CompositeFormat.Parse("The plan was made {0:0.0} minutes ago; a plan older than {1} minutes is refused. Make a new plan with \"clean storage --plan\".");
    #endregion

    #region Fields
    private readonly IStorageLocationsProvider locationsProvider;
    private readonly INuGetLocator nuGetLocator;
    private readonly TimeProvider timeProvider;
    private readonly ExclusionResolver exclusionResolver;
    #endregion

    public CleanExecutor(IStorageLocationsProvider locationsProvider, INuGetLocator nuGetLocator, TimeProvider timeProvider, ExclusionResolver exclusionResolver)
    {
        this.exclusionResolver = exclusionResolver;
        this.locationsProvider = locationsProvider;
        this.nuGetLocator = nuGetLocator;
        this.timeProvider = timeProvider;
    }

    #region Public Methods
    public async Task<CleanRun> ApplyAsync(CleanPlan plan, IReadOnlyList<string> exclusions, CancellationToken cancellationToken)
    {
        DateTimeOffset startedAt = timeProvider.GetUtcNow();

        if (!CleanRules.IsPlanFresh(plan, startedAt))
        {
            string message = string.Format(CultureInfo.InvariantCulture, tooOldFormat, (startedAt - plan.CreatedAt).TotalMinutes, CleanRules.PlanLifetime.TotalMinutes);
            return CreateRun(plan, CleanOutcome.Refused, startedAt, startedAt, [], [], message);
        }

        AllowedRoots roots = await GetAllowedRootsAsync(plan, cancellationToken);
        ExclusionList allExclusions = await exclusionResolver.ResolveAsync(plan.Exclusions.Concat(exclusions), cancellationToken);
        HandleDeleter deleter = new HandleDeleter(roots.ProtectedFolders, allExclusions);
        List<CleanDeletion> deleted = [];
        List<CleanSkip> skipped = [];

        foreach (CleanPlanItem item in InDeletionOrder(plan.Items))
        {
            cancellationToken.ThrowIfCancellationRequested();

            string? refusal = CheckAllowed(item, roots);

            if (refusal != null)
            {
                skipped.Add(new CleanSkip { Path = item.Path, Reason = CleanSkipReason.NotAllowed, Detail = refusal });
                continue;
            }

            string? resolvedRoot = FinalPath.TryResolve(item.AllowedRoot);

            if (resolvedRoot == null)
            {
                skipped.Add(new CleanSkip { Path = item.Path, Reason = CleanSkipReason.Missing, Detail = $"The allowed root '{item.AllowedRoot}' no longer exists." });
                continue;
            }

            if (!string.Equals(resolvedRoot, item.ResolvedAllowedRoot, StringComparison.OrdinalIgnoreCase))
            {
                skipped.Add(new CleanSkip { Path = item.Path, Reason = CleanSkipReason.OutsideAllowedRoot, Detail = $"The allowed root now resolves to '{resolvedRoot}' instead of '{item.ResolvedAllowedRoot}'." });
                continue;
            }

            DeleteTarget target = new DeleteTarget
            {
                Path = item.Path,
                ResolvedRoot = resolvedRoot,
                AgeReference = item.Kind == CleanItemKind.TemporaryEntry ? startedAt : null,
                IsBuildOutput = item.Kind == CleanItemKind.BuildOutputFolder
            };

            CleanDeletion deletion = deleter.Delete(target, item.Kind, skipped);

            if (deletion.FileCount + deletion.FolderCount + deletion.LinkCount > 0)
                deleted.Add(deletion);
        }

        return CreateRun(plan, CleanOutcome.Completed, startedAt, timeProvider.GetUtcNow(), deleted, skipped, null);
    }
    #endregion

    #region Private Methods
    private async Task<AllowedRoots> GetAllowedRootsAsync(CleanPlan plan, CancellationToken cancellationToken)
    {
        StorageLocations locations = locationsProvider.GetLocations(new StorageScanRequest { BuildRoots = plan.BuildRoots });
        IReadOnlyList<NuGetCacheLocation> cacheLocations = await nuGetLocator.GetLocationsAsync(cancellationToken);
        List<string> httpCaches = cacheLocations.Where(location => string.Equals(location.Name, HttpCacheName, StringComparison.OrdinalIgnoreCase)).Select(location => StoragePath.Normalize(location.Path)).ToList();

        return new AllowedRoots(CleanRules.GetCurrentUserTempFolder(locations), httpCaches, locations.BuildRoots, new ProtectedStoragePolicy(locations).Folders);
    }
    #endregion

    #region Static Methods
    /// <summary>
    /// Returns why the item may not be deleted, or null when it may.
    /// </summary>
    private static string? CheckAllowed(CleanPlanItem item, AllowedRoots roots)
    {
        string root = StoragePath.Normalize(item.AllowedRoot);
        string path = StoragePath.Normalize(item.Path);

        if (!string.Equals(Path.GetDirectoryName(path), root, StringComparison.OrdinalIgnoreCase))
            return "The item is not directly inside its allowed root.";

        switch (item.Kind)
        {
            case CleanItemKind.TemporaryEntry:
                if (item.Category == StorageCategory.TemporaryFiles && roots.CurrentUserTemp != null && string.Equals(root, roots.CurrentUserTemp, StringComparison.OrdinalIgnoreCase))
                    return null;

                return "Only entries of the current user's temporary folder may be deleted.";

            case CleanItemKind.CacheEntry:
                if (item.Category == StorageCategory.NuGetCache && roots.HttpCaches.Contains(root, StringComparer.OrdinalIgnoreCase))
                    return null;

                return "Only entries of the NuGet HTTP cache may be deleted.";

            case CleanItemKind.BuildOutputFolder:
                bool isOutputFolder = buildOutputNames.Contains(Path.GetFileName(path), StringComparer.OrdinalIgnoreCase);
                bool isUnderBuildRoot = roots.BuildRoots.Any(buildRoot => StoragePath.IsSameOrInside(root, buildRoot));

                if (item.Category == StorageCategory.BuildOutput && isOutputFolder && isUnderBuildRoot)
                    return null;

                return "Only bin and obj folders of projects under the build roots may be deleted.";

            default:
                return "Unknown item kind.";
        }
    }

    /// <summary>
    /// Puts obj folders after every other item, so a bin folder is judged while the obj
    /// folder that proves it is still there, whatever order the plan file lists them in.
    /// </summary>
    private static IEnumerable<CleanPlanItem> InDeletionOrder(IReadOnlyList<CleanPlanItem> items)
    {
        return items.OrderBy(item => item.Kind == CleanItemKind.BuildOutputFolder && string.Equals(Path.GetFileName(Path.TrimEndingDirectorySeparator(item.Path)), "obj", StringComparison.OrdinalIgnoreCase));
    }

    private static CleanRun CreateRun(CleanPlan plan, CleanOutcome outcome, DateTimeOffset startedAt, DateTimeOffset finishedAt, List<CleanDeletion> deleted, List<CleanSkip> skipped, string? message)
    {
        return new CleanRun
        {
            Id = Guid.NewGuid().ToString("N"),
            Mode = CleanMode.Apply,
            Outcome = outcome,
            StartedAt = startedAt,
            FinishedAt = finishedAt,
            PlanId = plan.Id,
            Plan = plan,
            Deleted = deleted,
            Skipped = skipped,
            BytesFreed = deleted.Sum(deletion => deletion.BytesFreed),
            Message = message
        };
    }
    #endregion

    private sealed record AllowedRoots(string? CurrentUserTemp, IReadOnlyList<string> HttpCaches, IReadOnlyList<string> BuildRoots, IReadOnlyList<ProtectedFolder> ProtectedFolders);
}
