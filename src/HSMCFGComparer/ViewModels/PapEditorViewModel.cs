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
    private const double MinCanvasSize = 4000;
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
    public double VisibleCenterX { get; set; } = MinCanvasSize / 2;
    public double VisibleCenterY { get; set; } = MinCanvasSize / 2;

    /// <summary>
    /// Canvas point the view should show in its center after a new or loaded flow chart:
    /// the middle of the sheet for a new one, so that it can be drawn in all directions.
    /// </summary>
    public double HomeX { get; private set; } = MinCanvasSize / 2;
    public double HomeY { get; private set; } = MinCanvasSize / 2;

    /// <summary>Raised when the view should scroll to (HomeX, HomeY).</summary>
    public event EventHandler? CenterViewRequested;

    /// <summary>Raised whenever the flow chart is changed or replaced (the last comparison result is then outdated).</summary>
    public event EventHandler? ContentChanged;

    /// <summary>
    /// Content of the text field below the drawing area. Typing updates the selected element
    /// immediately; the change becomes one undo step when it is applied (Enter / leaving the field).
    /// </summary>
    [ObservableProperty]
    private string _editText = "";

    /// <summary>Text of the selected object before editing started (old value for the undo step).</summary>
    private string _textBeforeEdit = "";

    /// <summary>True while EditText is set by the view model itself (not by typing).</summary>
    private bool _isSyncingEditText;

    // Selected elements and connections (several can be selected with a selection box).
    private readonly List<NodeViewModel> _selectedNodes = new();
    private readonly List<EdgeViewModel> _selectedEdges = new();

    // Start positions of the selected elements while they are dragged.
    private readonly List<(NodeViewModel Node, double X, double Y)> _moveStart = new();

    public IReadOnlyList<NodeViewModel> SelectedNodes => _selectedNodes;
    public IReadOnlyList<EdgeViewModel> SelectedEdges => _selectedEdges;

    /// <summary>The selected element if exactly one element (and nothing else) is selected.</summary>
    public NodeViewModel? SelectedNode => _selectedNodes.Count == 1 && _selectedEdges.Count == 0 ? _selectedNodes[0] : null;

    /// <summary>The selected connection if exactly one connection (and nothing else) is selected.</summary>
    public EdgeViewModel? SelectedEdge => _selectedEdges.Count == 1 && _selectedNodes.Count == 0 ? _selectedEdges[0] : null;

    public bool HasSelection => _selectedNodes.Count > 0 || _selectedEdges.Count > 0;

    /// <summary>The text field can only be used when exactly one object is selected.</summary>
    public bool CanEditText => SelectedNode is not null || SelectedEdge is not null;

    /// <summary>Starts with an empty, unsaved flow chart.</summary>
    public void New()
    {
        SetContent(null, new FlowChart());
        RequestCenterView(MinCanvasSize / 2, MinCanvasSize / 2);
    }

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

        // Show the middle of the loaded diagram.
        if (flowChart.Nodes.Count > 0)
        {
            RequestCenterView(
                (flowChart.Nodes.Min(n => n.X) + flowChart.Nodes.Max(n => n.X + n.Width)) / 2,
                (flowChart.Nodes.Min(n => n.Y) + flowChart.Nodes.Max(n => n.Y + n.Height)) / 2);
        }
        else
        {
            RequestCenterView(MinCanvasSize / 2, MinCanvasSize / 2);
        }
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
        CommitText();
        _undoStack.Execute(new UndoRedo.DeleteSelectionCommand(this, _selectedNodes.ToList(), _selectedEdges.ToList()));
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

    public void SelectNode(NodeViewModel node) => SetSelection([node], []);
    public void SelectEdge(EdgeViewModel edge) => SetSelection([], [edge]);
    public void ClearSelection() => SetSelection([], []);

    /// <summary>
    /// Selects all elements and connections that lie completely inside the rectangle
    /// (selection box drawn with the left mouse button).
    /// </summary>
    public void SelectInRectangle(double x1, double y1, double x2, double y2)
    {
        double left = Math.Min(x1, x2), right = Math.Max(x1, x2);
        double top = Math.Min(y1, y2), bottom = Math.Max(y1, y2);
        bool Inside(double x, double y) => x >= left && x <= right && y >= top && y <= bottom;

        SetSelection(
            Nodes.Where(n => Inside(n.X, n.Y) && Inside(n.X + n.Width, n.Y + n.Height)).ToList(),
            Edges.Where(e => e.IsDrawable && e.Points.All(p => Inside(p.X, p.Y))).ToList());
    }

    /// <summary>Remembers the start positions of all selected elements before dragging.</summary>
    public void BeginMove()
    {
        _moveStart.Clear();
        _moveStart.AddRange(_selectedNodes.Select(n => (n, n.X, n.Y)));
    }

    /// <summary>Moves all selected elements freely by the given distance while dragging (no snapping yet).</summary>
    public void MoveSelectionBy(double dx, double dy)
    {
        if (_moveStart.Count == 0) return;
        // Keep all elements inside the drawing area.
        dx = Math.Max(dx, -_moveStart.Min(m => m.X));
        dy = Math.Max(dy, -_moveStart.Min(m => m.Y));
        foreach ((NodeViewModel node, double x, double y) in _moveStart)
        {
            node.X = x + dx;
            node.Y = y + dy;
        }
    }

    /// <summary>
    /// Called when the mouse button is released: the elements snap to the grid and the
    /// whole drag operation becomes one undo step.
    /// </summary>
    public void CompleteMove()
    {
        var moves = _moveStart
            .Select(m => (Node: m.Node, OldX: m.X, OldY: m.Y,
                          NewX: Math.Max(0, Snap(m.Node.X)), NewY: Math.Max(0, Snap(m.Node.Y))))
            .ToList();
        _moveStart.Clear();

        if (moves.All(m => m.NewX == m.OldX && m.NewY == m.OldY))
        {
            // Not moved (e.g. a simple click): restore the exact start position.
            foreach (var m in moves) SetNodePosition(m.Node, m.OldX, m.OldY, markModified: false);
            return;
        }
        _undoStack.Execute(new UndoRedo.MoveNodeCommand(this, moves));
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
        if (SelectedNode is null && SelectedEdge is null)
        {
            return;
        }
        string text = NormalizeText(EditText).Trim();
        if (text == _textBeforeEdit)
        {
            // Nothing changed (or only spaces): make sure the element shows the stored text.
            ShowTextLive(_textBeforeEdit);
            return;
        }
        _undoStack.Execute(new UndoRedo.ChangeTextCommand(this, SelectedNode, SelectedEdge, _textBeforeEdit, text));
    }

    partial void OnEditTextChanged(string value)
    {
        if (!_isSyncingEditText)
        {
            // Show the typed text in the element immediately.
            ShowTextLive(NormalizeText(value));
        }
    }

    private void ShowTextLive(string text)
    {
        if (SelectedNode is { } node) node.Text = text;
        else if (SelectedEdge is { } edge) edge.Label = text;
    }

    private static string NormalizeText(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n');

    /// <summary>Sets the text field without treating it as typing.</summary>
    private void SyncEditText(string text)
    {
        _isSyncingEditText = true;
        EditText = text;
        _isSyncingEditText = false;
        _textBeforeEdit = text;
    }

    /// <summary>Marks the deviating elements of a comparison in red (SPEC 6.2).</summary>
    public void Mark(IReadOnlySet<string> nodeIds)
    {
        foreach (NodeViewModel node in Nodes)
        {
            node.IsMarked = nodeIds.Contains(node.Id);
        }
    }

    public void ClearMarks()
    {
        foreach (NodeViewModel node in Nodes)
        {
            node.IsMarked = false;
        }
    }

    /// <summary>Selects the element with the given draw.io id (e.g. when a result message is clicked).</summary>
    public void SelectNodeById(string nodeId)
    {
        NodeViewModel? node = Nodes.FirstOrDefault(n => n.Id == nodeId);
        if (node is not null)
        {
            SelectNode(node);
        }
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
        RemoveFromSelection(node, null);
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
        RemoveFromSelection(null, edge);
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
            SyncEditText(text);
        }
        AfterChange();
    }

    // ---------- Helpers ----------

    private void SetSelection(IReadOnlyList<NodeViewModel> nodes, IReadOnlyList<EdgeViewModel> edges)
    {
        // A pending change in the text field belongs to the previous selection.
        CommitText();
        ResetSelection();

        _selectedNodes.AddRange(nodes);
        _selectedEdges.AddRange(edges);
        foreach (NodeViewModel node in _selectedNodes) node.IsSelected = true;
        foreach (EdgeViewModel edge in _selectedEdges) edge.IsSelected = true;
        SyncEditText(SelectedNode?.Text ?? SelectedEdge?.Label ?? "");
        NotifySelectionChanged();
    }

    /// <summary>Clears the selection without applying the text field.</summary>
    private void ResetSelection()
    {
        foreach (NodeViewModel node in _selectedNodes) node.IsSelected = false;
        foreach (EdgeViewModel edge in _selectedEdges) edge.IsSelected = false;
        _selectedNodes.Clear();
        _selectedEdges.Clear();
        SyncEditText("");
        NotifySelectionChanged();
    }

    /// <summary>Removes a deleted object from the selection (without applying the text field).</summary>
    private void RemoveFromSelection(NodeViewModel? node, EdgeViewModel? edge)
    {
        bool removed = (node is not null && _selectedNodes.Remove(node)) | (edge is not null && _selectedEdges.Remove(edge));
        if (!removed) return;
        if (node is not null) node.IsSelected = false;
        if (edge is not null) edge.IsSelected = false;
        SyncEditText(SelectedNode?.Text ?? SelectedEdge?.Label ?? "");
        NotifySelectionChanged();
    }

    private void NotifySelectionChanged()
    {
        OnPropertyChanged(nameof(SelectedNode));
        OnPropertyChanged(nameof(SelectedEdge));
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(CanEditText));
        DeleteSelectionCommand.NotifyCanExecuteChanged();
    }

    private void RequestCenterView(double x, double y)
    {
        HomeX = x;
        HomeY = y;
        CenterViewRequested?.Invoke(this, EventArgs.Empty);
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
        ContentChanged?.Invoke(this, EventArgs.Empty);
    }

    private void AfterChange()
    {
        IsModified = true;
        UpdateCanvasSize();
        // Every change makes the last comparison invalid: remove all marks.
        ClearMarks();
        ContentChanged?.Invoke(this, EventArgs.Empty);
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
