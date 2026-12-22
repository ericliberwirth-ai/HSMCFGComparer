namespace HSMCFGComparer.ViewModels.UndoRedo;

/// <summary>
/// Undo and redo stacks of the PAP editor with a limit of 100 steps.
/// A newly executed command clears the redo stack.
/// </summary>
public sealed class UndoStack
{
    public const int MaxSteps = 100;

    // Lists are used as stacks (last element = top) so that the oldest step can be dropped.
    private readonly List<IUndoableCommand> _undoCommands = new();
    private readonly List<IUndoableCommand> _redoCommands = new();

    /// <summary>Raised whenever CanUndo or CanRedo may have changed.</summary>
    public event EventHandler? Changed;

    public bool CanUndo => _undoCommands.Count > 0;
    public bool CanRedo => _redoCommands.Count > 0;
    public int UndoCount => _undoCommands.Count;
    public int RedoCount => _redoCommands.Count;

    /// <summary>Executes a command and makes it undoable.</summary>
    public void Execute(IUndoableCommand command)
    {
        command.Execute();
        _undoCommands.Add(command);
        if (_undoCommands.Count > MaxSteps)
        {
            _undoCommands.RemoveAt(0);
        }
        _redoCommands.Clear();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Undo()
    {
        if (!CanUndo) return;
        IUndoableCommand command = _undoCommands[^1];
        _undoCommands.RemoveAt(_undoCommands.Count - 1);
        command.Undo();
        _redoCommands.Add(command);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Redo()
    {
        if (!CanRedo) return;
        IUndoableCommand command = _redoCommands[^1];
        _redoCommands.RemoveAt(_redoCommands.Count - 1);
        command.Execute();
        _undoCommands.Add(command);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Removes all steps (e.g. when another flow chart is loaded).</summary>
    public void Clear()
    {
        _undoCommands.Clear();
        _redoCommands.Clear();
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
