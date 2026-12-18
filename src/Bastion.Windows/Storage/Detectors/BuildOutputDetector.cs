using Bastion.Core.Constants;
using Bastion.Core.Enums;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;
using Bastion.Core.Services;

namespace Bastion.Windows.Storage.Detectors;

/// <summary>
/// Searches the build roots for project files and reports the bin and obj folders that
/// sit beside them. The search does not enter bin, obj, .git, .vs or node_modules, and
/// a bin or obj folder that is a link is never reported.
///
/// A folder is safe only with evidence that a build made it (see
/// <see cref="BuildOutputEvidence"/>) and when git tracks no file in it. Without evidence,
/// with a tracked file, or when git cannot answer, it is reported for review, with its own
/// reason when git took too long. Outside a repository, or without git, the evidence alone
/// decides. Git is asked about every verified folder at once, so it runs once for each
/// repository.
/// </summary>
public sealed class BuildOutputDetector : IStorageDetector
{
    #region Constants
    private const string ProjectFact = "project";
    private const string TrackedFileFact = "trackedFile";
    private const string GitDetailFact = "gitDetail";
    #endregion

    #region Static Fields
    private static readonly string[] outputFolderNames = ["bin", "obj"];
    private static readonly string[] skippedFolderNames = ["bin", "obj", ".git", ".vs", "node_modules"];
    private static readonly string[] projectExtensions = [".csproj", ".fsproj", ".vbproj", ".vcxproj", ".wapproj", ".sqlproj"];
    #endregion

    #region Fields
    private readonly IDiskMap diskMap;
    private readonly FolderMeasurer measurer;
    private readonly IGitRepository gitRepository;
    #endregion

    #region Properties
    public StorageCategory Category
    {
        get
        {
            return StorageCategory.BuildOutput;
        }
    }
    #endregion

    public BuildOutputDetector(IDiskMap diskMap, FolderMeasurer measurer, IGitRepository gitRepository)
    {
        this.diskMap = diskMap;
        this.measurer = measurer;
        this.gitRepository = gitRepository;
    }

    #region Public Methods
    public async Task<StorageDetectorResult> DetectAsync(StorageLocations locations, CancellationToken cancellationToken)
    {
        DiskMapOptions searchOptions = new DiskMapOptions { ExcludedFolderNames = skippedFolderNames, FileFilter = IsProjectFile };
        Dictionary<string, string> projectFolders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (string root in locations.BuildRoots.Where(Directory.Exists))
        {
            DiskMapResult search = await diskMap.MapAsync(root, searchOptions, null, cancellationToken);

            foreach (DiskMapFile projectFile in search.MatchedFiles)
            {
                string? folder = Path.GetDirectoryName(projectFile.Path);

                if (folder != null)
                    projectFolders.TryAdd(StoragePath.Normalize(folder), Path.GetFileName(projectFile.Path));
            }
        }

        List<Candidate> candidates = [];

        foreach (KeyValuePair<string, string> projectFolder in projectFolders.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
        {
            foreach (string outputFolderName in outputFolderNames)
            {
                FolderMeasurement measurement = await measurer.MeasureAsync(Path.Join(projectFolder.Key, outputFolderName), cancellationToken);

                if (measurement.Node != null)
                    candidates.Add(new Candidate(measurement, measurement.Node, projectFolder.Value));
            }
        }

        List<Candidate> verified = candidates.Where(candidate => BuildOutputEvidence.IsVerified(candidate.Measurement.Path)).ToList();
        IReadOnlyList<GitTrackingResult> tracking = await gitRepository.GetTrackingAsync(verified.Select(candidate => candidate.Measurement.Path).ToList(), cancellationToken);
        Dictionary<string, GitTrackingResult> trackingByPath = new Dictionary<string, GitTrackingResult>(StringComparer.OrdinalIgnoreCase);

        for (int index = 0; index < verified.Count; index++)
        {
            trackingByPath[verified[index].Measurement.Path] = tracking[index];
        }

        List<StorageFinding> findings = candidates.Select(candidate => CreateFinding(candidate, trackingByPath.GetValueOrDefault(candidate.Measurement.Path))).ToList();
        return new StorageDetectorResult { Findings = findings };
    }
    #endregion

    #region Private Methods
    /// <summary>
    /// Decides a folder from its evidence and git's answer; a folder without evidence has
    /// no answer because git was not asked.
    /// </summary>
    private StorageFinding CreateFinding(Candidate candidate, GitTrackingResult? tracking)
    {
        StorageFacts facts = new StorageFacts().Add(ProjectFact, candidate.ProjectFileName);

        if (tracking == null)
            return CreateFinding(candidate, StorageSafety.Review, StorageExplanationKeys.BuildOutputUnverified, facts);

        if (tracking.State == GitTracking.Tracked)
            return CreateFinding(candidate, StorageSafety.Review, StorageExplanationKeys.BuildOutputTracked, facts.Add(TrackedFileFact, tracking.TrackedFile));

        if (tracking.State == GitTracking.Failed)
            return CreateFinding(candidate, StorageSafety.Review, StorageExplanationKeys.BuildOutputUnchecked, facts.Add(GitDetailFact, tracking.Detail));

        if (tracking.State == GitTracking.TimedOut)
            return CreateFinding(candidate, StorageSafety.Review, StorageExplanationKeys.BuildOutputGitTimedOut, facts.Add(GitDetailFact, tracking.Detail));

        return CreateFinding(candidate, StorageSafety.Safe, StorageExplanationKeys.BuildOutput, facts);
    }

    private StorageFinding CreateFinding(Candidate candidate, StorageSafety safety, string explanationKey, StorageFacts facts)
    {
        return new StorageFinding
        {
            Category = Category,
            Path = candidate.Measurement.Path,
            SizeOnDisk = candidate.Node.AllocatedSize,
            LogicalSize = candidate.Node.LogicalSize,
            Safety = safety,
            ExplanationKey = explanationKey,
            Action = StorageAction.Delete,
            LastUsed = candidate.Node.LastWriteTime,
            UnreadableFolderCount = candidate.Measurement.UnreadableFolderCount,
            Facts = facts.Build()
        };
    }
    #endregion

    #region Static Methods
    private static bool IsProjectFile(string fileName)
    {
        return projectExtensions.Any(extension => fileName.EndsWith(extension, StringComparison.OrdinalIgnoreCase));
    }
    #endregion

    private readonly record struct Candidate(FolderMeasurement Measurement, DiskMapNode Node, string ProjectFileName);
}
