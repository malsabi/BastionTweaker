using Bastion.App.ViewModels;
using Microsoft.UI.Xaml;

namespace Bastion.App.Views;

/// <summary>
/// The main window: a custom title bar above an empty navigation view.
/// Pages are added to the navigation view once the design is ready.
/// </summary>
public sealed partial class ShellWindow : Window
{
    #region Properties
    public ShellViewModel ViewModel { get; }
    #endregion

    public ShellWindow(ShellViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();

        Title = viewModel.Title;
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(ShellTitleBar);
    }
}
