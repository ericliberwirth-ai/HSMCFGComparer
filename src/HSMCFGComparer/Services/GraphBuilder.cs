using CfgCompLib;
using CfgCompLib.classes;
using HSMCFGComparer.Models;

namespace HSMCFGComparer.Services;

/// <summary>
/// Converts a flow chart directly into a CfgCompLib graph (SPEC 7.2), so that every graph node
/// can be traced back to its draw.io element.
/// </summary>
public sealed class GraphBuilder : IGraphBuilder
{
    public BuiltGraph Build(FlowChart flowChart)
    {
        var graph = new Graph();
        var graphIdToNodeId = new Dictionary<int, string>();
        var graphIdByNodeId = new Dictionary<string, int>();

        for (int i = 0; i < flowChart.Nodes.Count; i++)
        {
            FlowNode node = flowChart.Nodes[i];
            graph.AddNode(new Node(i, GetExpressions(node)));
            graphIdToNodeId[i] = node.Id;
            graphIdByNodeId.TryAdd(node.Id, i);
        }

        // Connections that are not attached to two elements are left out (reported by the ComparisonService).
        foreach (FlowEdge edge in flowChart.Edges)
        {
            if (edge.SourceId is not null && edge.TargetId is not null
                && graphIdByNodeId.TryGetValue(edge.SourceId, out int sourceId)
                && graphIdByNodeId.TryGetValue(edge.TargetId, out int targetId))
            {
                graph.AddEdge(graph.GetNode(sourceId), graph.GetNode(targetId));
            }
        }

        return new BuiltGraph(graph, graphIdToNodeId);
    }

    /// <summary>
    /// Splits the text of an element into expressions exactly like the command line tool:
    /// the text is passed in draw.io format (line breaks as &lt;br&gt;) to CfgFromFlowChart.PrepareLabel.
    /// </summary>
    public static List<string> GetExpressions(FlowNode node) =>
        CfgFromFlowChart.PrepareLabel(DrawioSerializer.TextToValue(node.Text));

    /// <summary>
    /// Returns the draw.io id for a node of the graph after ExpandToMaxGraph.
    /// Nodes created by the expansion are not in the mapping; for them the (only) predecessor
    /// in the chain is followed until an original node is reached. Returns null if that is not possible.
    /// </summary>
    public static string? ResolveOriginalNodeId(Node node, IReadOnlyDictionary<int, string> graphIdToNodeId)
    {
        Node current = node;
        while (!graphIdToNodeId.ContainsKey(current.Id))
        {
            List<Node> predecessors = current.GetPredecessors();
            if (predecessors.Count != 1)
            {
                return null;
            }
            current = predecessors[0];
        }
        return graphIdToNodeId[current.Id];
    }
}
