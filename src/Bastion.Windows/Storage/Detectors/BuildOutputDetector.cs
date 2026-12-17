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
/// <see cref="BuildOutputEvidence"/>); without it, it is reported for review.
/// </summary>
public sealed class BuildOutputDetector : IStorageDetector
{
    #region Constants
    private const string ProjectFact = "project";
    #endregion

    #region Static Fields
    private static readonly string[] outputFolderNames = ["bin", "obj"];
    private static readonly string[] skippedFolderNames = ["bin", "obj", ".git", ".vs", "node_modules"];
    private static readonly string[] projectExtensions = [".csproj", ".fsproj", ".vbproj", ".vcxproj", ".wapproj", ".sqlproj"];
    #endregion

    #region Fields
    private readonly IDiskMap diskMap;
    private readonly FolderMeasurer measurer;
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

    public BuildOutputDetector(IDiskMap diskMap, FolderMeasurer measurer)
    {
        this.diskMap = diskMap;
        this.measurer = measurer;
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

        List<StorageFinding> findings = [];

        foreach (KeyValuePair<string, string> projectFolder in projectFolders.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
        {
            foreach (string outputFolderName in outputFolderNames)
            {
                FolderMeasurement measurement = await measurer.MeasureAsync(Path.Join(projectFolder.Key, outputFolderName), cancellationToken);

                if (measurement.Node != null)
                    findings.Add(CreateFinding(measurement, measurement.Node, projectFolder.Value));
            }
        }

        return new StorageDetectorResult { Findings = findings };
    }
    #endregion

    #region Private Methods
    private StorageFinding CreateFinding(FolderMeasurement measurement, DiskMapNode node, string projectFileName)
    {
        bool isVerified = BuildOutputEvidence.IsVerified(measurement.Path);

        return new StorageFinding
        {
            Category = Category,
            Path = measurement.Path,
            SizeOnDisk = node.AllocatedSize,
            LogicalSize = node.LogicalSize,
            Safety = isVerified ? StorageSafety.Safe : StorageSafety.Review,
            ExplanationKey = isVerified ? StorageExplanationKeys.BuildOutput : StorageExplanationKeys.BuildOutputUnverified,
            Action = StorageAction.Delete,
            LastUsed = node.LastWriteTime,
            UnreadableFolderCount = measurement.UnreadableFolderCount,
            Facts = new StorageFacts().Add(ProjectFact, projectFileName).Build()
        };
    }
    #endregion

    #region Static Methods
    private static bool IsProjectFile(string fileName)
    {
        return projectExtensions.Any(extension => fileName.EndsWith(extension, StringComparison.OrdinalIgnoreCase));
    }
    #endregion
}
