using Avalonia.Controls;
using HSMCFGComparer.ViewModels;

namespace HSMCFGComparer.Views;

/// <summary>
/// Modal dialog for the comparison parameters. The code-behind only closes the window
/// when the view model asks for it.
/// </summary>
public partial class ParameterDialog : Window
{
    public ParameterDialog()
    {
        InitializeComponent();
    }

    public ParameterDialog(ParameterViewModel viewModel) : this()
    {
        DataContext = viewModel;
        viewModel.CloseRequested += (_, applied) => Close(applied);
    }
}
