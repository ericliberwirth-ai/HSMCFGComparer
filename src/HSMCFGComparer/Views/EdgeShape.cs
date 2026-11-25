using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Rendering;

namespace HSMCFGComparer.Views;

/// <summary>
/// Draws a connection as a straight line with an arrow head and a label in the middle.
/// Only clicks near the line (or on the label) hit the control.
/// </summary>
public class EdgeShape : Control, ICustomHitTest
{
    public static readonly StyledProperty<double> X1Property = AvaloniaProperty.Register<EdgeShape, double>(nameof(X1));
    public static readonly StyledProperty<double> Y1Property = AvaloniaProperty.Register<EdgeShape, double>(nameof(Y1));
    public static readonly StyledProperty<double> X2Property = AvaloniaProperty.Register<EdgeShape, double>(nameof(X2));
    public static readonly StyledProperty<double> Y2Property = AvaloniaProperty.Register<EdgeShape, double>(nameof(Y2));
    public static readonly StyledProperty<string?> LabelProperty = AvaloniaProperty.Register<EdgeShape, string?>(nameof(Label));
    public static readonly StyledProperty<bool> IsSelectedProperty = AvaloniaProperty.Register<EdgeShape, bool>(nameof(IsSelected));

    private const double ArrowLength = 10;
    private const double ArrowHalfWidth = 5;
    private const double HitDistance = 5;

    private static readonly IPen NormalPen = new Pen(new SolidColorBrush(Color.FromRgb(0x33, 0x33, 0x33)), 1.5);
    private static readonly IPen SelectedPen = new Pen(new SolidColorBrush(Color.FromRgb(0x1E, 0x88, 0xE5)), 2.5);

    static EdgeShape()
    {
        AffectsRender<EdgeShape>(X1Property, Y1Property, X2Property, Y2Property, LabelProperty, IsSelectedProperty);
    }

    public double X1 { get => GetValue(X1Property); set => SetValue(X1Property, value); }
    public double Y1 { get => GetValue(Y1Property); set => SetValue(Y1Property, value); }
    public double X2 { get => GetValue(X2Property); set => SetValue(X2Property, value); }
    public double Y2 { get => GetValue(Y2Property); set => SetValue(Y2Property, value); }
    public string? Label { get => GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public bool IsSelected { get => GetValue(IsSelectedProperty); set => SetValue(IsSelectedProperty, value); }

    public override void Render(DrawingContext context)
    {
        var start = new Point(X1, Y1);
        var end = new Point(X2, Y2);
        double length = Math.Sqrt((X2 - X1) * (X2 - X1) + (Y2 - Y1) * (Y2 - Y1));
        if (length < 1)
        {
            return;
        }

        IPen pen = IsSelected ? SelectedPen : NormalPen;
        context.DrawLine(pen, start, end);

        // Arrow head at the end point: unit vector along the line and its normal.
        double ux = (X2 - X1) / length;
        double uy = (Y2 - Y1) / length;
        var left = new Point(X2 - ux * ArrowLength - uy * ArrowHalfWidth, Y2 - uy * ArrowLength + ux * ArrowHalfWidth);
        var right = new Point(X2 - ux * ArrowLength + uy * ArrowHalfWidth, Y2 - uy * ArrowLength - ux * ArrowHalfWidth);
        var arrow = new StreamGeometry();
        using (StreamGeometryContext figure = arrow.Open())
        {
            figure.BeginFigure(end, true);
            figure.LineTo(left);
            figure.LineTo(right);
            figure.EndFigure(true);
        }
        context.DrawGeometry(pen.Brush, null, arrow);

        FormattedText? label = CreateLabel();
        if (label is not null)
        {
            Rect labelRect = GetLabelRect(label);
            context.FillRectangle(Brushes.White, labelRect);
            context.DrawText(label, labelRect.TopLeft);
        }
    }

    /// <summary>True if the point is near the line or on the label.</summary>
    public bool HitTest(Point point)
    {
        FormattedText? label = CreateLabel();
        if (label is not null && GetLabelRect(label).Contains(point))
        {
            return true;
        }
        return DistanceToLine(point) <= HitDistance;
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

    private Rect GetLabelRect(FormattedText label)
    {
        double centerX = (X1 + X2) / 2;
        double centerY = (Y1 + Y2) / 2;
        return new Rect(centerX - label.Width / 2, centerY - label.Height / 2, label.Width, label.Height);
    }

    private double DistanceToLine(Point point)
    {
        double dx = X2 - X1;
        double dy = Y2 - Y1;
        double lengthSquared = dx * dx + dy * dy;
        if (lengthSquared == 0)
        {
            return double.MaxValue;
        }

        // Projection of the point onto the segment, limited to [0, 1].
        double t = Math.Clamp(((point.X - X1) * dx + (point.Y - Y1) * dy) / lengthSquared, 0, 1);
        double nearestX = X1 + t * dx;
        double nearestY = Y1 + t * dy;
        return Math.Sqrt((point.X - nearestX) * (point.X - nearestX) + (point.Y - nearestY) * (point.Y - nearestY));
    }
}
