using Bastion.Core.Interfaces;

namespace Bastion.Windows.Cleaning;

/// <summary>
/// Keeps the exclusion list in Bastion's data folder.
/// </summary>
public sealed class ExclusionStore : IExclusionStore
{
    #region Fields
    private readonly IAppDataFolder appData;
    #endregion

    public ExclusionStore(IAppDataFolder appData)
    {
        this.appData = appData;
    }

    #region Public Methods
    public IReadOnlyList<string> Load()
    {
        throw new NotImplementedException();
    }

    public bool Add(string path)
    {
        throw new NotImplementedException();
    }

    public bool Remove(string path)
    {
        throw new NotImplementedException();
    }
    #endregion
}
