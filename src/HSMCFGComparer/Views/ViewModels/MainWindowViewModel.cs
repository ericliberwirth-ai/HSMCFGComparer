using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HSMCFGComparer.Models;
using HSMCFGComparer.Services;

namespace HSMCFGComparer.ViewModels;

/// <summary>
/// View model of the main window. Coordinates the project (open, save) and the sub view models.
/// </summary>
public partial class MainWindowViewModel : ObservableObject
{
    private readonly IFileService _fileService;
    private readonly IDrawioSerializer _serializer; 
    private readonly IDialogService _dialogs;
    private readonly IAnalysisService _analysis;
    private readonly ISettingsService _settings;

    /// <summary>Path of the project file, or null for a new, unsaved project.</summary>
    private string? _projectFilePath;

    /// <summary>True if a different C file or flow chart was assigned to the project since the last save.</summary>
    private bool _projectChanged;

    public MainWindowViewModel(IFileService fileService, IDrawioSerializer serializer, IDialogService dialogs,
        IAnalysisService analysis, ISettingsService settings)
    {
        _settings = settings;
        _fileService = fileService;
        _serializer = serializer;
        _dialogs = dialogs;
        _analysis = analysis;

        Explorer = new ExplorerViewModel(fileService);
        CodeEditor = new CodeEditorViewModel();
        PapEditor = new PapEditorViewModel();
        Result = new ResultViewModel();

        Explorer.OpenRequested += async (_, path) => await OpenFileAsync(path);
        CodeEditor.PropertyChanged += OnEditorPropertyChanged;
        PapEditor.PropertyChanged += OnEditorPropertyChanged;
        PapEditor.ContentChanged += (_, _) => Result.MarkOutdated();
        Result.NodeSelectionRequested += (_, nodeId) => PapEditor.SelectNodeById(nodeId);
    }

    public ExplorerViewModel Explorer { get; }
    public CodeEditorViewModel CodeEditor { get; }
    public PapEditorViewModel PapEditor { get; }
    public ResultViewModel Result { get; }

    /// <summary>True while a comparison is running (status bar shows a progress bar).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CompareToolTip))]
    [NotifyCanExecuteChangedFor(nameof(CompareCommand))]
    private bool _isComparing;

    /// <summary>Tooltip of the compare button; explains why it is disabled.</summary>
    public string CompareToolTip =>
        IsComparing ? "Ein Vergleich läuft bereits."
        : !HasCProgram ? "Bitte zuerst ein C-Programm öffnen oder schreiben."
        : "PAP mit dem C-Programm vergleichen (F5)";

    private bool HasCProgram => !string.IsNullOrWhiteSpace(CodeEditor.Text);

    /// <summary>System status shown on the left of the status bar.</summary>
    [ObservableProperty]
    private string _statusText = "Bereit";

    public bool IsModified => _projectChanged || CodeEditor.IsModified || PapEditor.IsModified;

    /// <summary>Text shown next to the menu, e.g. "Projekt: P1.proj*".</summary>
    public string ProjectTitle =>
        "Projekt: " + (_projectFilePath is null ? "unbenannt" : Path.GetFileName(_projectFilePath)) + (IsModified ? "*" : "");

    [RelayCommand]
    private async Task NewProjectAsync()
    {
        if (!await ConfirmDiscardChangesAsync())
        {
            return;
        }

        _projectFilePath = null;
        _projectChanged = false;
        CodeEditor.New();
        PapEditor.New();
        UpdateProjectState();
    }

    [RelayCommand]
    private async Task OpenProjectAsync()
    {
        if (!await ConfirmDiscardChangesAsync())
        {
            return;
        }

        string? path = await _dialogs.OpenFileAsync("Projekt öffnen", "Projektdateien", "*.proj");
        if (path is null)
        {
            return;
        }

        try
        {
            // Load everything first, so that a failure leaves the current state unchanged.
            Project project = _fileService.LoadProject(path);
            string folder = Path.GetDirectoryName(path)!;
            string? cPath = ResolvePath(folder, project.CFile);
            string? flowChartPath = ResolvePath(folder, project.FlowChartFile);
            string cText = cPath is null ? "" : _fileService.ReadText(cPath);
            FlowChart flowChart = flowChartPath is null ? new FlowChart() : ReadFlowChart(flowChartPath);

            _projectFilePath = path;
            _projectChanged = false;
            if (cPath is null) CodeEditor.New(); else CodeEditor.Load(cPath, cText);
            bool rearranged = false;
            if (flowChartPath is null) PapEditor.New(); else rearranged = PapEditor.Load(flowChartPath, flowChart);
            UpdateProjectState();
            if (rearranged)
            {
                await ShowRearrangedMessageAsync();
            }
        }
        catch (Exception ex)
        {
            await _dialogs.ShowErrorAsync("Das Projekt konnte nicht geöffnet werden.\n\n" + DescribeError(ex));
        }
    }

    [RelayCommand]
    private async Task SaveProjectAsync()
    {
        if (_projectFilePath is null)
        {
            await SaveProjectAsAsync();
        }
        else
        {
            await SaveProjectToAsync(_projectFilePath);
        }
    }

    [RelayCommand]
    private async Task SaveProjectAsAsync()
    {
        string suggestedName = _projectFilePath is null ? "Projekt.proj" : Path.GetFileName(_projectFilePath);
        string? path = await _dialogs.SaveFileAsync("Projekt speichern unter", "Projektdateien", "proj", suggestedName);
        if (path is not null)
        {
            await SaveProjectToAsync(path);
        }
    }

    [RelayCommand]
    private async Task OpenCFileAsync()
    {
        string? path = await _dialogs.OpenFileAsync("C-Datei öffnen", "C-Dateien", "*.c");
        if (path is not null)
        {
            await OpenFileAsync(path);
        }
    }

    [RelayCommand]
    private async Task OpenFlowChartAsync()
    {
        string? path = await _dialogs.OpenFileAsync("PAP öffnen", "PAP-Dateien", "*.drawio", "*.xml");
        if (path is not null)
        {
            await OpenFileAsync(path);
        }
    }

    /// <summary>
    /// Opens a C file or a flow chart file (decided by the extension) and makes it the active file of the project.
    /// </summary>
    private async Task OpenFileAsync(string path)
    {
        bool isCFile = string.Equals(Path.GetExtension(path), ".c", StringComparison.OrdinalIgnoreCase);
        string? currentPath = isCFile ? CodeEditor.FilePath : PapEditor.FilePath;
        if (currentPath is not null && string.Equals(Path.GetFullPath(currentPath), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase))
        {
            return; // already open
        }

        bool replacedFileIsModified = isCFile ? CodeEditor.IsModified : PapEditor.IsModified;
        if (replacedFileIsModified && !await ConfirmDiscardChangesAsync())
        {
            return;
        }

        try
        {
            bool rearranged = false;
            if (isCFile)
            {
                CodeEditor.Load(path, _fileService.ReadText(path));
            }
            else
            {
                rearranged = PapEditor.Load(path, ReadFlowChart(path));
            }
            _projectChanged = true;
            UpdateProjectState();
            if (rearranged)
            {
                await ShowRearrangedMessageAsync();
            }
        }
        catch (Exception ex)
        {
            await _dialogs.ShowErrorAsync($"Die Datei „{Path.GetFileName(path)}“ konnte nicht geöffnet werden.\n\n" + DescribeError(ex));
        }
    }

    /// <summary>
    /// Saves the project file, the C file and the flow chart. New files are named after the project
    /// (&lt;Name&gt;.c, &lt;Name&gt;.drawio); a flow chart loaded as *.xml is saved as *.drawio.
    /// </summary>
    private async Task SaveProjectToAsync(string projectPath)
    {
        string folder = Path.GetDirectoryName(projectPath)!;
        string name = Path.GetFileNameWithoutExtension(projectPath);

        string cPath = CodeEditor.FilePath ?? Path.Combine(folder, name + ".c");
        string flowChartPath = PapEditor.FilePath is null
            ? Path.Combine(folder, name + ".drawio")
            : Path.ChangeExtension(PapEditor.FilePath, ".drawio");
        bool cIsNewFile = CodeEditor.FilePath is null;
        bool flowChartIsNewFile = !string.Equals(flowChartPath, PapEditor.FilePath, StringComparison.OrdinalIgnoreCase);

        if (cIsNewFile && !await ConfirmOverwriteAsync(cPath))
        {
            return;
        }
        if (flowChartIsNewFile && !await ConfirmOverwriteAsync(flowChartPath))
        {
            return;
        }

        try
        {
            if (cIsNewFile || CodeEditor.IsModified)
            {
                _fileService.WriteText(cPath, CodeEditor.Text);
            }
            if (flowChartIsNewFile || PapEditor.IsModified)
            {
                _fileService.WriteText(flowChartPath, _serializer.Write(PapEditor.FlowChart));
            }
            _fileService.SaveProject(projectPath, new Project
            {
                CFile = Path.GetRelativePath(folder, cPath),
                FlowChartFile = Path.GetRelativePath(folder, flowChartPath)
            });
        }
        catch (Exception ex)
        {
            await _dialogs.ShowErrorAsync("Das Projekt konnte nicht gespeichert werden.\n\n" + DescribeError(ex));
            return;
        }

        CodeEditor.MarkSaved(cPath);
        PapEditor.MarkSaved(flowChartPath);
        _projectFilePath = projectPath;
        _projectChanged = false;
        UpdateProjectState();
    }

    /// <summary>
    /// "Vergleich starten" (F5): compares the current flow chart with the current C program (SPEC 6.5).
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanCompare))]
    private async Task CompareAsync()
    {
        PapEditor.CommitText();

        if (PapEditor.FlowChart.Nodes.Count == 0)
        {
            PapEditor.ClearMarks();
            Result.ShowInfo("Der PAP enthält noch keine Elemente.");
            return;
        }

        // CfgCompLib cannot handle elements without text (empty label list).
        var emptyNodeIds = PapEditor.FlowChart.Nodes
            .Where(n => GraphBuilder.GetExpressions(n).Count == 0)
            .Select(n => n.Id)
            .ToHashSet();
        if (emptyNodeIds.Count > 0)
        {
            Result.ShowInfo("Mindestens ein Element hat noch keinen Text. Bitte beschriften Sie alle rot markierten Elemente.");
            PapEditor.Mark(emptyNodeIds);
            return;
        }

        IsComparing = true;
        StatusText = "Vergleich läuft …";
        try
        {
            // Unsaved changes are compared via a temporary copy of the editor content.
            string cFilePath = CodeEditor.FilePath is not null && !CodeEditor.IsModified
                ? CodeEditor.FilePath
                : _fileService.WriteTempFile(
                    CodeEditor.FilePath is null ? "unbenannt.c" : Path.GetFileName(CodeEditor.FilePath),
                    CodeEditor.Text);

            ComparisonResult result = await _analysis.CompareAsync(cFilePath, PapEditor.FlowChart);

            Result.Show(result);
            if (result.CompiledSuccessfully)
            {
                PapEditor.Mark(result.DeviatingNodeIds);
                StatusText = result.Messages.Count == 0
                    ? "Kompiliert ✓ | PAP stimmt überein"
                    : $"Kompiliert ✓ | PAP unvollständig – {result.Messages.Count} Abweichungen";
            }
            else
            {
                PapEditor.ClearMarks();
                StatusText = "Kompilierfehler ✗";
            }
        }
        catch (GccNotFoundException)
        {
            StatusText = "GCC nicht gefunden ✗";
            await _dialogs.ShowErrorAsync(
                "Der C-Compiler GCC wurde nicht gefunden. Bitte installieren Sie GCC und fügen Sie ihn zur PATH-Variable hinzu.");
        }
        catch (Exception ex)
        {
            StatusText = "Bereit";
            await _dialogs.ShowErrorAsync("Beim Vergleich ist ein Fehler aufgetreten.\n\n" + ex.Message);
        }
        finally
        {
            IsComparing = false;
        }
    }

    private bool CanCompare() => !IsComparing && HasCProgram;

    /// <summary>Menu "Parameter → Vergleichsparameter…" (A3).</summary>
    [RelayCommand]
    private async Task EditParametersAsync()
    {
        var viewModel = new ParameterViewModel(_settings.Load(), _settings.GetCompilerOptimization());
        if (!await _dialogs.ShowParameterDialogAsync(viewModel))
        {
            return;
        }
        try
        {
            _settings.Save(viewModel.Result);
            _settings.Apply(viewModel.Result);
        }
        catch (Exception ex)
        {
            await _dialogs.ShowErrorAsync("Die Parameter konnten nicht übernommen werden.\n\n" + ex.Message);
        }
    }

    /// <summary>Menu "Hilfe → Kurzanleitung" (text from SPEC 11).</summary>
    [RelayCommand]
    private Task ShowQuickGuideAsync() => _dialogs.ShowInfoAsync("Kurzanleitung",
        "1. Öffnen Sie ein C-Programm oder schreiben Sie es im Code-Editor.\n\n" +
        "2. Zeichnen Sie den Programmablaufplan: Elemente über die Palette einfügen, durch Ziehen am Rand eines " +
        "Elements (wird blau hervorgehoben) verbinden, Text im Textfeld unten ändern.\n\n" +
        "3. Klicken Sie auf „Vergleich starten“ (F5).\n\n" +
        "4. Abweichende Elemente werden rot markiert. Korrigieren Sie den PAP und starten Sie den Vergleich erneut.");

    /// <summary>Menu "Hilfe → Über HSMCFGComparer".</summary>
    [RelayCommand]
    private Task ShowAboutAsync() => _dialogs.ShowInfoAsync("Über HSMCFGComparer",
        "HSMCFGComparer 1.0\n\n" +
        "Grafische Oberfläche für den CFGComparer (Taube 2025): vergleicht einen Programmablaufplan " +
        "mit dem Kontrollflussgraphen eines C-Programms.\n\n" +
        "Bachelorarbeit von Eric Lieberwirth, Hochschule Merseburg, 2026.");

    /// <summary>Area that had the keyboard focus last; undo/redo act on this area (set by the view).</summary>
    public EditorArea ActiveArea { get; set; } = EditorArea.PapEditor;

    /// <summary>Menu "Rückgängig" (Strg+Z): acts on the code editor or the PAP editor.</summary>
    [RelayCommand]
    private void Undo()
    {
        if (ActiveArea == EditorArea.CodeEditor)
        {
            CodeEditor.Undo();
        }
        else if (PapEditor.UndoCommand.CanExecute(null))
        {
            PapEditor.UndoCommand.Execute(null);
        }
    }

    /// <summary>Menu "Wiederherstellen" (Strg+Y): acts on the code editor or the PAP editor.</summary>
    [RelayCommand]
    private void Redo()
    {
        if (ActiveArea == EditorArea.CodeEditor)
        {
            CodeEditor.Redo();
        }
        else if (PapEditor.RedoCommand.CanExecute(null))
        {
            PapEditor.RedoCommand.Execute(null);
        }
    }

    private Task ShowRearrangedMessageAsync() => _dialogs.ShowErrorAsync(
        "Der PAP enthält Elemente mit negativen Koordinaten und kann deshalb nicht korrekt dargestellt werden.\n\n" +
        "Alle Elemente wurden untereinander in der Mitte angeordnet. Bitte ordnen Sie das Diagramm neu an.");

    /// <summary>
    /// Asks the user what to do with unsaved changes before they would be lost
    /// (new project, open project, open another file, close window).
    /// Returns true if the action may continue.
    /// </summary>
    public async Task<bool> ConfirmDiscardChangesAsync()
    {
        if (!IsModified)
        {
            return true;
        }

        SaveChangesChoice choice = await _dialogs.AskSaveChangesAsync(
            "Das Projekt enthält ungespeicherte Änderungen. Möchten Sie die Änderungen speichern?");
        switch (choice)
        {
            case SaveChangesChoice.Save:
                await SaveProjectAsync();
                return !IsModified; // false if saving was cancelled or failed
            case SaveChangesChoice.Discard:
                return true;
            default:
                return false;
        }
    }

    private async Task<bool> ConfirmOverwriteAsync(string path)
    {
        if (!_fileService.Exists(path))
        {
            return true;
        }
        return await _dialogs.ConfirmAsync("Datei überschreiben?",
            $"Die Datei „{Path.GetFileName(path)}“ existiert bereits. Soll sie überschrieben werden?");
    }

    private FlowChart ReadFlowChart(string path) => _serializer.Read(_fileService.ReadText(path));

    private static string? ResolvePath(string folder, string? relativePath) =>
        string.IsNullOrWhiteSpace(relativePath) ? null : Path.GetFullPath(Path.Combine(folder, relativePath));

    /// <summary>Turns an exception into an understandable German text for the error dialog.</summary>
    private static string DescribeError(Exception ex) => ex switch
    {
        FileNotFoundException fileNotFound => $"Die Datei „{fileNotFound.FileName}“ wurde nicht gefunden.",
        DirectoryNotFoundException => "Der Ordner wurde nicht gefunden.",
        UnauthorizedAccessException => "Keine Berechtigung für den Dateizugriff.",
        System.Xml.XmlException xml => $"Die Datei ist keine gültige XML-Datei ({xml.Message}).",
        _ => ex.Message
    };

    /// <summary>Refreshes explorer and title after the project or its files changed.</summary>
    private void UpdateProjectState()
    {
        Explorer.Refresh(
            _projectFilePath is null ? null : Path.GetDirectoryName(_projectFilePath),
            CodeEditor.FilePath,
            PapEditor.FilePath);
        OnPropertyChanged(nameof(IsModified));
        OnPropertyChanged(nameof(ProjectTitle));
    }

    private void OnEditorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CodeEditorViewModel.IsModified))
        {
            OnPropertyChanged(nameof(IsModified));
            OnPropertyChanged(nameof(ProjectTitle));
            if (sender == CodeEditor)
            {
                // The C text may have become empty or non-empty.
                OnPropertyChanged(nameof(CompareToolTip));
                CompareCommand.NotifyCanExecuteChanged();
            }
        }
    }
}

/// <summary>
/// Editor areas that can have the keyboard focus (for undo/redo).
/// </summary>
public enum EditorArea
{
    CodeEditor,
    PapEditor
}
