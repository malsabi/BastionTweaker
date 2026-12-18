using Bastion.Core.Models;
using Bastion.Core.Services;
using Bastion.Presentation.Constants;
using Bastion.Presentation.Interfaces;
using Bastion.Presentation.Messages;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;

namespace Bastion.Presentation.ViewModels;

/// <summary>
/// The window's title and the count on the Tweaks item: how many applied tweaks Windows
/// has put back, checked when the app starts and again whenever the Tweaks page looks.
/// </summary>
public sealed partial class ShellViewModel : ObservableObject
{
    #region Fields
    private readonly TweakManager tweaks;
    #endregion

    #region Bindable Properties
    [ObservableProperty]
    public partial string Title { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResetTweaks))]
    public partial int ResetTweakCount { get; set; }
    #endregion

    #region Properties
    public bool HasResetTweaks
    {
        get
        {
            return ResetTweakCount > 0;
        }
    }
    #endregion

    public ShellViewModel(TweakManager tweaks, ILocalizedStrings localizedStrings, IMessenger messenger)
    {
        this.tweaks = tweaks;
        Title = localizedStrings.GetString(StringKeys.AppTitle);
        messenger.Register<ShellViewModel, TweakResetCountMessage>(this, static (recipient, message) => recipient.ResetTweakCount = message.Count);
    }

    #region Public Methods
    /// <summary>
    /// Compares the applied tweaks with the machine, off the UI thread. A failure leaves
    /// the count at zero: the Tweaks page reports problems itself.
    /// </summary>
    public async Task CheckDriftAsync(CancellationToken cancellationToken)
    {
        try
        {
            IReadOnlyList<TweakStatus> drifted = await Task.Run(() => tweaks.FindDriftAsync(cancellationToken), cancellationToken);
            ResetTweakCount = drifted.Count;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            ResetTweakCount = 0;
        }
    }
    #endregion
}
