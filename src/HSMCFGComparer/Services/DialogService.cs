using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using HSMCFGComparer.ViewModels;
using HSMCFGComparer.Views;

namespace HSMCFGComparer.Services;

/// <summary>
/// Avalonia implementation of IDialogService; all dialogs are modal to the main window.
/// </summary>
public sealed class DialogService : IDialogService
{
    private readonly Window _owner;

    public DialogService(Window owner)
    {
        _owner = owner;
    }

    public async Task<string?> OpenFileAsync(string title, string filterName, params string[] patterns)
    {
        IReadOnlyList<IStorageFile> files = await _owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType(filterName) { Patterns = patterns }]
        });
        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    public async Task<string?> SaveFileAsync(string title, string filterName, string extension, string? suggestedFileName)
    {
        IStorageFile? file = await _owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title,
            DefaultExtension = extension,
            SuggestedFileName = suggestedFileName,
            ShowOverwritePrompt = true,
            FileTypeChoices = [new FilePickerFileType(filterName) { Patterns = ["*." + extension] }]
        });
        return file?.TryGetLocalPath();
    }

    public async Task ShowErrorAsync(string message)
    {
        await ShowMessageAsync("Fehler", message, "OK");
    }

    public async Task<bool> ConfirmAsync(string title, string message)
    {
        int? pressed = await ShowMessageAsync(title, message, "Ja", "Nein");
        return pressed == 0;
    }

    public async Task ShowInfoAsync(string title, string message)
    {
        await ShowMessageAsync(title, message, "OK");
    }

    public async Task<bool> ShowParameterDialogAsync(ParameterViewModel viewModel)
    {
        return await new ParameterDialog(viewModel).ShowDialog<bool>(_owner);
    }

    public async Task<SaveChangesChoice> AskSaveChangesAsync(string message)
    {
        int? pressed = await ShowMessageAsync("Änderungen speichern?", message, "Ja", "Nein", "Abbrechen");
        return pressed switch
        {
            0 => SaveChangesChoice.Save,
            1 => SaveChangesChoice.Discard,
            _ => SaveChangesChoice.Cancel // also when the window is closed
        };
    }

    /// <summary>
    /// Shows a simple modal message window. Returns the index of the pressed button,
    /// or null if the window was closed without pressing a button.
    /// </summary>
    private async Task<int?> ShowMessageAsync(string title, string message, params string[] buttonTexts)
    {
        var dialog = new Window
        {
            Title = title,
            SizeToContent = SizeToContent.WidthAndHeight,
            CanResize = false,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };

        var buttonPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8
        };
        for (int i = 0; i < buttonTexts.Length; i++)
        {
            int index = i;
            var button = new Button
            {
                Content = buttonTexts[i],
                MinWidth = 80,
                HorizontalContentAlignment = HorizontalAlignment.Center
            };
            button.Click += (_, _) => dialog.Close(index);
            buttonPanel.Children.Add(button);
        }

        var content = new StackPanel { Margin = new Thickness(20), Spacing = 16, MaxWidth = 520 };
        content.Children.Add(new SelectableTextBlock { Text = message, TextWrapping = TextWrapping.Wrap });
        content.Children.Add(buttonPanel);
        dialog.Content = content;

        return await dialog.ShowDialog<int?>(_owner);
    }
}
