using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using HSMCFGComparer.Models;

namespace HSMCFGComparer.ViewModels;

/// <summary>
/// View model of a directed connection. Computes the route (list of points) between the outlines
/// of the connected elements and updates it when an element moves.
/// </summary>
public partial class EdgeViewModel : ObservableObject
{
    /// <summary>Distance between parallel detour routes in pixels.</summary>
    private const double DetourDistance = 30;

    private bool _isAttached;
    private int _routeIndex;

    /// <summary>Bend points loaded from a file (e.g. drawn in draw.io); they stay fixed like in draw.io.</summary>
    private readonly List<(double X, double Y)> _fixedWaypoints;

    public EdgeViewModel(FlowEdge model, NodeViewModel? source, NodeViewModel? target)
    {
        Model = model;
        Source = source;
        Target = target;
        _fixedWaypoints = model.Waypoints.ToList();
    }

    public FlowEdge Model { get; }
    public NodeViewModel? Source { get; }
    public NodeViewModel? Target { get; }

    /// <summary>Edges that are not attached to two elements cannot be drawn.</summary>
    public bool IsDrawable => Source is not null && Target is not null;

    public string Label
    {
        get => Model.Label;
        set => SetProperty(Model.Label, value, Model, (edge, label) => edge.Label = label);
    }

    [ObservableProperty]
    private bool _isSelected;

    /// <summary>
    /// 0 for the first connection between two elements (straight line); 1, 2, … for further
    /// connections between the same two elements, which are drawn as separate right-angled detours.
    /// </summary>
    public int RouteIndex
    {
        get => _routeIndex;
        set
        {
            if (SetProperty(ref _routeIndex, value))
            {
                UpdateGeometry();
            }
        }
    }

    /// <summary>Points of the route from the source outline to the target outline.</summary>
    [ObservableProperty]
    private IReadOnlyList<(double X, double Y)> _points = [];

    /// <summary>Starts following the connected elements (called when the edge is added to the editor).</summary>
    public void Attach()
    {
        if (_isAttached) return;
        _isAttached = true;
        if (Source is not null) Source.PropertyChanged += OnNodePropertyChanged;
        if (Target is not null) Target.PropertyChanged += OnNodePropertyChanged;
        UpdateGeometry();
    }

    /// <summary>Stops following the connected elements (called when the edge is removed).</summary>
    public void Detach()
    {
        if (!_isAttached) return;
        _isAttached = false;
        if (Source is not null) Source.PropertyChanged -= OnNodePropertyChanged;
        if (Target is not null) Target.PropertyChanged -= OnNodePropertyChanged;
    }

    private void OnNodePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(NodeViewModel.X) or nameof(NodeViewModel.Y))
        {
            UpdateGeometry();
        }
    }

    private void UpdateGeometry()
    {
        if (Source is null || Target is null)
        {
            return;
        }
        if (_fixedWaypoints.Count > 0)
        {
            // Route through the loaded bend points; the model already contains them.
            Points = FixedRoute(Source, Target, _fixedWaypoints);
            return;
        }

        Points = RouteIndex == 0 ? StraightRoute(Source, Target) : DetourRoute(Source, Target, RouteIndex);

        // Store the bend points in the model, so that the saved file matches the display.
        Model.Waypoints.Clear();
        for (int i = 1; i < Points.Count - 1; i++)
        {
            Model.Waypoints.Add(Points[i]);
        }
    }

    /// <summary>Line from the source outline through the fixed bend points to the target outline.</summary>
    private static IReadOnlyList<(double X, double Y)> FixedRoute(NodeViewModel source, NodeViewModel target,
        IReadOnlyList<(double X, double Y)> waypoints)
    {
        var points = new List<(double X, double Y)> { source.BoundaryPointToward(waypoints[0].X, waypoints[0].Y) };
        points.AddRange(waypoints);
        points.Add(target.BoundaryPointToward(waypoints[^1].X, waypoints[^1].Y));
        return points;
    }

    /// <summary>Straight line between the centers, cut at the outlines of both shapes.</summary>
    private static IReadOnlyList<(double X, double Y)> StraightRoute(NodeViewModel source, NodeViewModel target)
    {
        (double X, double Y) start = source.BoundaryPointToward(CenterX(target), CenterY(target));
        (double X, double Y) end = target.BoundaryPointToward(CenterX(source), CenterY(source));
        return [start, end];
    }

    /// <summary>
    /// Right-angled detour beside the two elements (left/right if they are above each other,
    /// above/below if they are next to each other). Odd indices use the left/upper side,
    /// even indices the right/lower side; each further pair lies 30 px further out.
    /// </summary>
    private static IReadOnlyList<(double X, double Y)> DetourRoute(NodeViewModel source, NodeViewModel target, int routeIndex)
    {
        double offset = DetourDistance * ((routeIndex + 1) / 2);
        bool firstSide = routeIndex % 2 == 1;
        double sourceX = CenterX(source), sourceY = CenterY(source);
        double targetX = CenterX(target), targetY = CenterY(target);

        bool aboveEachOther = Math.Abs(targetY - sourceY) >= Math.Abs(targetX - sourceX);
        if (aboveEachOther)
        {
            double x = firstSide
                ? Math.Min(source.X, target.X) - offset
                : Math.Max(source.X + source.Width, target.X + target.Width) + offset;
            return
            [
                source.BoundaryPointToward(x, sourceY),
                (x, sourceY),
                (x, targetY),
                target.BoundaryPointToward(x, targetY)
            ];
        }

        double y = firstSide
            ? Math.Min(source.Y, target.Y) - offset
            : Math.Max(source.Y + source.Height, target.Y + target.Height) + offset;
        return
        [
            source.BoundaryPointToward(sourceX, y),
            (sourceX, y),
            (targetX, y),
            target.BoundaryPointToward(targetX, y)
        ];
    }

    private static double CenterX(NodeViewModel node) => node.X + node.Width / 2;
    private static double CenterY(NodeViewModel node) => node.Y + node.Height / 2;
}
