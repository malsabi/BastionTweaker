using Bastion.Core.Enums;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Bastion.App.Controls;

/// <summary>
/// The recommendation badge and its reason. Each value is a visual state, so its colours
/// are theme resources and follow the theme.
/// </summary>
public sealed partial class RecommendationBadge : UserControl
{
    #region Static Fields
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(Recommendation), typeof(RecommendationBadge), new PropertyMetadata(Recommendation.YourChoice, OnValueChanged));

    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(nameof(Label), typeof(string), typeof(RecommendationBadge), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ReasonProperty = DependencyProperty.Register(nameof(Reason), typeof(string), typeof(RecommendationBadge), new PropertyMetadata(string.Empty));
    #endregion

    #region Properties
    public Recommendation Value
    {
        get
        {
            return (Recommendation)GetValue(ValueProperty);
        }
        set
        {
            SetValue(ValueProperty, value);
        }
    }

    public string Label
    {
        get
        {
            return (string)GetValue(LabelProperty);
        }
        set
        {
            SetValue(LabelProperty, value);
        }
    }

    public string Reason
    {
        get
        {
            return (string)GetValue(ReasonProperty);
        }
        set
        {
            SetValue(ReasonProperty, value);
        }
    }
    #endregion

    public RecommendationBadge()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    #region Event Handlers
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        VisualStateManager.GoToState(this, Value.ToString(), false);
    }
    #endregion

    #region Static Methods
    private static void OnValueChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        RecommendationBadge badge = (RecommendationBadge)sender;
        VisualStateManager.GoToState(badge, ((Recommendation)e.NewValue).ToString(), false);
    }
    #endregion
}
