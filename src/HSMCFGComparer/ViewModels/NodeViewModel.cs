using CommunityToolkit.Mvvm.ComponentModel;
using HSMCFGComparer.Models;

namespace HSMCFGComparer.ViewModels;

/// <summary>
/// View model of a single flow chart element. Changes are written directly to the underlying FlowNode.
/// </summary>
public partial class NodeViewModel : ObservableObject
{
    public NodeViewModel(FlowNode model)
    {
        Model = model;
    }

    public FlowNode Model { get; }

    public string Id => Model.Id;
    public NodeKind Kind => Model.Kind;
    public double Width => Model.Width;
    public double Height => Model.Height;

    public double X
    {
        get => Model.X;
        set => SetProperty(Model.X, value, Model, (node, x) => node.X = x);
    }

    public double Y
    {
        get => Model.Y;
        set => SetProperty(Model.Y, value, Model, (node, y) => node.Y = y);
    }

    public string Text
    {
        get => Model.Text;
        set => SetProperty(Model.Text, value, Model, (node, text) => node.Text = text);
    }

    [ObservableProperty]
    private bool _isSelected;

    /// <summary>True if the last comparison found this element to be deviating (shown in red).</summary>
    [ObservableProperty]
    private bool _isMarked;

    // Used by the view to choose the shape (ISO 5807)
    public bool IsStartOrEnd => Kind is NodeKind.Start or NodeKind.End;
    public bool IsProcess => Kind == NodeKind.Process;
    public bool IsDecision => Kind == NodeKind.Decision;
    public bool IsInputOutput => Kind == NodeKind.InputOutput;

    /// <summary>True if the point lies inside the bounding box of the element.</summary>
    public bool Contains(double x, double y) =>
        x >= X && x <= X + Width && y >= Y && y <= Y + Height;

    /// <summary>
    /// True if the point lies on the outline of the shape (within the tolerance in pixels).
    /// Connections are dragged out from the outline.
    /// </summary>
    public bool IsNearOutline(double x, double y, double tolerance)
    {
        if (x == X + Width / 2 && y == Y + Height / 2)
        {
            return false; // exact center: no direction to the outline
        }
        (double outlineX, double outlineY) = BoundaryPointToward(x, y);
        double dx = x - outlineX;
        double dy = y - outlineY;
        return Math.Sqrt(dx * dx + dy * dy) <= tolerance;
    }

    /// <summary>
    /// Returns the point on the outline of the shape that lies on the straight line
    /// from the center of the element towards the given point. Used to attach edges.
    /// </summary>
    public (double X, double Y) BoundaryPointToward(double targetX, double targetY)
    {
        double halfWidth = Width / 2;
        double halfHeight = Height / 2;
        double centerX = X + halfWidth;
        double centerY = Y + halfHeight;
        double dx = targetX - centerX;
        double dy = targetY - centerY;
        if ((dx == 0 && dy == 0) || halfWidth <= 0 || halfHeight <= 0)
        {
            return (centerX, centerY);
        }

        // Factor t so that (center + t * direction) lies on the outline.
        double t = Kind switch
        {
            NodeKind.Start or NodeKind.End =>
                1 / Math.Sqrt(dx * dx / (halfWidth * halfWidth) + dy * dy / (halfHeight * halfHeight)),
            NodeKind.Decision =>
                1 / (Math.Abs(dx) / halfWidth + Math.Abs(dy) / halfHeight),
            _ => Math.Min(
                dx == 0 ? double.MaxValue : halfWidth / Math.Abs(dx),
                dy == 0 ? double.MaxValue : halfHeight / Math.Abs(dy))
        };
        return (centerX + t * dx, centerY + t * dy);
    }
}
