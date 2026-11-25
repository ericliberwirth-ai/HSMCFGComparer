using HSMCFGComparer.Models;

namespace HSMCFGComparer.Services;

/// <summary>
/// Converts flow charts from and to the draw.io XML format.
/// </summary>
public interface IDrawioSerializer
{
    /// <summary>Reads a flow chart from draw.io XML. Throws XmlException or FormatException on invalid input.</summary>
    FlowChart Read(string xml);

    /// <summary>Writes a flow chart as draw.io XML (valid against FlowChart_Drawio.xsd).</summary>
    string Write(FlowChart flowChart);
}
