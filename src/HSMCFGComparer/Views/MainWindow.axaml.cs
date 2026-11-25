using Avalonia.Controls;

namespace HSMCFGComparer.Views;

/// <summary>
/// Main window of the application. Contains only the layout; all logic is in MainWindowViewModel.
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    /// <summary>Menu "Beenden": closes the window (the save prompt follows in phase 6).</summary>
    private void OnExitClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        Close();
    }
}
