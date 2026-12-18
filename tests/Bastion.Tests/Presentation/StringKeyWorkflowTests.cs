using System.Reflection;
using Bastion.Presentation.Constants;
using Bastion.Presentation.ViewModels;
using Bastion.Tests.Fixtures;

namespace Bastion.Tests.Presentation;

/// <summary>
/// View models never hold English text: every string they show comes from the app
/// resources, so every key they use must have text there.
/// </summary>
public sealed class StringKeyWorkflowTests
{
    #region Public Methods
    [Fact]
    public void EveryViewModelStringKeyHasEnglishText()
    {
        ResourceFileStrings strings = new ResourceFileStrings();
        List<string> keys = typeof(StringKeys).GetFields(BindingFlags.Public | BindingFlags.Static).Where(field => field.IsLiteral).Select(field => (string)field.GetRawConstantValue()!).ToList();

        Assert.NotEmpty(keys);
        Assert.All(keys, key => Assert.True(strings.Texts.TryGetValue(key, out string? text) && !string.IsNullOrWhiteSpace(text), $"Resources.resw has no text for '{key}'."));
    }

    [Fact]
    public void TheShellShowsTheProductNameFromTheResources()
    {
        ShellViewModel shell = new ShellViewModel(new ResourceFileStrings());

        Assert.Equal("Bastion Tweaker", shell.Title);
    }
    #endregion
}
