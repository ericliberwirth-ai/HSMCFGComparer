using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HSMCFGComparer.Models;

namespace HSMCFGComparer.ViewModels;

/// <summary>
/// View model of the flow chart (PAP) editor: elements, connections, selection, text field, zoom
/// and undo/redo. All changes are applied to the FlowChart model, so it can be saved at any time.
/// </summary>
public partial class PapEditorViewModel : ObservableObject
{
    /// <summary>Grid size in pixels; elements snap to this grid when dropped.</summary>
    public const double GridSize = 10;

    private const double MinZoom = 0.25;
    private const double MaxZoom = 3.0;
    private const double ZoomStep = 0.25;
    private const double MinCanvasSize = 2000;
    private const double CanvasMargin = 400;
    private const double ArrangeSpacing = 40;

    private readonly UndoRedo.UndoStack _undoStack = new();

    public PapEditorViewModel()
    {
        _undoStack.Changed += (_, _) =>
        {
            UndoCommand.NotifyCanExecuteChanged();
            RedoCommand.NotifyCanExecuteChanged();
        };
    }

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

    /// <summary>
    /// Shows a loaded flow chart. If elements have negative coordinates, all elements are arranged
    /// below each other in the middle of the visible area and true is returned (the caller shows a message).
    /// </summary>
    public bool Load(string path, FlowChart flowChart)
    {
        bool hasNegativeCoordinates = flowChart.Nodes.Any(n => n.X < 0 || n.Y < 0);
        if (hasNegativeCoordinates)
        {
            ArrangeBelowEachOther(flowChart);
        }

        SetContent(path, flowChart);
        IsModified = hasNegativeCoordinates; // the positions differ from the file
        return hasNegativeCoordinates;
    }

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
        double x = Math.Max(0, Snap(VisibleCenterX - width / 2));
        double y = Math.Max(0, Snap(VisibleCenterY - height / 2));

        // Place it with an offset if another element already lies there.
        for (int attempt = 0; attempt < 50 && Nodes.Any(n => Overlaps(n, x, y, width, height)); attempt++)
        {
            x += 2 * GridSize;
            y += 2 * GridSize;
        }

        var node = new NodeViewModel(new FlowNode
        {
            Id = NextFreeId("n"),
            Kind = kind,
            Text = kind switch { NodeKind.Start => "Start", NodeKind.End => "Ende", _ => "" },
            X = x,
            Y = y,
            Width = width,
            Height = height
        });
        _undoStack.Execute(new UndoRedo.AddNodeCommand(this, node));
        SelectNode(node);
    }

    /// <summary>Deletes the selected element (including its connections) or the selected connection.</summary>
    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void DeleteSelection()
    {
        if (!HasSelection) return;
        _undoStack.Execute(new UndoRedo.DeleteSelectionCommand(this, SelectedNode, SelectedEdge));
    }

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo() => _undoStack.Undo();

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo() => _undoStack.Redo();

    private bool CanUndo() => _undoStack.CanUndo;
    private bool CanRedo() => _undoStack.CanRedo;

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

    /// <summary>Moves an element freely while it is dragged (no snapping yet).</summary>
    public void MoveNode(NodeViewModel node, double x, double y)
    {
        node.X = Math.Max(0, x);
        node.Y = Math.Max(0, y);
    }

    /// <summary>
    /// Called when the mouse button is released: the element snaps to the grid and the
    /// whole drag operation becomes one undo step.
    /// </summary>
    public void CompleteMove(NodeViewModel node, double startX, double startY)
    {
        double newX = Math.Max(0, Snap(node.X));
        double newY = Math.Max(0, Snap(node.Y));
        if (newX == startX && newY == startY)
        {
            SetNodePosition(node, startX, startY, markModified: false);
            return;
        }
        _undoStack.Execute(new UndoRedo.MoveNodeCommand(this, node, startX, startY, newX, newY));
    }

    /// <summary>Creates a directed connection from source to target and selects it.</summary>
    public void Connect(NodeViewModel source, NodeViewModel target)
    {
        if (source == target)
        {
            return;
        }

        var edge = new EdgeViewModel(
            new FlowEdge { Id = NextFreeId("e"), SourceId = source.Id, TargetId = target.Id },
            source, target);
        _undoStack.Execute(new UndoRedo.AddEdgeCommand(this, edge));
        SelectEdge(edge);
    }

    /// <summary>Returns the topmost element at the given canvas position, or null.</summary>
    public NodeViewModel? FindNodeAt(double x, double y) => Nodes.LastOrDefault(n => n.Contains(x, y));

    /// <summary>Zooms in (direction &gt; 0) or out (direction &lt; 0), e.g. with the mouse wheel.</summary>
    public void ZoomBy(int direction)
    {
        if (direction > 0 && CanZoomIn()) ZoomIn();
        if (direction < 0 && CanZoomOut()) ZoomOut();
    }

    /// <summary>
    /// Applies the text field to the selected element or connection
    /// (on Enter or when the text field loses focus). One change is one undo step.
    /// </summary>
    public void CommitText()
    {
        string text = EditText.Replace("\r\n", "\n").Replace('\r', '\n').Trim();
        string? oldText = SelectedNode?.Text ?? SelectedEdge?.Label;
        if (oldText is null || oldText == text)
        {
            return;
        }
        _undoStack.Execute(new UndoRedo.ChangeTextCommand(this, SelectedNode, SelectedEdge, oldText, text));
    }

    // ---------- Operations used by the undoable commands ----------

    internal void InsertNode(NodeViewModel node, int index)
    {
        FlowChart.Nodes.Insert(index, node.Model);
        Nodes.Insert(index, node);
        AfterChange();
    }

    /// <summary>Removes an element and returns its former position in the list.</summary>
    internal int RemoveNode(NodeViewModel node)
    {
        if (SelectedNode == node) ResetSelection();
        int index = Nodes.IndexOf(node);
        Nodes.RemoveAt(index);
        FlowChart.Nodes.RemoveAt(index);
        AfterChange();
        return index;
    }

    internal void InsertEdge(EdgeViewModel edge, int index)
    {
        FlowChart.Edges.Insert(index, edge.Model);
        Edges.Insert(index, edge);
        edge.Attach();
        UpdateEdgeRoutes();
        AfterChange();
    }

    /// <summary>Removes a connection and returns its former position in the list.</summary>
    internal int RemoveEdge(EdgeViewModel edge)
    {
        if (SelectedEdge == edge) ResetSelection();
        edge.Detach();
        int index = Edges.IndexOf(edge);
        Edges.RemoveAt(index);
        FlowChart.Edges.RemoveAt(index);
        UpdateEdgeRoutes();
        AfterChange();
        return index;
    }

    internal void SetNodePosition(NodeViewModel node, double x, double y, bool markModified = true)
    {
        node.X = x;
        node.Y = y;
        if (markModified) AfterChange();
    }

    internal void SetText(NodeViewModel? node, EdgeViewModel? edge, string text)
    {
        if (node is not null) node.Text = text;
        if (edge is not null) edge.Label = text;
        // Keep the text field in sync if the changed object is selected.
        if ((node is not null && node == SelectedNode) || (edge is not null && edge == SelectedEdge))
        {
            EditText = text;
        }
        AfterChange();
    }

    // ---------- Helpers ----------

    private void SetSelection(NodeViewModel? node, EdgeViewModel? edge)
    {
        // A pending change in the text field belongs to the previous selection.
        CommitText();
        ResetSelection();

        SelectedNode = node;
        SelectedEdge = node is null ? edge : null;
        if (SelectedNode is not null) SelectedNode.IsSelected = true;
        if (SelectedEdge is not null) SelectedEdge.IsSelected = true;
        EditText = SelectedNode?.Text ?? SelectedEdge?.Label ?? "";
        NotifySelectionChanged();
    }

    /// <summary>Clears the selection without applying the text field.</summary>
    private void ResetSelection()
    {
        if (SelectedNode is not null) SelectedNode.IsSelected = false;
        if (SelectedEdge is not null) SelectedEdge.IsSelected = false;
        SelectedNode = null;
        SelectedEdge = null;
        EditText = "";
        NotifySelectionChanged();
    }

    private void NotifySelectionChanged()
    {
        OnPropertyChanged(nameof(SelectedNode));
        OnPropertyChanged(nameof(SelectedEdge));
        OnPropertyChanged(nameof(HasSelection));
        DeleteSelectionCommand.NotifyCanExecuteChanged();
    }

    private void SetContent(string? path, FlowChart flowChart)
    {
        ResetSelection();
        foreach (EdgeViewModel edge in Edges)
        {
            edge.Detach();
        }
        Nodes.Clear();
        Edges.Clear();
        _undoStack.Clear();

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
            var edge = new EdgeViewModel(model, source, target);
            Edges.Add(edge);
            edge.Attach();
        }
        UpdateEdgeRoutes();

        IsModified = false;
        Zoom = 1.0;
        UpdateCanvasSize();
        OnPropertyChanged(nameof(FlowChart));
        OnPropertyChanged(nameof(HeaderText));
    }

    private void AfterChange()
    {
        IsModified = true;
        UpdateCanvasSize();
    }

    /// <summary>
    /// Numbers the connections between the same two elements (in either direction):
    /// the first is drawn straight, all further ones as separate right-angled detours.
    /// </summary>
    private void UpdateEdgeRoutes()
    {
        var countPerPair = new Dictionary<(string, string), int>();
        foreach (EdgeViewModel edge in Edges)
        {
            if (edge.Source is null || edge.Target is null)
            {
                continue;
            }
            (string, string) pair = string.CompareOrdinal(edge.Source.Id, edge.Target.Id) <= 0
                ? (edge.Source.Id, edge.Target.Id)
                : (edge.Target.Id, edge.Source.Id);
            int index = countPerPair.GetValueOrDefault(pair);
            edge.RouteIndex = index;
            countPerPair[pair] = index + 1;
        }
    }

    /// <summary>
    /// Places all elements below each other, centered in the visible area
    /// (used when a file contains negative coordinates).
    /// </summary>
    private void ArrangeBelowEachOther(FlowChart flowChart)
    {
        double y = ArrangeSpacing;
        foreach (FlowNode node in flowChart.Nodes)
        {
            node.X = Math.Max(0, Snap(VisibleCenterX - node.Width / 2));
            node.Y = Snap(y);
            y += node.Height + ArrangeSpacing;
        }
    }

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
