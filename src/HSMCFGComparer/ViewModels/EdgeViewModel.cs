using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using HSMCFGComparer.Models;

namespace HSMCFGComparer.ViewModels;

/// <summary>
/// View model of a directed connection. Computes the start and end point on the outlines
/// of the connected elements and updates them when an element moves.
/// </summary>
public partial class EdgeViewModel : ObservableObject
{
    public EdgeViewModel(FlowEdge model, NodeViewModel? source, NodeViewModel? target)
    {
        Model = model;
        Source = source;
        Target = target;
        if (Source is not null) Source.PropertyChanged += OnNodePropertyChanged;
        if (Target is not null) Target.PropertyChanged += OnNodePropertyChanged;
        UpdateGeometry();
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

    [ObservableProperty] private double _x1;
    [ObservableProperty] private double _y1;
    [ObservableProperty] private double _x2;
    [ObservableProperty] private double _y2;

    /// <summary>Stops listening to the connected elements (called when the edge is removed).</summary>
    public void Detach()
    {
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

        // Straight line between the centers, cut at the outlines of both shapes.
        (double startX, double startY) =
            Source.BoundaryPointToward(Target.X + Target.Width / 2, Target.Y + Target.Height / 2);
        (double endX, double endY) =
            Target.BoundaryPointToward(Source.X + Source.Width / 2, Source.Y + Source.Height / 2);
        X1 = startX;
        Y1 = startY;
        X2 = endX;
        Y2 = endY;
    }
}
