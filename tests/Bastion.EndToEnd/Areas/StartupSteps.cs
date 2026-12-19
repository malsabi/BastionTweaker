using Bastion.EndToEnd.Running;

namespace Bastion.EndToEnd.Areas;

public static class StartupSteps
{
    #region Constants
    public const string Area = "Startup";
    #endregion

    #region Static Methods
    public static IReadOnlyList<E2EStep> Create()
    {
        return [];
    }
    #endregion
}
