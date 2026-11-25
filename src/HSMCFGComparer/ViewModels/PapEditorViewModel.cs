using CommunityToolkit.Mvvm.ComponentModel;
using HSMCFGComparer.Models;

namespace HSMCFGComparer.ViewModels;

/// <summary>
/// View model of the flow chart (PAP) editor. In phase 2 it only holds the loaded flow chart;
/// drawing and editing follow in phase 3.
/// </summary>
public partial class PapEditorViewModel : ObservableObject
{
    public FlowChart FlowChart { get; private set; } = new();

    /// <summary>Full path of the flow chart file, or null if it has not been saved yet.</summary>
    public string? FilePath { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HeaderText))]
    private bool _isModified;

    /// <summary>Header line, e.g. "summe.drawio" or "summe.drawio*" with unsaved changes.</summary>
    public string HeaderText =>
        (FilePath is null ? "unbenannt.drawio" : Path.GetFileName(FilePath)) + (IsModified ? "*" : "");

    /// <summary>Temporary summary until the drawing area exists (phase 3).</summary>
    public string SummaryText => $"{FlowChart.Nodes.Count} Elemente, {FlowChart.Edges.Count} Verbindungen";

    /// <summary>Starts with an empty, unsaved flow chart.</summary>
    public void New() => SetContent(null, new FlowChart());

    /// <summary>Shows a loaded flow chart.</summary>
    public void Load(string path, FlowChart flowChart) => SetContent(path, flowChart);

    /// <summary>Marks the flow chart as saved under the given path.</summary>
    public void MarkSaved(string path)
    {
        FilePath = path;
        IsModified = false;
        OnPropertyChanged(nameof(HeaderText));
    }

    private void SetContent(string? path, FlowChart flowChart)
    {
        FilePath = path;
        FlowChart = flowChart;
        IsModified = false;
        OnPropertyChanged(nameof(FlowChart));
        OnPropertyChanged(nameof(HeaderText));
        OnPropertyChanged(nameof(SummaryText));
    }
}
