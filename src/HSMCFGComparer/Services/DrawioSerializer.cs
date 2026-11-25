using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using HSMCFGComparer.Models;

namespace HSMCFGComparer.Services;

/// <summary>
/// Reads and writes flow charts in the draw.io XML format (SPEC 7.1).
/// </summary>
public sealed class DrawioSerializer : IDrawioSerializer
{
    private const string StartEndStyle = "ellipse;whiteSpace=wrap;html=1;";
    private const string ProcessStyle = "rounded=0;whiteSpace=wrap;html=1;";
    private const string DecisionStyle = "rhombus;whiteSpace=wrap;html=1;";
    private const string InputOutputStyle =
        "shape=parallelogram;perimeter=parallelogramPerimeter;whiteSpace=wrap;html=1;fixedSize=1;";
    private const string EdgeStyle = "endArrow=classic;html=1;";

    public FlowChart Read(string xml)
    {
        XDocument document = XDocument.Parse(xml);
        if (!document.Descendants("mxGraphModel").Any())
        {
            throw new FormatException("Die Datei enthält kein draw.io-Diagramm.");
        }

        var flowChart = new FlowChart();
        var handled = new HashSet<XElement>();

        // All cells with vertex="1" or edge="1", also those wrapped in a UserObject.
        foreach (XElement cell in document.Descendants()
                     .Where(e => (string?)e.Attribute("vertex") == "1" || (string?)e.Attribute("edge") == "1"))
        {
            // In a UserObject, id and text are stored on the UserObject, geometry on the inner mxCell.
            XElement owner = cell.Parent is { Name.LocalName: "UserObject" } userObject ? userObject : cell;
            if (!handled.Add(owner))
            {
                continue;
            }

            string id = (string?)owner.Attribute("id") ?? "";
            string value = (string?)owner.Attribute("label")
                           ?? (string?)owner.Attribute("value")
                           ?? (string?)cell.Attribute("value")
                           ?? "";
            string text = ValueToText(value);

            if ((string?)cell.Attribute("edge") == "1")
            {
                var edge = new FlowEdge
                {
                    Id = id,
                    SourceId = (string?)cell.Attribute("source"),
                    TargetId = (string?)cell.Attribute("target"),
                    Label = text
                };
                // Bend points: <mxGeometry><Array as="points"><mxPoint x=".." y=".."/>…
                IEnumerable<XElement> points = cell.Element("mxGeometry")?.Element("Array")?.Elements("mxPoint") ?? [];
                foreach (XElement point in points)
                {
                    edge.Waypoints.Add((ReadNumber(point, "x", 0), ReadNumber(point, "y", 0)));
                }
                flowChart.Edges.Add(edge);
                continue;
            }

            string style = (string?)cell.Attribute("style") ?? (string?)owner.Attribute("style") ?? "";
            NodeKind kind = KindFromStyle(style, text);
            (double defaultWidth, double defaultHeight) = FlowNode.DefaultSize(kind);
            XElement? geometry = cell.Element("mxGeometry")
                                 ?? owner.Element("mxCell")?.Element("mxGeometry")
                                 ?? owner.Element("mxGeometry");

            flowChart.Nodes.Add(new FlowNode
            {
                Id = id,
                Kind = kind,
                Text = text,
                X = ReadNumber(geometry, "x", 0),
                Y = ReadNumber(geometry, "y", 0),
                Width = ReadNumber(geometry, "width", defaultWidth),
                Height = ReadNumber(geometry, "height", defaultHeight)
            });
        }

        return flowChart;
    }

    public string Write(FlowChart flowChart)
    {
        var root = new XElement("root",
            new XElement("mxCell", new XAttribute("id", "0")),
            new XElement("mxCell", new XAttribute("id", "1"), new XAttribute("parent", "0")));

        foreach (FlowNode node in flowChart.Nodes)
        {
            root.Add(new XElement("mxCell",
                new XAttribute("id", node.Id),
                new XAttribute("value", TextToValue(node.Text)),
                new XAttribute("style", StyleFromKind(node.Kind)),
                new XAttribute("vertex", "1"),
                new XAttribute("parent", "1"),
                new XElement("mxGeometry",
                    new XAttribute("x", FormatNumber(node.X)),
                    new XAttribute("y", FormatNumber(node.Y)),
                    new XAttribute("width", FormatNumber(node.Width)),
                    new XAttribute("height", FormatNumber(node.Height)),
                    new XAttribute("as", "geometry"))));
        }

        foreach (FlowEdge edge in flowChart.Edges)
        {
            var cell = new XElement("mxCell",
                new XAttribute("id", edge.Id),
                new XAttribute("value", TextToValue(edge.Label)),
                new XAttribute("style", EdgeStyle),
                new XAttribute("edge", "1"),
                new XAttribute("parent", "1"));
            if (edge.SourceId is not null)
            {
                cell.Add(new XAttribute("source", edge.SourceId));
            }
            if (edge.TargetId is not null)
            {
                cell.Add(new XAttribute("target", edge.TargetId));
            }
            var geometry = new XElement("mxGeometry",
                new XAttribute("relative", "1"),
                new XAttribute("as", "geometry"));
            if (edge.Waypoints.Count > 0)
            {
                // Bend points, so that draw.io shows the same route as the editor.
                geometry.Add(new XElement("Array",
                    new XAttribute("as", "points"),
                    edge.Waypoints.Select(point => new XElement("mxPoint",
                        new XAttribute("x", FormatNumber(point.X)),
                        new XAttribute("y", FormatNumber(point.Y))))));
            }
            cell.Add(geometry);
            root.Add(cell);
        }

        var mxfile = new XElement("mxfile",
            new XAttribute("host", "HSMCFGComparer"),
            new XElement("diagram",
                new XAttribute("name", "PAP"),
                new XAttribute("id", "pap"),
                new XElement("mxGraphModel",
                    new XAttribute("grid", "1"),
                    new XAttribute("gridSize", "10"),
                    root)));

        return mxfile.ToString();
    }

    /// <summary>
    /// Converts a draw.io "value" (HTML) into plain text: &lt;br&gt; and &lt;div&gt; become line breaks,
    /// other tags are removed and HTML entities are decoded.
    /// </summary>
    public static string ValueToText(string value)
    {
        string text = Regex.Replace(value, @"<br\s*/?>", "\n", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"</?div[^>]*>", "\n", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, "<[^>]+>", "");
        text = WebUtility.HtmlDecode(text).Replace(' ', ' ');

        IEnumerable<string> lines = text
            .Replace("\r\n", "\n")
            .Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.Length > 0);
        return string.Join("\n", lines);
    }

    /// <summary>
    /// Converts plain text into a draw.io "value" (HTML): special characters are encoded,
    /// line breaks are written as &lt;br&gt;.
    /// </summary>
    public static string TextToValue(string text)
    {
        IEnumerable<string> lines = text
            .Replace("\r\n", "\n")
            .Split('\n')
            .Select(line => line.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;"));
        return string.Join("<br>", lines);
    }

    private static NodeKind KindFromStyle(string style, string text)
    {
        if (style.Contains("ellipse"))
        {
            return string.Equals(text, "Start", StringComparison.OrdinalIgnoreCase) ? NodeKind.Start : NodeKind.End;
        }
        if (style.Contains("rhombus"))
        {
            return NodeKind.Decision;
        }
        if (style.Contains("parallelogram"))
        {
            return NodeKind.InputOutput;
        }
        return NodeKind.Process;
    }

    private static string StyleFromKind(NodeKind kind) => kind switch
    {
        NodeKind.Start or NodeKind.End => StartEndStyle,
        NodeKind.Decision => DecisionStyle,
        NodeKind.InputOutput => InputOutputStyle,
        _ => ProcessStyle
    };

    private static double ReadNumber(XElement? element, string attribute, double fallback)
    {
        string? raw = (string?)element?.Attribute(attribute);
        return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double result)
            ? result
            : fallback;
    }

    private static string FormatNumber(double value) =>
        value.ToString("0.##", CultureInfo.InvariantCulture);
}
