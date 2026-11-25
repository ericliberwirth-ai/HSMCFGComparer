using Avalonia.Controls;
using AvaloniaEdit.Highlighting;

namespace HSMCFGComparer.Views;

/// <summary>
/// Code editor area based on AvaloniaEdit. The code-behind only configures the display
/// (C syntax highlighting, tab width).
/// </summary>
public partial class CodeEditorView : UserControl
{
    public CodeEditorView()
    {
        InitializeComponent();

        // AvaloniaEdit's built-in "C++" definition also covers C.
        Editor.SyntaxHighlighting = HighlightingManager.Instance.GetDefinition("C++");
        Editor.Options.IndentationSize = 4;
        Editor.Options.ConvertTabsToSpaces = true;
    }
}
