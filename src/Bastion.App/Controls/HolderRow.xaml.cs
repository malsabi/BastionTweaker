using Bastion.App.Services;
using Bastion.Presentation.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Bastion.App.Controls;

public sealed partial class HolderRow : UserControl
{
    #region Constants
    private const string ProgramGlyph = "\uECAA";
    private const string ServiceGlyph = "\uE9F5";
    #endregion

    #region Static Fields
    public static readonly DependencyProperty ItemProperty = DependencyProperty.Register(nameof(Item), typeof(HolderRowViewModel), typeof(HolderRow), new PropertyMetadata(null, OnItemChanged));
    #endregion

    #region Properties
    public HolderRowViewModel? Item
    {
        get
        {
            return (HolderRowViewModel?)GetValue(ItemProperty);
        }
        set
        {
            SetValue(ItemProperty, value);
        }
    }
    #endregion

    public HolderRow()
    {
        InitializeComponent();
    }

    #region Private Methods
    /// <summary>
    /// Shows the program's own icon once it loads; until then, and when there is none,
    /// the generic glyph stays. Rows are recycled, so a late icon for another entry is
    /// ignored.
    /// </summary>
    private async void LoadIcon(HolderRowViewModel? item)
    {
        AppIcon.Source = null;
        AppIcon.Visibility = Visibility.Collapsed;
        FallbackIcon.Visibility = Visibility.Visible;

        if (item == null)
            return;

        FallbackIcon.Glyph = item.IsService ? ServiceGlyph : ProgramGlyph;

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
        ((HolderRow)sender).LoadIcon(e.NewValue as HolderRowViewModel);
    }
    #endregion
}
