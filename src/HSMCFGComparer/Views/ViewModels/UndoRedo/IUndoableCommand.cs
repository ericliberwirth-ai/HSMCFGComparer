namespace HSMCFGComparer.ViewModels.UndoRedo;

/// <summary>
/// A change in the PAP editor that can be undone and redone (command pattern, SPEC 6.3).
/// </summary>
public interface IUndoableCommand
{
    /// <summary>Short description of the change (e.g. "Element einfügen").</summary>
    string Description { get; }

    void Execute();
    void Undo();
}
