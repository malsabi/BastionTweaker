namespace Bastion.Core.Interfaces;

/// <summary>
/// The power settings tweaks may change. Only the hibernation file type exists.
/// </summary>
public interface IPowerSettings
{
    public bool IsHibernationEnabled();

    /// <summary>
    /// reduced or full; null when Windows does not say.
    /// </summary>
    public string? ReadHibernationFileType();

    public void SetHibernationFileType(string type);
}
