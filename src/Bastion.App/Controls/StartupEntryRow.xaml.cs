using Bastion.App.Services;
using Bastion.Presentation.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Bastion.App.Controls;

public sealed partial class StartupEntryRow : UserControl
{
    #region Static Fields
    public static readonly DependencyProperty ItemProperty = DependencyProperty.Register(nameof(Item), typeof(StartupEntryViewModel), typeof(StartupEntryRow), new PropertyMetadata(null, OnItemChanged));
    #endregion

    #region Properties
    public StartupEntryViewModel? Item
    {
        get
        {
            return (StartupEntryViewModel?)GetValue(ItemProperty);
        }
        set
        {
            SetValue(ItemProperty, value);
        }
    }
    #endregion

    public StartupEntryRow()
    {
        InitializeComponent();
    }

    #region Private Methods
    /// <summary>
    /// Shows the program's own icon once it loads; until then, and when there is none,
    /// the generic glyph stays. Rows are recycled, so a late icon for another entry is
    /// ignored.
    /// </summary>
    private async void LoadIcon(StartupEntryViewModel? item)
    {
        AppIcon.Source = null;
        AppIcon.Visibility = Visibility.Collapsed;
        FallbackIcon.Visibility = Visibility.Visible;

        if (item == null)
            return;

        ImageSource? icon = await App.GetService<ExecutableIconLoader>().LoadAsync(item.ExecutablePath);

        if (icon == null || !ReferenceEquals(Item, item))
            return;

        AppIcon.Source = icon;
        AppIcon.Visibility = Visibility.Visible;
        FallbackIcon.Visibility = Visibility.Collapsed;
    }
    #endregion

    #region Static Methods
    private static void OnItemChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        ((StartupEntryRow)sender).LoadIcon(e.NewValue as StartupEntryViewModel);
    }
    #endregion
}
