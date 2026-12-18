using Bastion.Core.Interfaces;
using Bastion.Tests.Fixtures;
using Bastion.Windows.Unlock;

namespace Bastion.Tests.Windows;

/// <summary>
/// The real holder finder, on a file this test holds open: only reading, nothing is closed
/// or ended.
/// </summary>
public sealed class HolderFinderWorkflowTests
{
    #region Public Methods
    [Fact]
    public async Task AFileThisProcessHoldsOpenIsFoundWithThisProcessAsItsHolderAsync()
    {
        using TemporaryFolder folder = new TemporaryFolder();
        string path = folder.WriteText("held.txt", "held");
        using FileStream held = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        IReadOnlyList<IHeldProcess> holders = await new WindowsHolderFinder().FindAsync(path, false, TestContext.Current.CancellationToken);

        try
        {
            IHeldProcess own = Assert.Single(holders, holder => holder.ProcessId == Environment.ProcessId);
            Assert.True(own.IsSameProcess());
            Assert.Equal(Environment.ProcessPath, own.ImagePath, StringComparer.OrdinalIgnoreCase);
        }
        finally
        {
            foreach (IHeldProcess holder in holders)
                holder.Dispose();
        }
    }
    #endregion
}
