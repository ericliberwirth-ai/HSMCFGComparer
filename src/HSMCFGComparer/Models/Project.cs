namespace HSMCFGComparer.Models;

/// <summary>
/// Content of a project file (*.proj): the C file and the flow chart file, relative to the project folder.
/// </summary>
public sealed class Project
{
    /// <summary>Only version 1 is supported.</summary>
    public int Version { get; set; } = 1;
    public string? CFile { get; set; }
    public string? FlowChartFile { get; set; }
}
