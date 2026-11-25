using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HSMCFGComparer.Services;

namespace HSMCFGComparer.ViewModels;

/// <summary>
/// View model of the explorer: lists the flow chart and C files in the project folder.
/// </summary>
public partial class ExplorerViewModel : ObservableObject
{
    private readonly IFileService _fileService;

    public ExplorerViewModel(IFileService fileService)
    {
        _fileService = fileService;
    }

    /// <summary>Raised when the user opens a file (double click); the argument is the full path.</summary>
    public event EventHandler<string>? OpenRequested;

    public ObservableCollection<ExplorerItem> FlowChartFiles { get; } = new();
    public ObservableCollection<ExplorerItem> CFiles { get; } = new();

    /// <summary>False as long as no project file exists (shows "Kein Projekt geöffnet").</summary>
    [ObservableProperty]
    private bool _hasProject;

    /// <summary>Reloads the file lists from the project folder and marks the active files.</summary>
    public void Refresh(string? projectFolder, string? activeCFile, string? activeFlowChartFile)
    {
        FlowChartFiles.Clear();
        CFiles.Clear();
        HasProject = projectFolder is not null;
        if (projectFolder is null)
        {
            return;
        }

        foreach (string path in _fileService.GetFiles(projectFolder, "*.drawio", "*.xml"))
        {
            FlowChartFiles.Add(new ExplorerItem(Path.GetFileName(path), path, IsSamePath(path, activeFlowChartFile)));
        }
        foreach (string path in _fileService.GetFiles(projectFolder, "*.c"))
        {
            CFiles.Add(new ExplorerItem(Path.GetFileName(path), path, IsSamePath(path, activeCFile)));
        }
    }

    [RelayCommand]
    private void Open(ExplorerItem item)
    {
        OpenRequested?.Invoke(this, item.FullPath);
    }

    private static bool IsSamePath(string path, string? other) =>
        other is not null && string.Equals(Path.GetFullPath(path), Path.GetFullPath(other), StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// One file entry in the explorer.
/// </summary>
public sealed record ExplorerItem(string FileName, string FullPath, bool IsActive);
