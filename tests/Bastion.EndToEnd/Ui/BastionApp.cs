using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using Bastion.EndToEnd.Reporting;
using Bastion.EndToEnd.Running;
using Bastion.EndToEnd.Watch;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Conditions;
using FlaUI.Core.Definitions;
using FlaUI.Core.Exceptions;
using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;
using FlaUI.UIA3;

namespace Bastion.EndToEnd.Ui;

/// <summary>
/// Bastion's window, driven the way a person would: the mouse moves to a control and
/// clicks it, text is typed on the keyboard. Controls are found by their automation id,
/// and rows by the name of the item they show. Every wait has a time limit and fails the
/// step with what it was waiting for.
///
/// The runner is already elevated, so Bastion starts without asking for administrator
/// rights; a unit test makes sure the app's manifest still asks for them.
/// </summary>
public sealed class BastionApp : IDisposable
{
    #region Constants
    private static readonly TimeSpan StartLimit = TimeSpan.FromSeconds(90);
    private static readonly TimeSpan DefaultWait = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(200);
    private const string DialogClass = "ContentDialog";
    #endregion

    #region Fields
    private readonly Application application;
    private readonly UIA3Automation automation;
    private readonly Pace pace;
    private readonly RunLog log;
    #endregion

    #region Properties
    public Window Window { get; }

    public int ProcessId
    {
        get
        {
            return application.ProcessId;
        }
    }

    public bool HasExited
    {
        get
        {
            return application.HasExited;
        }
    }

    public UIA3Automation Automation
    {
        get
        {
            return automation;
        }
    }
    #endregion

    private BastionApp(Application application, UIA3Automation automation, Window window, Pace pace, RunLog log)
    {
        this.application = application;
        this.automation = automation;
        this.pace = pace;
        this.log = log;
        Window = window;
    }

    #region Public Methods
    /// <summary>
    /// The first element with this automation id, waiting for it to appear.
    /// </summary>
    public AutomationElement Find(string automationId, TimeSpan? timeout = null)
    {
        return WaitFor(() => TryFind(automationId), timeout, $"the control '{automationId}'");
    }

    /// <summary>
    /// The element with this automation id that belongs to the named item: its name or
    /// its help text is the item's name.
    /// </summary>
    public AutomationElement Find(string automationId, string itemName, TimeSpan? timeout = null)
    {
        return WaitFor(() => TryFind(automationId, itemName), timeout, $"the control '{automationId}' for '{itemName}'");
    }

    public AutomationElement? TryFind(string automationId)
    {
        return Window.FindFirstDescendant(condition => condition.ByAutomationId(automationId));
    }

    public AutomationElement? TryFind(string automationId, string itemName)
    {
        AutomationElement[] candidates = Window.FindAllDescendants(condition => condition.ByAutomationId(automationId));
        return candidates.FirstOrDefault(element => string.Equals(element.Properties.Name.ValueOrDefault, itemName, StringComparison.Ordinal) || string.Equals(element.Properties.HelpText.ValueOrDefault, itemName, StringComparison.Ordinal));
    }

    /// <summary>
    /// Text shown anywhere in the window with exactly this content, waiting for it.
    /// </summary>
    public AutomationElement FindText(string text, TimeSpan? timeout = null)
    {
        return WaitFor(() => TryFindText(text), timeout, $"the text '{text}'");
    }

    public AutomationElement? TryFindText(string text)
    {
        return Window.FindFirstDescendant(condition => condition.ByName(text));
    }

    public bool HasText(string text)
    {
        return TryFindText(text) != null;
    }

    /// <summary>
    /// Every piece of text in the window or under the given element, in order.
    /// </summary>
    public IReadOnlyList<string> Texts(AutomationElement? scope = null)
    {
        AutomationElement root = scope ?? Window;
        return root.FindAllDescendants(condition => condition.ByControlType(ControlType.Text)).Select(element => element.Properties.Name.ValueOrDefault ?? string.Empty).Where(text => text.Length > 0).ToList();
    }

    /// <summary>
    /// Opens a page from the navigation pane and waits for it to settle.
    /// </summary>
    public void Navigate(string navigationId)
    {
        log.Write($"open page {navigationId}");
        Click(Find(navigationId));
        pace.Read();
    }

    public void Click(AutomationElement element)
    {
        string label = Describe(element);
        BringIntoView(element);
        pace.Action();

        if (element.TryGetClickablePoint(out Point point))
        {
            Mouse.MoveTo(point);
            Mouse.Click(MouseButton.Left);
        }
        else if (element.Patterns.Invoke.TryGetPattern(out FlaUI.Core.Patterns.IInvokePattern? invoke))
        {
            invoke.Invoke();
        }
        else if (element.Patterns.SelectionItem.TryGetPattern(out FlaUI.Core.Patterns.ISelectionItemPattern? selection))
        {
            selection.Select();
        }
        else
        {
            throw new StepFailedException($"{label} cannot be clicked: it is not on the screen.");
        }

        log.Write($"click {label}");
        Wait.UntilInputIsProcessed();
    }

    public void ClickId(string automationId, TimeSpan? timeout = null)
    {
        Click(Find(automationId, timeout));
    }

    public void ClickText(string text, TimeSpan? timeout = null)
    {
        Click(FindText(text, timeout));
    }

    public bool IsOn(AutomationElement toggle)
    {
        return toggle.Patterns.Toggle.Pattern.ToggleState.Value == ToggleState.On;
    }

    /// <summary>
    /// Turns a toggle switch on or off by clicking it, and waits for it to show the new
    /// state. Nothing happens when it is already there.
    /// </summary>
    public void SetToggle(AutomationElement toggle, bool on)
    {
        if (IsOn(toggle) == on)
            return;

        Click(toggle);
        WaitUntil(() => IsOn(toggle) == on, DefaultWait, $"{Describe(toggle)} to turn {(on ? "on" : "off")}");
    }

    /// <summary>
    /// Opens a drop-down and clicks the option with this text.
    /// </summary>
    public void Choose(AutomationElement comboBox, string option)
    {
        Click(comboBox);
        AutomationElement item = WaitFor(() => comboBox.FindFirstDescendant(condition => condition.ByControlType(ControlType.ListItem).And(condition.ByName(option))) ?? Window.FindFirstDescendant(condition => condition.ByControlType(ControlType.ListItem).And(condition.ByName(option))), DefaultWait, $"the option '{option}'");
        Click(item);
    }

    public string SelectedOption(AutomationElement comboBox)
    {
        return comboBox.Patterns.Value.PatternOrDefault?.Value.ValueOrDefault ?? comboBox.AsComboBox().SelectedItem?.Name ?? string.Empty;
    }

    /// <summary>
    /// Clicks into a text box, replaces what is there and types the text.
    /// </summary>
    public void Type(AutomationElement box, string text)
    {
        Click(box);
        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_A);
        Keyboard.Press(VirtualKeyShort.DELETE);
        pace.Action();
        Keyboard.Type(text);
        log.Write($"type into {Describe(box)}: {text}");
        Wait.UntilInputIsProcessed();
    }

    public void PressEnter()
    {
        pace.Action();
        Keyboard.Press(VirtualKeyShort.RETURN);
        Wait.UntilInputIsProcessed();
    }

    /// <summary>
    /// The dialog Bastion shows over its window, waiting for it to open.
    /// </summary>
    public AppDialog WaitForDialog(TimeSpan? timeout = null)
    {
        AutomationElement dialog = WaitFor(() => Window.FindFirstDescendant(condition => condition.ByClassName(DialogClass)), timeout, "a dialog");
        pace.Read();
        return new AppDialog(this, dialog);
    }

    public bool HasDialog()
    {
        return Window.FindFirstDescendant(condition => condition.ByClassName(DialogClass)) != null;
    }

    /// <summary>
    /// A top-level window that belongs to Bastion other than its main window, such as a
    /// file picker.
    /// </summary>
    public AutomationElement FindOwnedWindow(string className, TimeSpan? timeout = null)
    {
        return WaitFor(() => automation.GetDesktop().FindFirstChild(condition => condition.ByClassName(className).And(condition.ByProcessId(ProcessId))), timeout, $"a {className} window from Bastion");
    }

    public AutomationElement WaitFor(Func<AutomationElement?> find, TimeSpan? timeout, string what)
    {
        Stopwatch watch = Stopwatch.StartNew();
        TimeSpan limit = timeout ?? DefaultWait;

        while (true)
        {
            AutomationElement? element = null;

            try
            {
                element = find();
            }
            catch (COMException)
            {
                // The window was redrawing; ask again.
            }
            catch (ElementNotAvailableException)
            {
            }

            if (element != null)
                return element;

            if (application.HasExited)
                throw new StepFailedException($"Bastion closed while waiting for {what} (exit code {application.ExitCode}).");

            if (watch.Elapsed > limit)
                throw new StepFailedException($"Waited {limit.TotalSeconds:0} s for {what}; it did not appear.");

            Thread.Sleep(PollInterval);
        }
    }

    public void WaitUntil(Func<bool> condition, TimeSpan timeout, string what)
    {
        WaitFor(() => SafeCheck(condition) ? Window : null, timeout, what);
    }

    /// <summary>
    /// Closes the window as a person would and waits for Bastion to exit.
    /// </summary>
    public void Close()
    {
        if (application.HasExited)
            return;

        log.Write("close Bastion");
        application.Close();

        if (!application.WaitWhileMainHandleIsMissing(TimeSpan.FromSeconds(1)))
            Thread.Sleep(0);

        Stopwatch watch = Stopwatch.StartNew();

        while (!application.HasExited && watch.Elapsed < TimeSpan.FromSeconds(20))
        {
            Thread.Sleep(PollInterval);
        }

        if (!application.HasExited)
        {
            log.Write("Bastion did not close within 20 s; ending it");
            application.Kill();
        }
    }
    #endregion

    #region Private Methods
    private void BringIntoView(AutomationElement element)
    {
        try
        {
            if (element.Patterns.ScrollItem.TryGetPattern(out FlaUI.Core.Patterns.IScrollItemPattern? scroll))
                scroll.ScrollIntoView();
        }
        catch (COMException)
        {
            // Not every element can scroll; clicking will tell.
        }
    }
    #endregion

    #region Interface Implementations
    void IDisposable.Dispose()
    {
        try
        {
            Close();
        }
        finally
        {
            application.Dispose();
            automation.Dispose();
        }
    }
    #endregion

    #region Static Methods
    /// <summary>
    /// Starts Bastion with the given arguments and waits for its window.
    /// </summary>
    public static BastionApp Start(string exePath, string arguments, Pace pace, RunLog log)
    {
        log.Write($"start Bastion {arguments}".TrimEnd());
        ProcessStartInfo start = new ProcessStartInfo(exePath, arguments) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exePath)! };
        Application application = Application.Launch(start);
        UIA3Automation automation = new UIA3Automation();
        Window? window = application.GetMainWindow(automation, StartLimit);

        if (window == null)
        {
            application.Dispose();
            automation.Dispose();
            throw new StepFailedException($"Bastion showed no window within {StartLimit.TotalSeconds:0} s.");
        }

        BastionApp app = new BastionApp(application, automation, window, pace, log);
        app.Find("NavHome", StartLimit);
        window.SetForeground();
        pace.Read();
        return app;
    }

    public static string Describe(AutomationElement element)
    {
        string id = element.Properties.AutomationId.ValueOrDefault ?? string.Empty;
        string name = element.Properties.Name.ValueOrDefault ?? string.Empty;
        return id.Length > 0 && name.Length > 0 ? $"'{name}' ({id})" : id.Length > 0 ? $"'{id}'" : $"'{name}'";
    }

    private static bool SafeCheck(Func<bool> condition)
    {
        try
        {
            return condition();
        }
        catch (COMException)
        {
            return false;
        }
        catch (ElementNotAvailableException)
        {
            return false;
        }
        catch (PropertyNotSupportedException)
        {
            return false;
        }
    }
    #endregion
}
