using System.Diagnostics;
using CfgCompLib;
using CfgCompLib.classes;
using HSMCFGComparer.Models;
using HSMCFGComparer.Services;

namespace HSMCFGComparer.Tests;

/// <summary>
/// Fact that is skipped when GCC is not available (needed by CfgCompLib to build the control flow graph).
/// </summary>
public sealed class GccFactAttribute : FactAttribute
{
    private static readonly Lazy<bool> GccAvailable = new(() =>
    {
        try
        {
            using Process? process = Process.Start(new ProcessStartInfo("gcc", "--version")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true
            });
            process?.StandardOutput.ReadToEnd();
            process?.WaitForExit();
            return process?.ExitCode == 0;
        }
        catch (Exception)
        {
            return false;
        }
    });

    public GccFactAttribute()
    {
        if (!GccAvailable.Value)
        {
            Skip = "GCC wurde nicht gefunden.";
        }
    }
}

/// <summary>
/// Tests T7 and T8: comparison of ggt.c with the sample flow chart.
/// </summary>
public class ComparisonServiceTests
{
    private static readonly string TestDataFolder = Path.Combine(AppContext.BaseDirectory, "TestData");
    private static readonly string CFile = Path.Combine(TestDataFolder, "ggt.c");
    private static readonly string SampleXml = Path.Combine(TestDataFolder, "FlowChart_Drawio.xml");

    public ComparisonServiceTests()
    {
        // CfgCompLib finds its config, validation/ and outputs/ relative to the working directory.
        Directory.SetCurrentDirectory(AppContext.BaseDirectory);
    }

    private static FlowChart ReadSample() => new DrawioSerializer().Read(File.ReadAllText(SampleXml));

    [GccFact]
    public async Task T7_SampleData_SameScoreAsCommandLineTool()
    {
        ComparisonResult result = await new ComparisonService(new GraphBuilder()).CompareAsync(CFile, ReadSample());

        // Same steps as CFG_Comparer/CfgComparer.cs (reading the flow chart via XML file).
        Graph cfgGraph = GraphUtils.ExpandToMaxGraph(
            CfgFromCompiler.GenerateGraphFromRaw(CfgFromCompiler.ImportCompilerCfgRaw(CFile)));
        Graph fcGraph = GraphUtils.ExpandToMaxGraph(CfgFromFlowChart.GenerateGraphFromXML(SampleXml));
        var (totalCosts, _) = GraphUtils.CalculateGED(cfgGraph, fcGraph, out HashSet<string> editSteps);
        double maxPoints = 2 * cfgGraph.NodeCount + cfgGraph.EdgeCount;

        Assert.True(result.CompiledSuccessfully);
        Assert.Equal(maxPoints, result.MaxPoints);
        Assert.Equal(maxPoints - totalCosts, result.ReceivedPoints);
        Assert.Equal(editSteps.Count, result.Messages.Count);
    }

    [GccFact]
    public async Task T8_DeletedEdge_DeviatingNodesAndScoreBelow100()
    {
        FlowChart chart = ReadSample();
        // Remove the connection "y != 0" -> "x!= y".
        chart.Edges.RemoveAll(e => e.Id == "yA2Fn3WxIahBYsPciDm3-7");

        ComparisonResult result = await new ComparisonService(new GraphBuilder()).CompareAsync(CFile, chart);

        Assert.True(result.CompiledSuccessfully);
        Assert.NotEmpty(result.DeviatingNodeIds);
        Assert.True(result.Percentage < 100);
        Assert.All(result.DeviatingNodeIds, id => Assert.Contains(chart.Nodes, n => n.Id == id));
    }
}
