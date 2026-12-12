using Bastion.Core.Constants;
using Bastion.Core.Enums;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;
using Bastion.Core.Services;

namespace Bastion.Windows.Storage.Detectors;

/// <summary>
/// Reports the temporary folder of every user profile and the Windows temporary folder.
/// Folders another account owns are often unreadable without administrator rights;
/// those become issues.
/// </summary>
public sealed class TemporaryFilesDetector : IStorageDetector
{
    #region Constants
    private const string TempFolderName = "Temp";
    private const string UserFact = "user";
    #endregion

    #region Fields
    private readonly FolderMeasurer measurer;
    #endregion

    #region Properties
    public StorageCategory Category
    {
        get
        {
            return StorageCategory.TemporaryFiles;
        }
    }
    #endregion

    public TemporaryFilesDetector(FolderMeasurer measurer)
    {
        this.measurer = measurer;
    }

    #region Public Methods
    public async Task<StorageDetectorResult> DetectAsync(StorageLocations locations, CancellationToken cancellationToken)
    {
        List<StorageFinding> findings = [];
        List<string> issues = [];
        HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (UserProfileLocation profile in locations.UserProfiles)
        {
            string tempPath = Path.Join(profile.LocalAppDataPath, TempFolderName);
            await AddFolderAsync(tempPath, StorageExplanationKeys.UserTemp, profile.UserName, seen, findings, issues, cancellationToken);
        }

        string windowsTempPath = Path.Join(locations.WindowsDirectory, TempFolderName);
        await AddFolderAsync(windowsTempPath, StorageExplanationKeys.WindowsTemp, null, seen, findings, issues, cancellationToken);

        return new StorageDetectorResult { Findings = findings, Issues = issues };
    }
    #endregion

    #region Private Methods
    private async Task AddFolderAsync(string folderPath, string explanationKey, string? userName, HashSet<string> seen, List<StorageFinding> findings, List<string> issues, CancellationToken cancellationToken)
    {
        if (!seen.Add(StoragePath.Normalize(folderPath)))
            return;

        FolderMeasurement measurement = await measurer.MeasureAsync(folderPath, cancellationToken);

        if (!measurement.Exists)
            return;

        if (measurement.Node == null)
        {
            issues.Add($"The temporary folder '{measurement.Path}' could not be read; run the scan elevated to include it.");
            return;
        }

        findings.Add(new StorageFinding
        {
            Category = Category,
            Path = measurement.Path,
            SizeOnDisk = measurement.Node.AllocatedSize,
            LogicalSize = measurement.Node.LogicalSize,
            Safety = StorageSafety.Safe,
            ExplanationKey = explanationKey,
            Action = StorageAction.Delete,
            LastUsed = measurement.Node.LastWriteTime,
            UnreadableFolderCount = measurement.UnreadableFolderCount,
            Facts = new StorageFacts().Add(UserFact, userName).Build()
        });
    }
    #endregion
}
