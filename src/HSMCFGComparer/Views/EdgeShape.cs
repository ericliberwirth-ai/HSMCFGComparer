using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Rendering;

namespace HSMCFGComparer.Views;

/// <summary>
/// Draws a connection as a line through the given points with an arrow head at the end and
/// a label in the middle. Only clicks near the line (or on the label) hit the control.
/// </summary>
public class EdgeShape : Control, ICustomHitTest
{
    public static readonly StyledProperty<IReadOnlyList<(double X, double Y)>?> PointsProperty =
        AvaloniaProperty.Register<EdgeShape, IReadOnlyList<(double X, double Y)>?>(nameof(Points));
    public static readonly StyledProperty<string?> LabelProperty =
        AvaloniaProperty.Register<EdgeShape, string?>(nameof(Label));
    public static readonly StyledProperty<bool> IsSelectedProperty =
        AvaloniaProperty.Register<EdgeShape, bool>(nameof(IsSelected));

    private const double ArrowLength = 10;
    private const double ArrowHalfWidth = 5;
    private const double HitDistance = 5;

    private static readonly IPen NormalPen = new Pen(new SolidColorBrush(Color.FromRgb(0x33, 0x33, 0x33)), 1.5);
    private static readonly IPen SelectedPen = new Pen(new SolidColorBrush(Color.FromRgb(0x1E, 0x88, 0xE5)), 2.5);

    static EdgeShape()
    {
        AffectsRender<EdgeShape>(PointsProperty, LabelProperty, IsSelectedProperty);
    }

    public IReadOnlyList<(double X, double Y)>? Points { get => GetValue(PointsProperty); set => SetValue(PointsProperty, value); }
    public string? Label { get => GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public bool IsSelected { get => GetValue(IsSelectedProperty); set => SetValue(IsSelectedProperty, value); }

    public override void Render(DrawingContext context)
    {
        IReadOnlyList<(double X, double Y)>? points = Points;
        if (points is null || points.Count < 2)
        {
            return;
        }

        IPen pen = IsSelected ? SelectedPen : NormalPen;
        for (int i = 1; i < points.Count; i++)
        {
            context.DrawLine(pen, ToPoint(points[i - 1]), ToPoint(points[i]));
        }

        DrawArrowHead(context, pen, points[^2], points[^1]);

        FormattedText? label = CreateLabel();
        if (label is not null)
        {
            Rect labelRect = GetLabelRect(label, points);
            context.FillRectangle(Brushes.White, labelRect);
            context.DrawText(label, labelRect.TopLeft);
        }
    }

    /// <summary>True if the point is near one of the line segments or on the label.</summary>
    public bool HitTest(Point point)
    {
        IReadOnlyList<(double X, double Y)>? points = Points;
        if (points is null || points.Count < 2)
        {
            return false;
        }

        FormattedText? label = CreateLabel();
        if (label is not null && GetLabelRect(label, points).Contains(point))
        {
            return true;
        }
        for (int i = 1; i < points.Count; i++)
        {
            if (DistanceToSegment(point, points[i - 1], points[i]) <= HitDistance)
            {
                return true;
            }
        }
        return false;
    }

    private static void DrawArrowHead(DrawingContext context, IPen pen, (double X, double Y) from, (double X, double Y) to)
    {
        double dx = to.X - from.X;
        double dy = to.Y - from.Y;
        double length = Math.Sqrt(dx * dx + dy * dy);
        if (length < 1)
        {
            return;
        }

        // Unit vector along the last segment and its normal.
        double ux = dx / length;
        double uy = dy / length;
        var tip = ToPoint(to);
        var left = new Point(to.X - ux * ArrowLength - uy * ArrowHalfWidth, to.Y - uy * ArrowLength + ux * ArrowHalfWidth);
        var right = new Point(to.X - ux * ArrowLength + uy * ArrowHalfWidth, to.Y - uy * ArrowLength - ux * ArrowHalfWidth);

        var arrow = new StreamGeometry();
        using (StreamGeometryContext figure = arrow.Open())
        {
            figure.BeginFigure(tip, true);
            figure.LineTo(left);
            figure.LineTo(right);
            figure.EndFigure(true);
        }
        context.DrawGeometry(pen.Brush, null, arrow);
    }

    private FormattedText? CreateLabel()
    {
        if (string.IsNullOrWhiteSpace(Label))
        {
            return null;
        }
        return new FormattedText(Label, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            Typeface.Default, 12, Brushes.Black);
    }

    /// <summary>The label is centered on the middle segment of the route.</summary>
    private static Rect GetLabelRect(FormattedText label, IReadOnlyList<(double X, double Y)> points)
    {
        int segment = (points.Count - 1) / 2;
        double centerX = (points[segment].X + points[segment + 1].X) / 2;
        double centerY = (points[segment].Y + points[segment + 1].Y) / 2;
        return new Rect(centerX - label.Width / 2, centerY - label.Height / 2, label.Width, label.Height);
    }

    private static double DistanceToSegment(Point point, (double X, double Y) a, (double X, double Y) b)
    {
        double dx = b.X - a.X;
        double dy = b.Y - a.Y;
        double lengthSquared = dx * dx + dy * dy;
        double t = lengthSquared == 0
            ? 0
            : Math.Clamp(((point.X - a.X) * dx + (point.Y - a.Y) * dy) / lengthSquared, 0, 1);
        double nearestX = a.X + t * dx;
        double nearestY = a.Y + t * dy;
        return Math.Sqrt((point.X - nearestX) * (point.X - nearestX) + (point.Y - nearestY) * (point.Y - nearestY));
    }

    private static Point ToPoint((double X, double Y) point) => new(point.X, point.Y);
}
