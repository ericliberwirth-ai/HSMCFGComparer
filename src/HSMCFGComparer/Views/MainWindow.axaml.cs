using Avalonia.Controls;
using HSMCFGComparer.ViewModels;

namespace HSMCFGComparer.Views;

/// <summary>
/// Main window of the application. Contains only the layout; all logic is in MainWindowViewModel.
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // Remember which editor had the focus last, so that undo/redo act on it.
        CodeEditorArea.GotFocus += (_, _) => SetActiveArea(EditorArea.CodeEditor);
        PapEditorArea.GotFocus += (_, _) => SetActiveArea(EditorArea.PapEditor);
    }

    private void SetActiveArea(EditorArea area)
    {
        if (DataContext is MainWindowViewModel viewModel)
        {
            viewModel.ActiveArea = area;
        }
    }

    /// <summary>True once the user has confirmed closing (prevents asking twice).</summary>
    private bool _closeConfirmed;

    /// <summary>
    /// Asks the view model about unsaved changes before the window closes.
    /// </summary>
    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (_closeConfirmed || DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        // Closing must be cancelled synchronously; the window is closed again after the answer.
        e.Cancel = true;
        if (await viewModel.ConfirmDiscardChangesAsync())
        {
            _closeConfirmed = true;
            Close();
        }
    }

    /// <summary>Menu "Beenden": closes the window (unsaved changes are handled in OnClosing).</summary>
    private void OnExitClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        Close();
    }
}
