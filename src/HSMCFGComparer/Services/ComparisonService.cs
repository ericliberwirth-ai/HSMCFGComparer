using System.ComponentModel;
using System.Diagnostics;
using CfgCompLib;
using CfgCompLib.classes;
using HSMCFGComparer.Models;

namespace HSMCFGComparer.Services;

/// <summary>
/// Compares a flow chart with the control flow graph of a C program using CfgCompLib.
/// Follows the steps of the command line tool (CFG_Comparer/CfgComparer.cs) without console output.
/// </summary>
public sealed class ComparisonService : IAnalysisService
{
    private const string CompilerErrorSeparator = "------------------------------\n";

    private readonly IGraphBuilder _graphBuilder;

    public ComparisonService(IGraphBuilder graphBuilder)
    {
        _graphBuilder = graphBuilder;
    }

    public string Name => "CFGComparer";

    public async Task<ComparisonResult> CompareAsync(string cFilePath, FlowChart flowChart, CancellationToken ct = default)
    {
        // Read the flow chart on the calling (UI) thread, so later edits do not affect the running comparison.
        BuiltGraph built = _graphBuilder.Build(flowChart);
        var expressionsByNodeId = new Dictionary<string, List<string>>();
        foreach (FlowNode node in flowChart.Nodes)
        {
            expressionsByNodeId.TryAdd(node.Id, GraphBuilder.GetExpressions(node));
        }
        int unattachedEdges = flowChart.Edges.Count(e =>
            e.SourceId is null || e.TargetId is null
            || !expressionsByNodeId.ContainsKey(e.SourceId) || !expressionsByNodeId.ContainsKey(e.TargetId));

        return await Task.Run(() => Compare(cFilePath, built, expressionsByNodeId, unattachedEdges, ct), ct);
    }

    private static ComparisonResult Compare(string cFilePath, BuiltGraph built,
        IReadOnlyDictionary<string, List<string>> expressionsByNodeId, int unattachedEdges, CancellationToken ct)
    {
        EnsureGccAvailable();

        string raw;
        try
        {
            raw = CfgFromCompiler.ImportCompilerCfgRaw(cFilePath);
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            // CfgCompLib reports compiler errors with an OperationCanceledException.
            return new ComparisonResult(false, ExtractCompilerOutput(ex.Message), 0, 0, 0,
                (0, 0, 0, 0, 0), [], new HashSet<string>());
        }
        ct.ThrowIfCancellationRequested();

        Graph cfgGraph = GraphUtils.ExpandToMaxGraph(CfgFromCompiler.GenerateGraphFromRaw(raw));
        Graph fcGraph = GraphUtils.ExpandToMaxGraph(built.Graph);

        HashSet<(Node cfg, Node fc)> mccs = GraphUtils.FindMCCS(cfgGraph, fcGraph);
        var (totalCosts, splitCosts) = GraphUtils.CalculateGED(cfgGraph, fcGraph, out HashSet<string> editSteps);

        double maxPoints = 2 * cfgGraph.NodeCount + cfgGraph.EdgeCount;
        double receivedPoints = maxPoints - totalCosts;
        double percentage = receivedPoints * 100 / maxPoints;

        // Deviating elements: flow chart nodes that are not part of the common subgraph.
        var matchedIds = mccs.Select(pair => pair.fc.Id).ToHashSet();
        var deviatingNodeIds = fcGraph.GetNodes().Values
            .Where(node => !matchedIds.Contains(node.Id))
            .Select(node => GraphBuilder.ResolveOriginalNodeId(node, built.GraphIdToNodeId))
            .OfType<string>()
            .ToHashSet();

        var messages = new List<ResultMessage>();
        const string unattachedText = "Eine Verbindung ist nicht an zwei Elementen befestigt.";
        for (int i = 0; i < unattachedEdges; i++)
        {
            messages.Add(new ResultMessage(unattachedText, unattachedText, null));
        }
        foreach (string step in editSteps)
        {
            messages.Add(new ResultMessage(
                EditStepTranslator.Translate(step), step, FindRelatedNodeId(step, expressionsByNodeId)));
        }

        return new ComparisonResult(true, null, receivedPoints, maxPoints, percentage,
            splitCosts, messages, deviatingNodeIds);
    }

    /// <summary>
    /// Returns the id of the flow chart element whose text is mentioned in the edit step,
    /// if exactly one element contains that text; otherwise null.
    /// </summary>
    private static string? FindRelatedNodeId(string editStep, IReadOnlyDictionary<string, List<string>> expressionsByNodeId)
    {
        foreach (string text in EditStepTranslator.GetMentionedTexts(editStep))
        {
            List<string> matches = expressionsByNodeId
                .Where(entry => entry.Value.Contains(text))
                .Select(entry => entry.Key)
                .ToList();
            if (matches.Count == 1)
            {
                return matches[0];
            }
        }
        return null;
    }

    /// <summary>Runs "gcc --version"; throws GccNotFoundException if GCC cannot be started.</summary>
    private static void EnsureGccAvailable()
    {
        try
        {
            using Process? process = Process.Start(new ProcessStartInfo("gcc", "--version")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            });
            if (process is null)
            {
                throw new GccNotFoundException();
            }
            process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != 0)
            {
                throw new GccNotFoundException();
            }
        }
        catch (Win32Exception ex)
        {
            throw new GccNotFoundException(ex);
        }
    }

    /// <summary>Removes the English heading that CfgCompLib puts in front of the compiler output.</summary>
    private static string ExtractCompilerOutput(string message)
    {
        string normalized = message.Replace("\r\n", "\n");
        int index = normalized.IndexOf(CompilerErrorSeparator, StringComparison.Ordinal);
        return index >= 0 ? normalized[(index + CompilerErrorSeparator.Length)..].Trim() : normalized.Trim();
    }
}
