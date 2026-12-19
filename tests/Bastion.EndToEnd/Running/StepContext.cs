using System.Diagnostics;
using Bastion.EndToEnd.Reporting;
using Bastion.EndToEnd.Ui;
using Bastion.EndToEnd.Watch;

namespace Bastion.EndToEnd.Running;

/// <summary>
/// What a step works with: Bastion's window, the run's folders, the log, the pace and the
/// app's texts, plus the checks that fail the step with a plain message.
/// </summary>
public sealed class StepContext : IDisposable
{
    #region Constants
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(500);
    #endregion

    #region Fields
    private readonly RunState state;
    private readonly Caption? caption;
    private BastionApp? app;
    private string captionPrefix = string.Empty;
    #endregion

    #region Properties
    public RunPaths Paths { get; }

    public RunLog Log { get; }

    public Pace Pace { get; }

    public AppStrings Strings { get; }

    public BastionApp App
    {
        get
        {
            if (app == null || app.HasExited)
                throw new StepFailedException("Bastion is not running; the step has to start it first.");

            return app;
        }
    }

    public bool HasApp
    {
        get
        {
            return app != null && !app.HasExited;
        }
    }
    #endregion

    public StepContext(RunPaths paths, RunLog log, Pace pace, AppStrings strings, RunState state, Caption? caption)
    {
        Paths = paths;
        Log = log;
        Pace = pace;
        Strings = strings;
        this.state = state;
        this.caption = caption;
    }

    #region Public Methods
    /// <summary>
    /// Starts Bastion, closing a copy that is already open, so the step sees what the app
    /// reads from the machine now.
    /// </summary>
    public BastionApp StartApp(string arguments = "")
    {
        CloseApp();
        app = BastionApp.Start(Paths.AppExe, arguments, Pace, Log);
        return app;
    }

    public BastionApp EnsureApp()
    {
        if (HasApp)
            return app!;

        return StartApp();
    }

    public void CloseApp()
    {
        if (app == null)
            return;

        ((IDisposable)app).Dispose();
        app = null;
    }

    public void BeginStep(string prefix)
    {
        captionPrefix = prefix;
        caption?.Show(prefix);
    }

    /// <summary>
    /// Logs what the step is doing and shows it in the caption.
    /// </summary>
    public void Note(string message)
    {
        Log.Write(message);
        caption?.Show($"{captionPrefix} · {message}");
    }

    public void Check(bool condition, string failure)
    {
        if (!condition)
            throw new StepFailedException(failure);
    }

    public void Equal<T>(T expected, T actual, string what)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new StepFailedException($"{what}: expected {expected}, found {actual}.");

        Log.Write($"ok  {what}: {actual}");
    }

    public void Pass(string what)
    {
        Log.Write($"ok  {what}");
    }

    /// <summary>
    /// Reports a difference in how Windows behaves instead of failing the step.
    /// </summary>
    public void Finding(string message)
    {
        throw new FindingException(message);
    }

    /// <summary>
    /// Waits until the condition holds, checking twice a second, and fails the step with
    /// what it waited for when it does not within the limit.
    /// </summary>
    public void Eventually(Func<bool> condition, TimeSpan timeout, string what)
    {
        Stopwatch watch = Stopwatch.StartNew();

        while (!condition())
        {
            if (watch.Elapsed > timeout)
                throw new StepFailedException($"Waited {timeout.TotalSeconds:0} s for {what}.");

            Thread.Sleep(PollInterval);
        }

        Log.Write($"ok  {what} ({watch.Elapsed.TotalSeconds:0.0} s)");
    }

    public string Text(string key, params object[] values)
    {
        return Strings.Get(key, values);
    }

    public void Set(string key, string value)
    {
        state.Data[key] = value;
    }

    public string Get(string key)
    {
        if (!state.Data.TryGetValue(key, out string? value))
            throw new StepFailedException($"An earlier step did not leave '{key}'; it probably failed.");

        return value;
    }

    public string? TryGet(string key)
    {
        return state.Data.TryGetValue(key, out string? value) ? value : null;
    }
    #endregion

    #region Interface Implementations
    void IDisposable.Dispose()
    {
        CloseApp();
    }
    #endregion
}
