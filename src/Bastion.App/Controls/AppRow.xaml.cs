using Bastion.App.Services;
using Bastion.Presentation.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Bastion.App.Controls;

public sealed partial class AppRow : UserControl
{
    #region Static Fields
    public static readonly DependencyProperty ItemProperty = DependencyProperty.Register(nameof(Item), typeof(AppRowViewModel), typeof(AppRow), new PropertyMetadata(null, OnItemChanged));
    #endregion

    #region Properties
    public AppRowViewModel? Item
    {
        get
        {
            return (AppRowViewModel?)GetValue(ItemProperty);
        }
        set
        {
            SetValue(ItemProperty, value);
        }
    }
    #endregion

    public AppRow()
    {
        InitializeComponent();
    }

    #region Private Methods
    /// <summary>
    /// Shows the app's own icon once it has loaded; until then, or when it has none, the
    /// generic glyph stays.
    /// </summary>
    private async void LoadIcon(AppRowViewModel? item)
    {
        AppIcon.Source = null;
        AppIcon.Visibility = Visibility.Collapsed;
        FallbackIcon.Visibility = Visibility.Visible;

        if (item == null)
            return;

        ImageSource? icon = await App.GetService<ExecutableIconLoader>().LoadAsync(item.IconPath);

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
        ((AppRow)sender).LoadIcon(e.NewValue as AppRowViewModel);
    }
    #endregion
}
