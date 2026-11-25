using CfgCompLib;
using CfgCompLib.classes;
using HSMCFGComparer.Models;
using HSMCFGComparer.Services;

namespace HSMCFGComparer.Tests;

/// <summary>
/// Test T5: conversion of a flow chart into a CfgCompLib graph and mapping back to draw.io ids.
/// </summary>
public class GraphBuilderTests
{
    private static FlowChart CreateChart()
    {
        var chart = new FlowChart();
        chart.Nodes.Add(new FlowNode { Id = "start", Kind = NodeKind.Start, Text = "Start" });
        chart.Nodes.Add(new FlowNode { Id = "multi", Kind = NodeKind.Process, Text = "n = 10\nsum = 0\ni = 1" });
        chart.Nodes.Add(new FlowNode { Id = "end", Kind = NodeKind.End, Text = "Ende" });
        chart.Edges.Add(new FlowEdge { Id = "e1", SourceId = "start", TargetId = "multi" });
        chart.Edges.Add(new FlowEdge { Id = "e2", SourceId = "multi", TargetId = "end" });
        chart.Edges.Add(new FlowEdge { Id = "e3", SourceId = "end", TargetId = null }); // not attached
        return chart;
    }

    [Fact]
    public void T5_Build_NodeAndEdgeCountMatch_UnattachedEdgeIsLeftOut()
    {
        BuiltGraph built = new GraphBuilder().Build(CreateChart());

        Assert.Equal(3, built.Graph.NodeCount);
        Assert.Equal(2, built.Graph.EdgeCount);
        Assert.Equal("multi", built.GraphIdToNodeId[1]);
        Assert.Equal(new[] { "n = 10", "sum = 0", "i = 1" }, built.Graph.GetNode(1).GetLabel());
    }

    [Fact]
    public void T5_ResolveOriginalNodeId_ForNodesCreatedByExpandToMaxGraph()
    {
        BuiltGraph built = new GraphBuilder().Build(CreateChart());
        Graph expanded = GraphUtils.ExpandToMaxGraph(built.Graph);

        // The three-line element becomes a chain of three nodes.
        Assert.Equal(5, expanded.NodeCount);
        foreach (string expression in new[] { "n = 10", "sum = 0", "i = 1" })
        {
            Node node = expanded.GetNodes().Values.Single(n => n.GetLabel().SequenceEqual([expression]));
            Assert.Equal("multi", GraphBuilder.ResolveOriginalNodeId(node, built.GraphIdToNodeId));
        }
        Node end = expanded.GetNodes().Values.Single(n => n.GetLabel().SequenceEqual(["Ende"]));
        Assert.Equal("end", GraphBuilder.ResolveOriginalNodeId(end, built.GraphIdToNodeId));
    }
}
