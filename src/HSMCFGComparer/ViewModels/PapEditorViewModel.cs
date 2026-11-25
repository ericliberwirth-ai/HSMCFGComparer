using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HSMCFGComparer.Models;

namespace HSMCFGComparer.ViewModels;

/// <summary>
/// View model of the flow chart (PAP) editor: elements, connections, selection, text field and zoom.
/// All changes are applied to the FlowChart model, so it can be saved at any time.
/// </summary>
public partial class PapEditorViewModel : ObservableObject
{
    /// <summary>Grid size in pixels; elements snap to this grid when moved.</summary>
    public const double GridSize = 10;

    private const double MinZoom = 0.25;
    private const double MaxZoom = 3.0;
    private const double ZoomStep = 0.25;
    private const double MinCanvasSize = 2000;
    private const double CanvasMargin = 400;

    public FlowChart FlowChart { get; private set; } = new();

    /// <summary>Full path of the flow chart file, or null if it has not been saved yet.</summary>
    public string? FilePath { get; private set; }

    public ObservableCollection<NodeViewModel> Nodes { get; } = new();
    public ObservableCollection<EdgeViewModel> Edges { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HeaderText))]
    private bool _isModified;

    /// <summary>Header line, e.g. "summe.drawio" or "summe.drawio*" with unsaved changes.</summary>
    public string HeaderText =>
        (FilePath is null ? "unbenannt.drawio" : Path.GetFileName(FilePath)) + (IsModified ? "*" : "");

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ZoomText))]
    [NotifyCanExecuteChangedFor(nameof(ZoomInCommand))]
    [NotifyCanExecuteChangedFor(nameof(ZoomOutCommand))]
    private double _zoom = 1.0;

    public string ZoomText => $"{Zoom * 100:0} %";

    [ObservableProperty] private double _canvasWidth = MinCanvasSize;
    [ObservableProperty] private double _canvasHeight = MinCanvasSize;

    /// <summary>Center of the visible area in canvas coordinates (set by the view, used for new elements).</summary>
    public double VisibleCenterX { get; set; } = 300;
    public double VisibleCenterY { get; set; } = 200;

    /// <summary>Content of the text field below the drawing area.</summary>
    [ObservableProperty]
    private string _editText = "";

    public NodeViewModel? SelectedNode { get; private set; }
    public EdgeViewModel? SelectedEdge { get; private set; }
    public bool HasSelection => SelectedNode is not null || SelectedEdge is not null;

    /// <summary>Starts with an empty, unsaved flow chart.</summary>
    public void New() => SetContent(null, new FlowChart());

    /// <summary>Shows a loaded flow chart.</summary>
    public void Load(string path, FlowChart flowChart) => SetContent(path, flowChart);

    /// <summary>Marks the flow chart as saved under the given path.</summary>
    public void MarkSaved(string path)
    {
        FilePath = path;
        IsModified = false;
        OnPropertyChanged(nameof(HeaderText));
    }

    // ---------- Commands ----------

    /// <summary>Inserts a new element in the middle of the visible area and selects it.</summary>
    [RelayCommand]
    private void AddNode(NodeKind kind)
    {
        (double width, double height) = FlowNode.DefaultSize(kind);
        double x = Snap(VisibleCenterX - width / 2);
        double y = Snap(VisibleCenterY - height / 2);

        // Place it with an offset if another element already lies there.
        for (int attempt = 0; attempt < 50 && Nodes.Any(n => Overlaps(n, x, y, width, height)); attempt++)
        {
            x += 2 * GridSize;
            y += 2 * GridSize;
        }

        var model = new FlowNode
        {
            Id = NextFreeId("n"),
            Kind = kind,
            Text = kind switch { NodeKind.Start => "Start", NodeKind.End => "Ende", _ => "" },
            X = x,
            Y = y,
            Width = width,
            Height = height
        };
        FlowChart.Nodes.Add(model);
        var node = new NodeViewModel(model);
        Nodes.Add(node);

        SelectNode(node);
        SetModified();
        UpdateCanvasSize();
    }

    /// <summary>Deletes the selected element (including its connections) or the selected connection.</summary>
    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void DeleteSelection()
    {
        if (SelectedNode is { } node)
        {
            foreach (EdgeViewModel edge in Edges.Where(e => e.Source == node || e.Target == node).ToList())
            {
                RemoveEdge(edge);
            }
            FlowChart.Nodes.Remove(node.Model);
            Nodes.Remove(node);
        }
        else if (SelectedEdge is { } edge)
        {
            RemoveEdge(edge);
        }
        else
        {
            return;
        }

        SetSelection(null, null);
        SetModified();
    }

    [RelayCommand(CanExecute = nameof(CanZoomIn))]
    private void ZoomIn() => Zoom = Math.Min(MaxZoom, Zoom + ZoomStep);

    [RelayCommand(CanExecute = nameof(CanZoomOut))]
    private void ZoomOut() => Zoom = Math.Max(MinZoom, Zoom - ZoomStep);

    [RelayCommand]
    private void ResetZoom() => Zoom = 1.0;

    private bool CanZoomIn() => Zoom < MaxZoom;
    private bool CanZoomOut() => Zoom > MinZoom;

    // ---------- Methods called by the view (mouse and keyboard interaction) ----------

    public void SelectNode(NodeViewModel node) => SetSelection(node, null);
    public void SelectEdge(EdgeViewModel edge) => SetSelection(null, edge);
    public void ClearSelection() => SetSelection(null, null);

    /// <summary>Moves an element during dragging; the position snaps to the grid.</summary>
    public void MoveNode(NodeViewModel node, double x, double y)
    {
        node.X = Math.Max(0, Snap(x));
        node.Y = Math.Max(0, Snap(y));
        UpdateCanvasSize();
    }

    /// <summary>Called when dragging ends; one drag counts as one change.</summary>
    public void CompleteMove(NodeViewModel node, double startX, double startY)
    {
        if (node.X != startX || node.Y != startY)
        {
            SetModified();
        }
    }

    /// <summary>Creates a directed connection from source to target and selects it.</summary>
    public void Connect(NodeViewModel source, NodeViewModel target)
    {
        if (source == target)
        {
            return;
        }

        var model = new FlowEdge { Id = NextFreeId("e"), SourceId = source.Id, TargetId = target.Id };
        FlowChart.Edges.Add(model);
        var edge = new EdgeViewModel(model, source, target);
        Edges.Add(edge);

        SelectEdge(edge);
        SetModified();
    }

    /// <summary>Returns the topmost element at the given canvas position, or null.</summary>
    public NodeViewModel? FindNodeAt(double x, double y) => Nodes.LastOrDefault(n => n.Contains(x, y));

    /// <summary>Zooms in (direction &gt; 0) or out (direction &lt; 0), e.g. with Ctrl + mouse wheel.</summary>
    public void ZoomBy(int direction)
    {
        if (direction > 0 && CanZoomIn()) ZoomIn();
        if (direction < 0 && CanZoomOut()) ZoomOut();
    }

    /// <summary>
    /// Applies the text field to the selected element or connection
    /// (on Enter or when the text field loses focus).
    /// </summary>
    public void CommitText()
    {
        string text = EditText.Replace("\r\n", "\n").Replace('\r', '\n').Trim();
        if (SelectedNode is { } node && node.Text != text)
        {
            node.Text = text;
            SetModified();
        }
        else if (SelectedEdge is { } edge && edge.Label != text)
        {
            edge.Label = text;
            SetModified();
        }
    }

    // ---------- Helpers ----------

    private void SetSelection(NodeViewModel? node, EdgeViewModel? edge)
    {
        // A pending change in the text field belongs to the previous selection.
        CommitText();

        if (SelectedNode is not null) SelectedNode.IsSelected = false;
        if (SelectedEdge is not null) SelectedEdge.IsSelected = false;

        SelectedNode = node;
        SelectedEdge = node is null ? edge : null;

        if (SelectedNode is not null) SelectedNode.IsSelected = true;
        if (SelectedEdge is not null) SelectedEdge.IsSelected = true;

        EditText = SelectedNode?.Text ?? SelectedEdge?.Label ?? "";
        OnPropertyChanged(nameof(SelectedNode));
        OnPropertyChanged(nameof(SelectedEdge));
        OnPropertyChanged(nameof(HasSelection));
        DeleteSelectionCommand.NotifyCanExecuteChanged();
    }

    private void SetContent(string? path, FlowChart flowChart)
    {
        // Discard the old selection without applying the text field to it.
        SelectedNode = null;
        SelectedEdge = null;
        EditText = "";
        foreach (EdgeViewModel edge in Edges)
        {
            edge.Detach();
        }
        Nodes.Clear();
        Edges.Clear();

        FilePath = path;
        FlowChart = flowChart;

        var nodesById = new Dictionary<string, NodeViewModel>();
        foreach (FlowNode model in flowChart.Nodes)
        {
            var node = new NodeViewModel(model);
            Nodes.Add(node);
            nodesById.TryAdd(model.Id, node);
        }
        foreach (FlowEdge model in flowChart.Edges)
        {
            NodeViewModel? source = model.SourceId is null ? null : nodesById.GetValueOrDefault(model.SourceId);
            NodeViewModel? target = model.TargetId is null ? null : nodesById.GetValueOrDefault(model.TargetId);
            Edges.Add(new EdgeViewModel(model, source, target));
        }

        IsModified = false;
        Zoom = 1.0;
        UpdateCanvasSize();
        OnPropertyChanged(nameof(FlowChart));
        OnPropertyChanged(nameof(HeaderText));
        OnPropertyChanged(nameof(SelectedNode));
        OnPropertyChanged(nameof(SelectedEdge));
        OnPropertyChanged(nameof(HasSelection));
        DeleteSelectionCommand.NotifyCanExecuteChanged();
    }

    private void RemoveEdge(EdgeViewModel edge)
    {
        edge.Detach();
        FlowChart.Edges.Remove(edge.Model);
        Edges.Remove(edge);
    }

    private void SetModified() => IsModified = true;

    /// <summary>Makes the drawing area large enough for all elements (plus a margin).</summary>
    private void UpdateCanvasSize()
    {
        double right = Nodes.Count == 0 ? 0 : Nodes.Max(n => n.X + n.Width);
        double bottom = Nodes.Count == 0 ? 0 : Nodes.Max(n => n.Y + n.Height);
        CanvasWidth = Math.Max(MinCanvasSize, right + CanvasMargin);
        CanvasHeight = Math.Max(MinCanvasSize, bottom + CanvasMargin);
    }

    /// <summary>Returns the first free id of the form prefix + number (e.g. "n1", "e3").</summary>
    private string NextFreeId(string prefix)
    {
        var usedIds = new HashSet<string>(FlowChart.Nodes.Select(n => n.Id).Concat(FlowChart.Edges.Select(e => e.Id)));
        int number = 1;
        while (usedIds.Contains(prefix + number))
        {
            number++;
        }
        return prefix + number;
    }

    private static double Snap(double value) => Math.Round(value / GridSize) * GridSize;

    private static bool Overlaps(NodeViewModel node, double x, double y, double width, double height) =>
        x < node.X + node.Width && node.X < x + width && y < node.Y + node.Height && node.Y < y + height;
}
