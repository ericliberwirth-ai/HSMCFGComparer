namespace HSMCFGComparer.Services;

/// <summary>
/// Shows file pickers and message dialogs, so that view models do not depend on windows.
/// </summary>
public interface IDialogService
{
    /// <summary>Shows an "open file" dialog. Returns the selected path or null if cancelled.</summary>
    Task<string?> OpenFileAsync(string title, string filterName, params string[] patterns);

    /// <summary>Shows a "save file" dialog. Returns the selected path or null if cancelled.</summary>
    Task<string?> SaveFileAsync(string title, string filterName, string extension, string? suggestedFileName);

    /// <summary>Shows an error message with an "OK" button.</summary>
    Task ShowErrorAsync(string message);

    /// <summary>Shows a yes/no question. Returns true for "Ja".</summary>
    Task<bool> ConfirmAsync(string title, string message);

    /// <summary>Shows an information text with an "OK" button (e.g. help).</summary>
    Task ShowInfoAsync(string title, string message);

    /// <summary>Shows the parameter dialog. Returns true if the user clicked "Übernehmen".</summary>
    Task<bool> ShowParameterDialogAsync(ViewModels.ParameterViewModel viewModel);

    /// <summary>Asks whether unsaved changes should be saved ("Ja / Nein / Abbrechen").</summary>
    Task<SaveChangesChoice> AskSaveChangesAsync(string message);
}

/// <summary>
/// Answer of the "Änderungen speichern?" dialog.
/// </summary>
public enum SaveChangesChoice
{
    Save,
    Discard,
    Cancel
}
