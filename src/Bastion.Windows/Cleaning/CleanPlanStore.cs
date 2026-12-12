using Bastion.Core.Interfaces;
using Bastion.Core.Models;

namespace Bastion.Windows.Cleaning;

/// <summary>
/// Keeps clean plans as JSON files in Bastion's data folder.
/// </summary>
public sealed class CleanPlanStore : ICleanPlanStore
{
    #region Fields
    private readonly IAppDataFolder appData;
    #endregion

    public CleanPlanStore(IAppDataFolder appData)
    {
        this.appData = appData;
    }

    #region Public Methods
    public void Save(CleanPlan plan)
    {
        throw new NotImplementedException();
    }

    public CleanPlan? Load(string id)
    {
        throw new NotImplementedException();
    }

    public CleanPlan? LoadLatest()
    {
        throw new NotImplementedException();
    }
    #endregion
}
