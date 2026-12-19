using Bastion.EndToEnd.Areas;

namespace Bastion.EndToEnd.Running;

/// <summary>
/// Every step of the end-to-end suite, in the order they run. Areas come in the order a
/// person would meet them; History comes after the pages whose changes it lists, and
/// uninstalling Bastion comes last. With --only, the run keeps the listed areas plus the
/// opening safety checks.
/// </summary>
public static class Suite
{
    #region Static Methods
    public static IReadOnlyList<E2EStep> Create(IReadOnlySet<string> areas)
    {
        List<E2EStep> steps = [];
        steps.AddRange(RunSteps.Create());
        steps.AddRange(SampleDataSteps.Create());
        steps.AddRange(HomeSteps.Create());
        steps.AddRange(CleanSteps.Create());
        steps.AddRange(StartupSteps.Create());
        steps.AddRange(ServiceSteps.Create());
        steps.AddRange(AppSteps.Create());
        steps.AddRange(TweakSteps.Create());
        steps.AddRange(SettingsSteps.CreateBeforeLockedFiles());
        steps.AddRange(LockedFileSteps.Create());
        steps.AddRange(HistorySteps.Create());
        steps.AddRange(SettingsSteps.CreateUninstall());

        if (areas.Count == 0)
            return steps;

        return steps.Where(step => string.Equals(step.Area, RunSteps.Area, StringComparison.Ordinal) || areas.Contains(step.Area)).ToList();
    }
    #endregion
}
