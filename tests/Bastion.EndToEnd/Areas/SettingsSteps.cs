using Bastion.EndToEnd.Running;

namespace Bastion.EndToEnd.Areas;

public static class SettingsSteps
{
    #region Constants
    public const string Area = "Settings";
    #endregion

    #region Static Methods
    public static IReadOnlyList<E2EStep> CreateBeforeLockedFiles()
    {
        return [];
    }

    public static IReadOnlyList<E2EStep> CreateUninstall()
    {
        return [];
    }
    #endregion
}
