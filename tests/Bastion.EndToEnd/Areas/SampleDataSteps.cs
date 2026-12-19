using Bastion.EndToEnd.Machine;
using Bastion.EndToEnd.Running;
using Bastion.EndToEnd.Ui;

namespace Bastion.EndToEnd.Areas;

/// <summary>
/// Sample data mode shows a fictional PC on every page and must leave the real machine
/// alone, even when its buttons are used. The machine is recorded first and compared
/// after the window closes.
/// </summary>
public static class SampleDataSteps
{
    #region Constants
    public const string Area = "Sample data";
    private const string Before = "sample.before";
    #endregion

    #region Static Fields
    // Each page and a text only the fictional PC shows there.
    private static readonly (string Navigation, string TitleKey)[] pages =
    [
        ("NavHome", "NavHome.Content"),
        ("NavClean", "NavClean.Content"),
        ("NavStartup", "NavStartup.Content"),
        ("NavServices", "NavServices.Content"),
        ("NavApps", "NavApps.Content"),
        ("NavTweaks", "NavTweaks.Content"),
        ("NavUnlock", "NavUnlock.Content"),
        ("NavHistory", "NavHistory.Content"),
    ];
    #endregion

    #region Static Methods
    public static IReadOnlyList<E2EStep> Create()
    {
        return
        [
            new E2EStep("sample-pages", Area, "Starts with --sample-data and shows every page", ShowEveryPage),
            new E2EStep("sample-actions", Area, "Its buttons work on the fictional PC", UseButtons),
            new E2EStep("sample-unchanged", Area, "Nothing on the machine changed", CheckUnchanged),
        ];
    }

    private static Task ShowEveryPage(StepContext context)
    {
        context.Set(Before, SampleFingerprint.Take(context.Paths));
        BastionApp app = context.StartApp("--sample-data");

        foreach ((string navigation, string titleKey) in pages)
        {
            app.Navigate(navigation);
            app.FindText(context.Text(titleKey));
            context.Pass($"{context.Text(titleKey)} opened");
        }

        app.Navigate("SettingsItem");
        app.Find("ThemeLight");
        app.Navigate("NavStartup");
        app.FindText("Contoso Updater", TimeSpan.FromSeconds(30));
        context.Pass("the fictional PC's startup apps are listed");
        return Task.CompletedTask;
    }

    private static Task UseButtons(StepContext context)
    {
        BastionApp app = context.EnsureApp();
        app.Navigate("NavStartup");
        app.SetToggle(app.Find("StartupToggle", "Contoso Updater", TimeSpan.FromSeconds(30)), false);
        app.Navigate("NavTweaks");
        app.SetToggle(app.Find("TweakToggle", context.Text("Tweak_FileExtensions_Name"), TimeSpan.FromSeconds(30)), true);
        app.Navigate("NavClean");
        app.ClickId("CleanScan");
        app.ClickId("CleanNow", TimeSpan.FromSeconds(60));
        app.WaitForDialog().Confirm();
        app.Find("CleanScanAgain", TimeSpan.FromSeconds(60));
        context.Pass("cleaning the fictional PC finished");
        context.CloseApp();
        return Task.CompletedTask;
    }

    private static Task CheckUnchanged(StepContext context)
    {
        string before = context.Get(Before);
        string after = SampleFingerprint.Take(context.Paths);
        context.Check(string.Equals(before, after, StringComparison.Ordinal), $"Sample data mode changed the machine. Before: {before} After: {after}");
        context.Pass("startup entries, services, tweak settings and Bastion's folders are as they were");
        return Task.CompletedTask;
    }
    #endregion
}
