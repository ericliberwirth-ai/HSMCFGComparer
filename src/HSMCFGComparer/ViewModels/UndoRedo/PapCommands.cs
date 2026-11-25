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

/// <summary>Moves an element; one drag operation is one step.</summary>
public sealed class MoveNodeCommand(
    PapEditorViewModel editor, NodeViewModel node,
    double oldX, double oldY, double newX, double newY) : IUndoableCommand
{
    public string Description => "Element verschieben";
    public void Execute() => editor.SetNodePosition(node, newX, newY);
    public void Undo() => editor.SetNodePosition(node, oldX, oldY);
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
/// Deletes the selected element together with its connections, or the selected connection.
/// Positions in the lists are remembered so that undo restores the original order.
/// </summary>
public sealed class DeleteSelectionCommand : IUndoableCommand
{
    private readonly PapEditorViewModel _editor;
    private readonly NodeViewModel? _node;
    private readonly List<EdgeViewModel> _edges;
    private readonly List<(EdgeViewModel Edge, int Index)> _removedEdges = new();
    private int _nodeIndex;

    public DeleteSelectionCommand(PapEditorViewModel editor, NodeViewModel? node, EdgeViewModel? edge)
    {
        _editor = editor;
        _node = node;
        _edges = node is not null
            ? editor.Edges.Where(e => e.Source == node || e.Target == node).ToList()
            : edge is not null ? [edge] : [];
    }

    public string Description => "Auswahl löschen";

    public void Execute()
    {
        _removedEdges.Clear();
        foreach (EdgeViewModel edge in _edges)
        {
            _removedEdges.Add((edge, _editor.RemoveEdge(edge)));
        }
        if (_node is not null)
        {
            _nodeIndex = _editor.RemoveNode(_node);
        }
    }

    public void Undo()
    {
        if (_node is not null)
        {
            _editor.InsertNode(_node, _nodeIndex);
        }
        // Reinsert in reverse order of removal so that every index is valid again.
        for (int i = _removedEdges.Count - 1; i >= 0; i--)
        {
            _editor.InsertEdge(_removedEdges[i].Edge, _removedEdges[i].Index);
        }
    }
}
