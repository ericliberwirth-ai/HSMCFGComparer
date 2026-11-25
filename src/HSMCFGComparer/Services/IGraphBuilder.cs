using CfgCompLib.classes;
using HSMCFGComparer.Models;

namespace HSMCFGComparer.Services;

/// <summary>
/// Converts a flow chart into a CfgCompLib graph and keeps the mapping to the draw.io ids.
/// </summary>
public interface IGraphBuilder
{
    BuiltGraph Build(FlowChart flowChart);
}

/// <summary>
/// Result of GraphBuilder: the CfgCompLib graph and the mapping graph id → draw.io id of the flow chart node.
/// </summary>
public sealed record BuiltGraph(Graph Graph, IReadOnlyDictionary<int, string> GraphIdToNodeId);
