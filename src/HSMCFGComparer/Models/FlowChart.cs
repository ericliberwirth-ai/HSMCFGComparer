namespace HSMCFGComparer.Models;

/// <summary>
/// Kind of a flow chart element according to ISO 5807
/// (Start, Anweisung, Verzweigung, Ein-/Ausgabe, Ende).
/// </summary>
public enum NodeKind
{
    Start,
    Process,
    Decision,
    InputOutput,
    End
}

/// <summary>
/// A flow chart (PAP) consisting of nodes and directed edges.
/// </summary>
public sealed class FlowChart
{
    public List<FlowNode> Nodes { get; } = new();
    public List<FlowEdge> Edges { get; } = new();
}

/// <summary>
/// A single element of the flow chart with its draw.io id, text, kind and geometry.
/// </summary>
public sealed class FlowNode
{
    /// <summary>draw.io id of the cell (taken over unchanged when reading).</summary>
    public string Id { get; set; } = "";
    public NodeKind Kind { get; set; } = NodeKind.Process;
    /// <summary>Text of the element; line breaks are stored as '\n'.</summary>
    public string Text { get; set; } = "";
    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }

    /// <summary>Default size of a newly created element of the given kind (SPEC 7.1).</summary>
    public static (double Width, double Height) DefaultSize(NodeKind kind) => kind switch
    {
        NodeKind.Start or NodeKind.End => (100, 50),
        NodeKind.Decision => (120, 80),
        _ => (120, 60)
    };
}

/// <summary>
/// A directed connection between two flow chart elements with an optional label (e.g. "ja"/"nein").
/// </summary>
public sealed class FlowEdge
{
    public string Id { get; set; } = "";
    /// <summary>Id of the source node, or null if the edge is not attached.</summary>
    public string? SourceId { get; set; }
    /// <summary>Id of the target node, or null if the edge is not attached.</summary>
    public string? TargetId { get; set; }
    public string Label { get; set; } = "";

    /// <summary>
    /// Bend points between source and target (empty for a straight line).
    /// Kept up to date by the editor, so that the saved file looks like the display.
    /// </summary>
    public List<(double X, double Y)> Waypoints { get; } = new();
}
