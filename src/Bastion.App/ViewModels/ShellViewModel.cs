using Bastion.App.Interfaces;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Bastion.App.ViewModels;

/// <summary>
/// State for the application shell: the window title and, later, the navigation items.
/// </summary>
public sealed partial class ShellViewModel : ObservableObject
{
    #region Constants
    private const string AppTitleKey = "AppTitle";
    #endregion

    #region Bindable Properties
    [ObservableProperty]
    public partial string Title { get; set; }
    #endregion

    public ShellViewModel(ILocalizedStrings localizedStrings)
    {
        Title = localizedStrings.GetString(AppTitleKey);
    }
}
