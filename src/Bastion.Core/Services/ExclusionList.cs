namespace Bastion.Core.Services;

/// <summary>
/// Paths the user excluded from scanning and cleaning.
/// </summary>
public sealed class ExclusionList
{
    #region Properties
    public IReadOnlyList<string> Paths { get; } = [];
    #endregion

    public ExclusionList(IEnumerable<string?> paths)
    {
    }

    #region Public Methods
    public string? FindExcluding(string path)
    {
        throw new NotImplementedException();
    }

    public bool IsExcluded(string path)
    {
        throw new NotImplementedException();
    }

    public bool Overlaps(string path)
    {
        throw new NotImplementedException();
    }
    #endregion
}
