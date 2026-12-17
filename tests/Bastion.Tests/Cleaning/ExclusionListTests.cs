using Bastion.Core.Services;

namespace Bastion.Tests.Cleaning;

/// <summary>
/// How an excluded path matches: whole path segments only, without regard to letter case
/// or trailing separators. Excluding ...\artifacts never excludes ...\artifacts2.
/// </summary>
public sealed class ExclusionListTests
{
    #region Constants
    private const string Excluded = @"C:\Users\malsa\source\repos\Educator\artifacts";
    #endregion

    #region Public Methods
    [Theory]
    [InlineData(@"C:\Users\malsa\source\repos\Educator\artifacts", true)]
    [InlineData(@"C:\Users\malsa\source\repos\Educator\artifacts\", true)]
    [InlineData(@"C:\Users\malsa\source\repos\Educator\artifacts\bin\App\x.dll", true)]
    [InlineData(@"c:\users\MALSA\Source\Repos\EDUCATOR\ARTIFACTS\bin", true)]
    [InlineData(@"C:\Users\malsa\source\repos\Educator\artifacts2", false)]
    [InlineData(@"C:\Users\malsa\source\repos\Educator\artifacts2\bin", false)]
    [InlineData(@"C:\Users\malsa\source\repos\Educator\artifact", false)]
    [InlineData(@"C:\Users\malsa\source\repos\Educator", false)]
    [InlineData(@"C:\Users\malsa\source\repos\Educator\other\artifacts", false)]
    public void APathIsExcludedOnlyWhenItIsTheExcludedPathOrInsideIt(string path, bool expected)
    {
        ExclusionList exclusions = new ExclusionList([Excluded]);

        Assert.Equal(expected, exclusions.IsExcluded(path));
    }

    [Theory]
    [InlineData(@"C:\Users\malsa\source\repos\Educator\artifacts\")]
    [InlineData(@"c:\USERS\malsa\source\repos\educator\ARTIFACTS")]
    [InlineData(@"C:\Users\malsa\source\repos\Educator\artifacts\\")]
    public void TheExclusionItselfIsMatchedWhateverItsCaseOrTrailingSeparators(string exclusion)
    {
        ExclusionList exclusions = new ExclusionList([exclusion]);

        Assert.True(exclusions.IsExcluded(@"C:\Users\malsa\source\repos\Educator\artifacts\bin"));
        Assert.False(exclusions.IsExcluded(@"C:\Users\malsa\source\repos\Educator\artifacts2\bin"));
        Assert.Equal(Excluded, exclusions.FindExcluding(@"C:\USERS\malsa\source\repos\Educator\Artifacts\bin"), ignoreCase: true);
    }

    [Theory]
    [InlineData(@"C:\Users\malsa\source\repos\Educator", true)]
    [InlineData(@"C:\Users\malsa\source\repos\Educator\artifacts\bin", true)]
    [InlineData(@"C:\Users\malsa\source\repos\Educator\artifacts2", false)]
    [InlineData(@"C:\Users\malsa\source\repos\Educat", false)]
    public void OverlappingCountsAFolderThatHoldsTheExcludedPath(string path, bool expected)
    {
        ExclusionList exclusions = new ExclusionList([Excluded]);

        Assert.Equal(expected, exclusions.Overlaps(path));
    }

    [Fact]
    public void DuplicatesAndEmptyEntriesAreDropped()
    {
        ExclusionList exclusions = new ExclusionList([Excluded, Excluded.ToUpperInvariant() + @"\", " ", null]);

        Assert.Equal([Excluded], exclusions.Paths);
    }
    #endregion
}
