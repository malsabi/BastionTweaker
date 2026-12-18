using Bastion.Presentation.Constants;
using Bastion.Presentation.Interfaces;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Bastion.Presentation.ViewModels;

/// <summary>
/// State for the application shell: the window title shown in the title bar.
/// </summary>
public sealed partial class ShellViewModel : ObservableObject
{
    #region Bindable Properties
    [ObservableProperty]
    public partial string Title { get; set; }
    #endregion

    public ShellViewModel(ILocalizedStrings localizedStrings)
    {
        Title = localizedStrings.GetString(StringKeys.AppTitle);
    }
}
