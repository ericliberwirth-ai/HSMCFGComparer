namespace HSMCFGComparer.ViewModels.UndoRedo;

/// <summary>Inserts a new element (palette button).</summary>
public sealed class AddNodeCommand(PapEditorViewModel editor, NodeViewModel node) : IUndoableCommand
{
    public string Description => "Element einfügen";
    public void Execute() => editor.InsertNode(node, editor.Nodes.Count);
    public void Undo() => editor.RemoveNode(node);
}

/// <summary>Inserts a new connection between two elements.</summary>
public sealed class AddEdgeCommand(PapEditorViewModel editor, EdgeViewModel edge) : IUndoableCommand
{
    public string Description => "Verbindung einfügen";
    public void Execute() => editor.InsertEdge(edge, editor.Edges.Count);
    public void Undo() => editor.RemoveEdge(edge);
}

/// <summary>
/// Moves one or more selected elements; one drag operation is one step.
/// </summary>
public sealed class MoveNodeCommand(
    PapEditorViewModel editor,
    IReadOnlyList<(NodeViewModel Node, double OldX, double OldY, double NewX, double NewY)> moves) : IUndoableCommand
{
    public string Description => "Element verschieben";

    public void Execute()
    {
        foreach (var move in moves)
        {
            editor.SetNodePosition(move.Node, move.NewX, move.NewY);
        }
    }

    public void Undo()
    {
        foreach (var move in moves)
        {
            editor.SetNodePosition(move.Node, move.OldX, move.OldY);
        }
    }
}

/// <summary>Changes the text of an element or the label of a connection.</summary>
public sealed class ChangeTextCommand(
    PapEditorViewModel editor, NodeViewModel? node, EdgeViewModel? edge,
    string oldText, string newText) : IUndoableCommand
{
    public string Description => "Text ändern";
    public void Execute() => editor.SetText(node, edge, newText);
    public void Undo() => editor.SetText(node, edge, oldText);
}

/// <summary>
/// Deletes the selected elements together with their connections and the selected connections.
/// Positions in the lists are remembered so that undo restores the original order.
/// </summary>
public sealed class DeleteSelectionCommand : IUndoableCommand
{
    private readonly PapEditorViewModel _editor;
    private readonly List<NodeViewModel> _nodes;
    private readonly List<EdgeViewModel> _edges;
    private readonly List<(NodeViewModel Node, int Index)> _removedNodes = new();
    private readonly List<(EdgeViewModel Edge, int Index)> _removedEdges = new();

    public DeleteSelectionCommand(PapEditorViewModel editor,
        IReadOnlyCollection<NodeViewModel> nodes, IReadOnlyCollection<EdgeViewModel> edges)
    {
        _editor = editor;
        _nodes = nodes.ToList();
        // Selected connections plus all connections of the selected elements.
        _edges = editor.Edges
            .Where(e => edges.Contains(e) || (e.Source is not null && nodes.Contains(e.Source))
                                          || (e.Target is not null && nodes.Contains(e.Target)))
            .ToList();
    }

    public string Description => "Auswahl löschen";

    public void Execute()
    {
        _removedEdges.Clear();
        _removedNodes.Clear();
        foreach (EdgeViewModel edge in _edges)
        {
            _removedEdges.Add((edge, _editor.RemoveEdge(edge)));
        }
        foreach (NodeViewModel node in _nodes)
        {
            _removedNodes.Add((node, _editor.RemoveNode(node)));
        }
    }

    public void Undo()
    {
        // Reinsert in reverse order of removal so that every index is valid again.
        for (int i = _removedNodes.Count - 1; i >= 0; i--)
        {
            _editor.InsertNode(_removedNodes[i].Node, _removedNodes[i].Index);
        }
        for (int i = _removedEdges.Count - 1; i >= 0; i--)
        {
            _editor.InsertEdge(_removedEdges[i].Edge, _removedEdges[i].Index);
        }
    }
}
