using System.Xml;
using System.Xml.Linq;
using HSMCFGComparer.Models;
using HSMCFGComparer.Services;

namespace HSMCFGComparer.Tests;

/// <summary>
/// Tests T1–T3 for reading, writing and round-tripping draw.io flow charts.
/// </summary>
public class DrawioSerializerTests
{
    private static readonly string TestDataFolder = Path.Combine(AppContext.BaseDirectory, "TestData");

    private readonly DrawioSerializer _serializer = new();

    [Fact]
    public void T1_Read_SampleFlowChart_ReturnsEightNodesWithTextsAndEdges()
    {
        FlowChart chart = ReadSample();

        Assert.Equal(8, chart.Nodes.Count);
        Assert.Equal(
            new[] { "Start", "End", "y != 0", "x!= y", "return x", "x > y", "x = x - y", "y = y - x" },
            chart.Nodes.Select(n => n.Text));

        // Ids are taken over unchanged
        FlowNode decision = chart.Nodes.Single(n => n.Id == "yA2Fn3WxIahBYsPciDm3-2");
        Assert.Equal("y != 0", decision.Text);
        Assert.Equal(NodeKind.Decision, decision.Kind);
        Assert.Equal((190d, 260d, 80d, 80d), (decision.X, decision.Y, decision.Width, decision.Height));
        Assert.Equal(NodeKind.Process, chart.Nodes.Single(n => n.Text == "return x").Kind);

        var expectedEdges = new List<(string?, string?)>
        {
            ("Start", "y != 0"), ("y != 0", "x!= y"), ("y != 0", "return x"), ("x!= y", "x > y"),
            ("x!= y", "return x"), ("return x", "End"), ("x > y", "x = x - y"), ("x > y", "y = y - x"),
            ("x = x - y", "x!= y"), ("y = y - x", "x!= y")
        };
        Assert.Equal(expectedEdges.Order(), EdgesByText(chart).Order());
    }

    [Fact]
    public void T2_Write_ResultIsValidAgainstXsd()
    {
        AssertValid(_serializer.Write(ReadSample()));
        AssertValid(_serializer.Write(CreateChartWithAllKinds()));
        AssertValid(_serializer.Write(new FlowChart()));
    }

    [Fact]
    public void T3_Roundtrip_KeepsNodesEdgesIdsAndTexts()
    {
        AssertRoundtrip(ReadSample());
        AssertRoundtrip(CreateChartWithAllKinds());
    }

    [Fact]
    public void T3_Roundtrip_MultilineAndSpecialCharactersAreWrittenAsDrawioHtml()
    {
        XDocument document = XDocument.Parse(_serializer.Write(CreateChartWithAllKinds()));
        string? ValueOf(string id) =>
            (string?)document.Descendants("mxCell").Single(c => (string?)c.Attribute("id") == id).Attribute("value");

        // Line breaks are stored as <br>, '<' is HTML encoded (SPEC 7.1)
        Assert.Equal("a = 1<br>b = 2", ValueOf("n2"));
        Assert.Equal("x &lt; y", ValueOf("n3"));
    }

    [Fact]
    public void T1_Read_WaypointsFromDrawio()
    {
        FlowEdge edge = ReadSample().Edges.Single(e => e.Id == "yA2Fn3WxIahBYsPciDm3-19");
        Assert.Equal(new[] { (800d, 530d), (800d, 300d) }, edge.Waypoints);
    }

    [Fact]
    public void T2_Write_WaypointsAreWrittenAsDrawioPoints()
    {
        XDocument document = XDocument.Parse(_serializer.Write(CreateChartWithAllKinds()));
        XElement edge = document.Descendants("mxCell").Single(c => (string?)c.Attribute("id") == "e4");

        var points = edge.Element("mxGeometry")!.Element("Array")!.Elements("mxPoint")
            .Select(p => ((string?)p.Attribute("x"), (string?)p.Attribute("y")));
        Assert.Equal(new[] { ("150", "240"), ("150", "130") }, points);
    }

    private FlowChart ReadSample() =>
        _serializer.Read(File.ReadAllText(Path.Combine(TestDataFolder, "FlowChart_Drawio.xml")));

    private static FlowChart CreateChartWithAllKinds()
    {
        var chart = new FlowChart();
        chart.Nodes.Add(new FlowNode { Id = "n1", Kind = NodeKind.Start, Text = "Start", X = 200, Y = 20, Width = 100, Height = 50 });
        chart.Nodes.Add(new FlowNode { Id = "n2", Kind = NodeKind.Process, Text = "a = 1\nb = 2", X = 190, Y = 100, Width = 120, Height = 60 });
        chart.Nodes.Add(new FlowNode { Id = "n3", Kind = NodeKind.Decision, Text = "x < y", X = 190, Y = 200, Width = 120, Height = 80 });
        chart.Nodes.Add(new FlowNode { Id = "n4", Kind = NodeKind.InputOutput, Text = "sum ausgeben", X = 190, Y = 320, Width = 120, Height = 60 });
        chart.Nodes.Add(new FlowNode { Id = "n5", Kind = NodeKind.End, Text = "Ende", X = 200, Y = 420, Width = 100, Height = 50 });
        chart.Edges.Add(new FlowEdge { Id = "e1", SourceId = "n1", TargetId = "n2" });
        chart.Edges.Add(new FlowEdge { Id = "e2", SourceId = "n2", TargetId = "n3" });
        chart.Edges.Add(new FlowEdge { Id = "e3", SourceId = "n3", TargetId = "n4", Label = "ja" });
        var detour = new FlowEdge { Id = "e4", SourceId = "n3", TargetId = "n2", Label = "nein" };
        detour.Waypoints.Add((150, 240));
        detour.Waypoints.Add((150, 130));
        chart.Edges.Add(detour);
        chart.Edges.Add(new FlowEdge { Id = "e5", SourceId = "n4", TargetId = "n5" });
        chart.Edges.Add(new FlowEdge { Id = "e6", SourceId = "n5", TargetId = null });
        return chart;
    }

    private void AssertRoundtrip(FlowChart original)
    {
        FlowChart copy = _serializer.Read(_serializer.Write(original));

        Assert.Equal(
            original.Nodes.Select(n => (n.Id, n.Kind, n.Text, n.X, n.Y, n.Width, n.Height)),
            copy.Nodes.Select(n => (n.Id, n.Kind, n.Text, n.X, n.Y, n.Width, n.Height)));
        Assert.Equal(
            original.Edges.Select(e => (e.Id, e.SourceId, e.TargetId, e.Label, string.Join(";", e.Waypoints))),
            copy.Edges.Select(e => (e.Id, e.SourceId, e.TargetId, e.Label, string.Join(";", e.Waypoints))));
    }

    private static IEnumerable<(string?, string?)> EdgesByText(FlowChart chart)
    {
        Dictionary<string, string> textById = chart.Nodes.ToDictionary(n => n.Id, n => n.Text);
        return chart.Edges.Select(e => (
            e.SourceId is null ? null : textById[e.SourceId],
            e.TargetId is null ? null : textById[e.TargetId]));
    }

    private static void AssertValid(string xml)
    {
        var errors = new List<string>();
        var settings = new XmlReaderSettings { ValidationType = ValidationType.Schema };
        settings.Schemas.Add("", Path.Combine(TestDataFolder, "FlowChart_Drawio.xsd"));
        settings.ValidationEventHandler += (_, e) => errors.Add(e.Message);

        using (var reader = XmlReader.Create(new StringReader(xml), settings))
        {
            while (reader.Read())
            {
            }
        }

        Assert.Empty(errors);
    }
}
