using Bastion.Core.Interfaces;

namespace Bastion.Core.Models;

/// <summary>
/// What Bastion found for a chosen path: where it really leads, whether it is refused and
/// what is holding it. The holders keep their processes open until the inspection is
/// disposed, so an action reaches the process that was listed and no other.
/// </summary>
public sealed class UnlockInspection : IDisposable
{
    #region Properties
    public required string Path { get; init; }

    public required string FinalPath { get; init; }

    public bool IsFolder { get; init; }

    public UnlockRefusal? Refusal { get; init; }

    public IReadOnlyList<IHeldProcess> Holders { get; init; } = [];
    #endregion

    #region Public Methods
    public void Dispose()
    {
        foreach (IHeldProcess holder in Holders)
            holder.Dispose();
    }
    #endregion
}
