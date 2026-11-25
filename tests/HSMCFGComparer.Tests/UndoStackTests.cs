using HSMCFGComparer.Models;
using HSMCFGComparer.ViewModels;
using HSMCFGComparer.ViewModels.UndoRedo;

namespace HSMCFGComparer.Tests;

/// <summary>
/// Test T4: undo and redo of all PAP editor changes, plus the rules of the UndoStack.
/// </summary>
public class UndoStackTests
{
    private static PapEditorViewModel CreateEditor()
    {
        var editor = new PapEditorViewModel { VisibleCenterX = 300, VisibleCenterY = 200 };
        editor.New();
        return editor;
    }

    private static NodeViewModel AddNode(PapEditorViewModel editor, NodeKind kind)
    {
        editor.AddNodeCommand.Execute(kind);
        return editor.Nodes[^1];
    }

    [Fact]
    public void T4_AddNode_UndoAndRedo()
    {
        PapEditorViewModel editor = CreateEditor();
        NodeViewModel node = AddNode(editor, NodeKind.Process);
        Assert.Single(editor.FlowChart.Nodes);

        editor.UndoCommand.Execute(null);
        Assert.Empty(editor.Nodes);
        Assert.Empty(editor.FlowChart.Nodes);

        editor.RedoCommand.Execute(null);
        Assert.Same(node, Assert.Single(editor.Nodes));
        Assert.Same(node.Model, Assert.Single(editor.FlowChart.Nodes));
    }

    [Fact]
    public void T4_MoveNode_OneStepPerDrag_SnapsOnRelease()
    {
        PapEditorViewModel editor = CreateEditor();
        NodeViewModel node = AddNode(editor, NodeKind.Process);
        double startX = node.X, startY = node.Y;

        // While dragging the element moves freely ...
        editor.BeginMove();
        editor.MoveSelectionBy(13, 4);
        editor.MoveSelectionBy(27, 38);
        Assert.Equal(startX + 27, node.X);

        // ... and snaps to the grid when the mouse button is released.
        editor.CompleteMove();
        Assert.Equal((startX + 30, startY + 40), (node.X, node.Y));

        editor.UndoCommand.Execute(null);
        Assert.Equal((startX, startY), (node.X, node.Y));
        Assert.Equal((startX, startY), (node.Model.X, node.Model.Y));

        editor.RedoCommand.Execute(null);
        Assert.Equal((startX + 30, startY + 40), (node.X, node.Y));
    }

    [Fact]
    public void T4_AddEdge_UndoAndRedo()
    {
        PapEditorViewModel editor = CreateEditor();
        NodeViewModel first = AddNode(editor, NodeKind.Start);
        NodeViewModel second = AddNode(editor, NodeKind.Process);

        editor.Connect(first, second);
        FlowEdge edge = Assert.Single(editor.FlowChart.Edges);
        Assert.Equal((first.Id, second.Id), (edge.SourceId, edge.TargetId));

        editor.UndoCommand.Execute(null);
        Assert.Empty(editor.Edges);
        Assert.Empty(editor.FlowChart.Edges);

        editor.RedoCommand.Execute(null);
        Assert.Same(edge, Assert.Single(editor.FlowChart.Edges));
    }

    [Fact]
    public void T4_ChangeText_UndoAndRedo()
    {
        PapEditorViewModel editor = CreateEditor();
        NodeViewModel node = AddNode(editor, NodeKind.Process);

        editor.EditText = "sum += i";
        editor.CommitText();
        Assert.Equal("sum += i", node.Model.Text);

        editor.UndoCommand.Execute(null);
        Assert.Equal("", node.Text);
        Assert.Equal("", editor.EditText); // text field follows the selected element

        editor.RedoCommand.Execute(null);
        Assert.Equal("sum += i", node.Text);
    }

    [Fact]
    public void T4_DeleteNodeWithEdges_UndoRestoresNodeEdgesAndOrder()
    {
        PapEditorViewModel editor = CreateEditor();
        NodeViewModel first = AddNode(editor, NodeKind.Start);
        NodeViewModel middle = AddNode(editor, NodeKind.Process);
        NodeViewModel last = AddNode(editor, NodeKind.End);
        editor.Connect(first, middle);
        editor.Connect(middle, last);
        List<string> nodeIds = editor.FlowChart.Nodes.Select(n => n.Id).ToList();
        List<string> edgeIds = editor.FlowChart.Edges.Select(e => e.Id).ToList();

        editor.SelectNode(middle);
        editor.DeleteSelectionCommand.Execute(null);
        Assert.Equal(2, editor.Nodes.Count);
        Assert.Empty(editor.Edges); // connections of the element are deleted too
        Assert.False(editor.HasSelection);

        editor.UndoCommand.Execute(null);
        Assert.Equal(nodeIds, editor.FlowChart.Nodes.Select(n => n.Id));
        Assert.Equal(edgeIds, editor.FlowChart.Edges.Select(e => e.Id));
        Assert.Equal(2, editor.Edges.Count);

        editor.RedoCommand.Execute(null);
        Assert.Equal(2, editor.FlowChart.Nodes.Count);
        Assert.Empty(editor.FlowChart.Edges);
    }

    [Fact]
    public void T4_DeleteEdge_UndoAndRedo()
    {
        PapEditorViewModel editor = CreateEditor();
        NodeViewModel first = AddNode(editor, NodeKind.Start);
        NodeViewModel second = AddNode(editor, NodeKind.End);
        editor.Connect(first, second); // the new edge is selected

        editor.DeleteSelectionCommand.Execute(null);
        Assert.Empty(editor.FlowChart.Edges);
        Assert.Equal(2, editor.FlowChart.Nodes.Count);

        editor.UndoCommand.Execute(null);
        Assert.Single(editor.FlowChart.Edges);

        editor.RedoCommand.Execute(null);
        Assert.Empty(editor.FlowChart.Edges);
    }

    [Fact]
    public void T4_NewCommandClearsRedoStack()
    {
        var stack = new UndoStack();
        stack.Execute(new CountingCommand());
        stack.Undo();
        Assert.True(stack.CanRedo);

        stack.Execute(new CountingCommand());
        Assert.False(stack.CanRedo);
    }

    [Fact]
    public void T4_UndoStackKeepsAtMost100Steps()
    {
        var stack = new UndoStack();
        for (int i = 0; i < 120; i++)
        {
            stack.Execute(new CountingCommand());
        }
        Assert.Equal(UndoStack.MaxSteps, stack.UndoCount);
    }

    [Fact]
    public void SecondEdgeBetweenSameElements_IsDrawnAsRightAngledDetour()
    {
        PapEditorViewModel editor = CreateEditor();
        NodeViewModel upper = AddNode(editor, NodeKind.Decision);
        NodeViewModel lower = AddNode(editor, NodeKind.End);
        editor.BeginMove();
        editor.MoveSelectionBy(upper.X - lower.X, upper.Y + 200 - lower.Y);
        editor.CompleteMove();

        editor.Connect(upper, lower);
        editor.Connect(lower, upper);

        Assert.Equal(2, editor.Edges[0].Points.Count); // straight line
        IReadOnlyList<(double X, double Y)> detour = editor.Edges[1].Points;
        Assert.Equal(4, detour.Count);
        // Every segment is horizontal or vertical (90° angles).
        for (int i = 1; i < detour.Count; i++)
        {
            Assert.True(detour[i].X == detour[i - 1].X || detour[i].Y == detour[i - 1].Y);
        }
    }

    [Fact]
    public void SelectionBox_SelectsElementsAndEdgesInside_AndMovesThemTogether()
    {
        PapEditorViewModel editor = CreateEditor();
        NodeViewModel first = AddNode(editor, NodeKind.Start);
        NodeViewModel second = AddNode(editor, NodeKind.Process);
        editor.Connect(first, second);
        double firstX = first.X, secondX = second.X;

        editor.SelectInRectangle(0, 0, 1000, 1000);
        Assert.Equal(2, editor.SelectedNodes.Count);
        Assert.Single(editor.SelectedEdges);
        Assert.False(editor.CanEditText); // text field only for a single object

        editor.BeginMove();
        editor.MoveSelectionBy(100, 0);
        editor.CompleteMove();
        Assert.Equal((firstX + 100, secondX + 100), (first.X, second.X));

        editor.UndoCommand.Execute(null); // one step for the whole group
        Assert.Equal((firstX, secondX), (first.X, second.X));
    }

    [Fact]
    public void DetourWaypoints_AreStoredInModel_ForSaving()
    {
        PapEditorViewModel editor = CreateEditor();
        NodeViewModel upper = AddNode(editor, NodeKind.Decision);
        NodeViewModel lower = AddNode(editor, NodeKind.End);
        editor.BeginMove();
        editor.MoveSelectionBy(0, 200);
        editor.CompleteMove();

        editor.Connect(upper, lower);
        editor.Connect(lower, upper);

        Assert.Empty(editor.FlowChart.Edges[0].Waypoints);
        Assert.Equal(editor.Edges[1].Points.Skip(1).Take(2), editor.FlowChart.Edges[1].Waypoints);
    }

    [Fact]
    public void Load_NegativeCoordinates_ArrangesElementsAndReportsIt()
    {
        var chart = new FlowChart();
        chart.Nodes.Add(new FlowNode { Id = "a", Kind = NodeKind.Start, Text = "Start", X = -100, Y = 20, Width = 100, Height = 50 });
        chart.Nodes.Add(new FlowNode { Id = "b", Kind = NodeKind.End, Text = "Ende", X = 50, Y = 300, Width = 100, Height = 50 });
        var editor = new PapEditorViewModel { VisibleCenterX = 300, VisibleCenterY = 200 };

        bool rearranged = editor.Load("test.drawio", chart);

        Assert.True(rearranged);
        Assert.True(editor.IsModified);
        Assert.All(editor.Nodes, n => Assert.True(n.X >= 0 && n.Y >= 0));
        Assert.True(editor.Nodes[0].Y + editor.Nodes[0].Height < editor.Nodes[1].Y); // below each other
    }

    private sealed class CountingCommand : IUndoableCommand
    {
        public string Description => "Test";
        public void Execute() { }
        public void Undo() { }
    }
}
