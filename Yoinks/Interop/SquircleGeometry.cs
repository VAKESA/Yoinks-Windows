namespace Yoinks.Interop;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;

/// <summary>
/// Draws a <b>squircle</b> — the continuous-corner shape Apple uses instead of a plain rounded
/// rectangle. A circular arc meets each straight edge with an abrupt change in curvature, which
/// the eye reads as a "pinched" corner. The squircle inserts a short Bézier between the straight
/// edge and the arc so curvature transitions continuously.
///
/// The construction here follows the same geometry as the reference Dynamic Island
/// implementation (smoothing factor 0.6, arc + two cubic segments per corner), rebuilt for
/// WinUI 3 by emitting a path geometry that a <see cref="Path"/> can render.
/// </summary>
public static class SquircleGeometry
{
    /// <summary>Apple's corner smoothing constant. 0 = plain rounded rect, 0.6 = iOS squircle.</summary>
    public const double DefaultSmoothing = 0.6;

    /// <summary>
    /// Builds the squircle outline for a rectangle.
    /// </summary>
    /// <param name="width">Shape width in DIPs.</param>
    /// <param name="height">Shape height in DIPs.</param>
    /// <param name="radius">Requested corner radius; clamped to half the shorter side.</param>
    /// <param name="smoothing">0..0.6; higher is smoother.</param>
    public static Geometry Build(double width, double height, double radius, double smoothing = DefaultSmoothing)
    {
        var geometry = new PathGeometry();

        if (width <= 0 || height <= 0)
        {
            return geometry;
        }

        var rectLeft = 0d;
        var rectTop = 0d;

        var room = Math.Min(width, height) / 2;
        var r = Math.Min(radius, room);

        if (r <= 0.01)
        {
            // Degenerate case: plain rectangle.
            var figure0 = new PathFigure
            {
                StartPoint = new Point(rectLeft, rectTop),
                IsClosed = true,
                IsFilled = true,
            };

            figure0.Segments.Add(new LineSegment { Point = new Point(rectLeft + width, rectTop) });
            figure0.Segments.Add(new LineSegment { Point = new Point(rectLeft + width, rectTop + height) });
            figure0.Segments.Add(new LineSegment { Point = new Point(rectLeft, rectTop + height) });
            geometry.Figures.Add(figure0);
            return geometry;
        }

        // Continuous-curvature corner construction.
        var smooth = Math.Clamp((room / r) - 1, 0, smoothing);
        var reach = Math.Min((1 + smooth) * r, room);
        var sweep = Math.PI / 2 * (1 - smooth);
        var arc = Math.Sin(sweep / 2) * r * Math.Sqrt(2);
        var lean = Math.PI / 4 * smooth;
        var c = r * Math.Tan(lean / 2) * Math.Cos(lean);
        var d = c * Math.Tan(lean);
        var b = (reach - arc - c - d) / 3;
        var a = 2 * b;

        var figure = new PathFigure
        {
            StartPoint = new Point(rectLeft + width / 2, rectTop),
            IsClosed = true,
            IsFilled = true,
        };

        // Top-right corner: travel +X, then turn to +Y.
        AddCorner(figure,
            new Point(rectLeft + width - reach, rectTop), new Point(1, 0), new Point(0, 1));

        // Bottom-right: travel +Y, turn to -X.
        AddCorner(figure,
            new Point(rectLeft + width, rectTop + height - reach), new Point(0, 1), new Point(-1, 0));

        // Bottom-left: travel -X, turn to -Y.
        AddCorner(figure,
            new Point(rectLeft + reach, rectTop + height), new Point(-1, 0), new Point(0, -1));

        // Top-left: travel -Y, turn to +X.
        AddCorner(figure,
            new Point(rectLeft, rectTop + reach), new Point(0, -1), new Point(1, 0));

        geometry.Figures.Add(figure);
        return geometry;

        void AddCorner(PathFigure fig, Point from, Point along, Point turn)
        {
            Point At(Point p, double x, double y) =>
                new(p.X + (along.X * x) + (turn.X * y), p.Y + (along.Y * x) + (turn.Y * y));

            fig.Segments.Add(new LineSegment { Point = from });

            var p1 = At(from, a + b + c, d);
            var p2 = At(p1, arc, arc);

            if (smooth > 0.001)
            {
                fig.Segments.Add(new BezierSegment
                {
                    Point1 = At(from, a, 0),
                    Point2 = At(from, a + b, 0),
                    Point3 = p1,
                });
            }

            // Arc of radius r, sweeping clockwise (as seen in WinUI's coordinate system).
            fig.Segments.Add(new ArcSegment
            {
                Point = p2,
                Size = new Size(r, r),
                IsLargeArc = false,
                SweepDirection = SweepDirection.Clockwise,
            });

            if (smooth > 0.001)
            {
                fig.Segments.Add(new BezierSegment
                {
                    Point1 = At(p2, d, c),
                    Point2 = At(p2, d, b + c),
                    Point3 = At(p2, d, a + b + c),
                });
            }
        }
    }
}

/// <summary>
/// A <see cref="Path"/> that keeps its squircle outline in sync with its own size, so it can be
/// dropped into any layout and simply stretch.
/// </summary>
public sealed class SquirclePath : Path
{
    public static readonly DependencyProperty CornerRadiusProperty =
        DependencyProperty.Register(
            nameof(CornerRadius),
            typeof(double),
            typeof(SquirclePath),
            new PropertyMetadata(0d, OnShapeParameterChanged));

    public static readonly DependencyProperty SmoothingProperty =
        DependencyProperty.Register(
            nameof(Smoothing),
            typeof(double),
            typeof(SquirclePath),
            new PropertyMetadata(SquircleGeometry.DefaultSmoothing, OnShapeParameterChanged));

    public SquirclePath()
    {
        SizeChanged += (_, _) => Rebuild();
        Loaded += (_, _) => Rebuild();
    }

    /// <summary>Requested corner radius in DIPs.</summary>
    public double CornerRadius
    {
        get => (double)GetValue(CornerRadiusProperty);
        set => SetValue(CornerRadiusProperty, value);
    }

    /// <summary>Corner smoothing, 0..0.6.</summary>
    public double Smoothing
    {
        get => (double)GetValue(SmoothingProperty);
        set => SetValue(SmoothingProperty, value);
    }

    private static void OnShapeParameterChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((SquirclePath)d).Rebuild();

    private void Rebuild()
    {
        var width = ActualWidth;
        var height = ActualHeight;

        if (width <= 0 || height <= 0)
        {
            return;
        }

        // Radius 0 means square on purpose: a full-bleed bar (the navigation bar) must sit flush
        // with the page background, with no rounded corners leaving wedges of background visible.
        // A capsule/pill is requested explicitly with a radius at or above half the short side.
        var radius = CornerRadius;
        Data = SquircleGeometry.Build(width, height, radius, Smoothing);
    }
}
