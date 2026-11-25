using Avalonia.Controls;
using Avalonia.Input;
using HSMCFGComparer.ViewModels;

namespace HSMCFGComparer.Views;

/// <summary>
/// Explorer area. The code-behind only forwards double clicks to the view model.
/// </summary>
public partial class ExplorerView : UserControl
{
    public ExplorerView()
    {
        InitializeComponent();
    }

    private void OnFileDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Control { DataContext: ExplorerItem item } && DataContext is ExplorerViewModel viewModel)
        {
            viewModel.OpenCommand.Execute(item);
        }
    }
}
