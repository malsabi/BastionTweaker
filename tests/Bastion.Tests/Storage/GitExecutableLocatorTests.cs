using Bastion.Tests.Fixtures;
using Bastion.Windows.Storage.Sources;

namespace Bastion.Tests.Storage;

/// <summary>
/// Git is found once, on PATH only, as a full path. Relative PATH entries are ignored, so
/// a git.exe planted in the current folder, or in any folder a relative entry reaches,
/// is never picked.
/// </summary>
public sealed class GitExecutableLocatorTests : IDisposable
{
    #region Fields
    private readonly TemporaryFolder folder = new TemporaryFolder();
    #endregion

    #region Public Methods
    [Fact]
    public void GitIsFoundAsAFullPathFromTheFirstAbsolutePathEntryThatHasIt()
    {
        string first = folder.CreateFolder("empty");
        string second = Path.GetDirectoryName(folder.WriteText(@"git\cmd\git.exe", string.Empty))!;
        string third = Path.GetDirectoryName(folder.WriteText(@"other\git.exe", string.Empty))!;

        string? git = GitExecutableLocator.Find($"{first};;\"{second}\";{third}");

        Assert.Equal(Path.Join(second, "git.exe"), git);
    }

    [Fact]
    public void RelativePathEntriesAreIgnored()
    {
        string planted = Path.GetDirectoryName(folder.WriteText(@"planted\git.exe", string.Empty))!;
        string relative = Path.GetRelativePath(Environment.CurrentDirectory, planted);
        string trusted = Path.GetDirectoryName(folder.WriteText(@"trusted\git.exe", string.Empty))!;

        Assert.False(Path.IsPathFullyQualified(relative));
        Assert.Null(GitExecutableLocator.Find($".;{relative}"));
        Assert.Equal(Path.Join(trusted, "git.exe"), GitExecutableLocator.Find($".;{relative};{trusted}"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void WithoutPathThereIsNoGit(string? pathVariable)
    {
        Assert.Null(GitExecutableLocator.Find(pathVariable));
    }
    #endregion

    #region Interface Implementations
    void IDisposable.Dispose()
    {
        ((IDisposable)folder).Dispose();
    }
    #endregion
}
