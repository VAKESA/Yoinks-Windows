namespace Yoinks.Controls;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Yoinks.Interop;

/// <summary>
/// An iOS-style container: a <b>squircle</b> fill with an optional hairline stroke, drawn
/// underneath whatever children are declared in XAML.
///
/// Being a <see cref="Grid"/> subclass means XAML children and <c>Grid.Row/Column</c> work
/// normally; the surface layers are inserted at index 0 and kept behind them. The Grid's own
/// <c>CornerRadius</c> also clips children to the rounded outline, so a selected list row cannot
/// spill past the card corners.
/// </summary>
public sealed partial class SquircleCard : Grid
{
    public static readonly DependencyProperty SmoothingProperty =
        DependencyProperty.Register(
            nameof(Smoothing), typeof(double), typeof(SquircleCard),
            new PropertyMetadata(SquircleGeometry.DefaultSmoothing, OnVisualChanged));

    public static readonly DependencyProperty FillBrushProperty =
        DependencyProperty.Register(
            nameof(FillBrush), typeof(Brush), typeof(SquircleCard),
            new PropertyMetadata(null, OnVisualChanged));

    public static readonly DependencyProperty StrokeBrushProperty =
        DependencyProperty.Register(
            nameof(StrokeBrush), typeof(Brush), typeof(SquircleCard),
            new PropertyMetadata(null, OnVisualChanged));

    private readonly SquirclePath _fill;
    private readonly SquirclePath _stroke;
    private bool _layersReady;

    public SquircleCard()
    {
        _fill = new SquirclePath
        {
            IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };

        _stroke = new SquirclePath
        {
            IsHitTestVisible = false,
            Fill = null,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };

        // Layers are inserted lazily: children declared in XAML arrive after the constructor,
        // so the background must be pushed to the back once loading starts.
        Loaded += OnLoaded;
        SizeChanged += (_, _) => ApplyGeometry();
    }

    /// <summary>Corner smoothing, 0 = circular arc, 0.6 = Apple continuous corner.</summary>
    public double Smoothing
    {
        get => (double)GetValue(SmoothingProperty);
        set => SetValue(SmoothingProperty, value);
    }

    /// <summary>Solid surface colour.</summary>
    public Brush? FillBrush
    {
        get => (Brush?)GetValue(FillBrushProperty);
        set => SetValue(FillBrushProperty, value);
    }

    /// <summary>Hairline stroke colour.</summary>
    public Brush? StrokeBrush
    {
        get => (Brush?)GetValue(StrokeBrushProperty);
        set => SetValue(StrokeBrushProperty, value);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        EnsureLayers();
        ApplyGeometry();
    }

    private void EnsureLayers()
    {
        if (_layersReady)
        {
            return;
        }

        _layersReady = true;
        Children.Insert(0, _stroke);
        Children.Insert(0, _fill);

        // Keep the container transparent so the layers show through.
        Background = null;
    }

    private static void OnVisualChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((SquircleCard)d).ApplyGeometry();

    private void ApplyGeometry()
    {
        EnsureLayers();

        var radius = CornerRadius.TopLeft;

        _fill.CornerRadius = radius;
        _fill.Smoothing = Smoothing;
        _fill.Fill = FillBrush;

        _stroke.CornerRadius = radius;
        _stroke.Smoothing = Smoothing;
        _stroke.Stroke = StrokeBrush;
        _stroke.StrokeThickness = StrokeBrush is null ? 0 : 0.5;
    }
}
