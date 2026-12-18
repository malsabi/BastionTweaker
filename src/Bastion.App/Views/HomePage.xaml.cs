using Bastion.Presentation.ViewModels;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Bastion.App.Views;

/// <summary>
/// Home: drives, running processes, the last clean and suggestions, refreshed while the
/// page is open.
/// </summary>
public sealed partial class HomePage : Page
{
    #region Static Fields
    private static readonly TimeSpan liveInterval = TimeSpan.FromSeconds(5);
    #endregion

    #region Fields
    private readonly DispatcherQueueTimer liveTimer;
    #endregion

    #region Properties
    public HomeViewModel ViewModel { get; }
    #endregion

    public HomePage()
    {
        ViewModel = App.GetService<HomeViewModel>();
        liveTimer = DispatcherQueue.GetForCurrentThread().CreateTimer();
        liveTimer.Interval = liveInterval;
        liveTimer.Tick += OnLiveTimerTick;
        InitializeComponent();
    }

    #region Override Methods
    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        ViewModel.Refresh();
        _ = ViewModel.RefreshSuggestionsAsync();
        liveTimer.Start();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        liveTimer.Stop();
    }
    #endregion

    #region Event Handlers
    private void OnLiveTimerTick(DispatcherQueueTimer sender, object args)
    {
        ViewModel.RefreshLiveData();
    }
    #endregion
}
