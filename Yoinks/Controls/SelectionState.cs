namespace Yoinks.Controls;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

/// <summary>
/// Attached <c>IsSelected</c> flag that drives the <c>SelectionStates</c> visual-state group of a
/// row button. The row template animates only a tint layer's opacity (fill), never the label or
/// icons, so selecting a format is smooth without degrading glyph rendering.
/// </summary>
public static class SelectionState
{
    public static readonly DependencyProperty IsSelectedProperty =
        DependencyProperty.RegisterAttached(
            "IsSelected",
            typeof(bool),
            typeof(SelectionState),
            new PropertyMetadata(false, OnIsSelectedChanged));

    public static bool GetIsSelected(DependencyObject element) => (bool)element.GetValue(IsSelectedProperty);

    public static void SetIsSelected(DependencyObject element, bool value) => element.SetValue(IsSelectedProperty, value);

    private static void OnIsSelectedChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not Control control)
        {
            return;
        }

        if (control.IsLoaded)
        {
            Apply(control, (bool)e.NewValue, useTransitions: true);
        }
        else
        {
            control.Loaded -= OnControlLoaded;
            control.Loaded += OnControlLoaded;
        }
    }

    private static void OnControlLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not Control control)
        {
            return;
        }

        control.Loaded -= OnControlLoaded;
        Apply(control, GetIsSelected(control), useTransitions: false);
    }

    private static void Apply(Control control, bool selected, bool useTransitions)
    {
        VisualStateManager.GoToState(control, selected ? "Selected" : "Unselected", useTransitions);
    }
}
