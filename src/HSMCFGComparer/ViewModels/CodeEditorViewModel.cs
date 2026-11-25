using AvaloniaEdit.Document;
using CommunityToolkit.Mvvm.ComponentModel;

namespace HSMCFGComparer.ViewModels;

/// <summary>
/// View model of the code editor. Holds the text document of the C file and its modification state.
/// </summary>
public partial class CodeEditorViewModel : ObservableObject
{
    public CodeEditorViewModel()
    {
        // The undo stack knows whether the text equals the last saved state.
        Document.UndoStack.PropertyChanged += (_, _) => NotifyModifiedChanged();
        Document.TextChanged += (_, _) => NotifyModifiedChanged();
    }

    /// <summary>Text document shown by the AvaloniaEdit editor (contains its own undo stack).</summary>
    public TextDocument Document { get; } = new();

    /// <summary>Full path of the C file, or null if the file has not been saved yet.</summary>
    public string? FilePath { get; private set; }

    public string Text => Document.Text;

    public bool IsModified => !Document.UndoStack.IsOriginalFile;

    /// <summary>Header line, e.g. "summe.c" or "summe.c*" with unsaved changes.</summary>
    public string HeaderText =>
        (FilePath is null ? "unbenannt.c" : Path.GetFileName(FilePath)) + (IsModified ? "*" : "");

    /// <summary>Undoes the last change in the code editor (AvaloniaEdit's own undo stack).</summary>
    public void Undo()
    {
        if (Document.UndoStack.CanUndo) Document.UndoStack.Undo();
    }

    public void Redo()
    {
        if (Document.UndoStack.CanRedo) Document.UndoStack.Redo();
    }

    /// <summary>Clears the editor for a new, unsaved C file.</summary>
    public void New() => SetContent(null, "");

    /// <summary>Shows the content of a loaded C file.</summary>
    public void Load(string path, string text) => SetContent(path, text);

    /// <summary>Marks the current text as saved under the given path.</summary>
    public void MarkSaved(string path)
    {
        FilePath = path;
        Document.UndoStack.MarkAsOriginalFile();
        NotifyModifiedChanged();
    }

    private void SetContent(string? path, string text)
    {
        FilePath = path;
        Document.Text = text;
        Document.UndoStack.ClearAll();
        Document.UndoStack.MarkAsOriginalFile();
        NotifyModifiedChanged();
    }

    private void NotifyModifiedChanged()
    {
        OnPropertyChanged(nameof(IsModified));
        OnPropertyChanged(nameof(HeaderText));
    }
}
