using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using HSMCFGComparer.Models;

namespace HSMCFGComparer.ViewModels;

/// <summary>
/// View model of the result area: score, German messages, compiler output and hints.
/// </summary>
public partial class ResultViewModel : ObservableObject
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");
    private bool _hasResult;

    /// <summary>Raised when a message that belongs to a flow chart element is clicked; argument = draw.io id.</summary>
    public event EventHandler<string>? NodeSelectionRequested;

    /// <summary>Hint or summary text (e.g. before the first comparison, full match, compiler error).</summary>
    [ObservableProperty]
    private string _infoText = "Noch kein Vergleich durchgeführt. Klicken Sie auf ‚Vergleich starten‘.";

    /// <summary>E.g. "Bewertung: 17 / 20 Punkte (85,00 %)"; empty if there is no score.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasScore))]
    private string _scoreText = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCompilerOutput))]
    private string _compilerOutput = "";

    /// <summary>True if the flow chart was changed after the comparison.</summary>
    [ObservableProperty]
    private bool _isOutdated;

    [ObservableProperty]
    private ResultMessage? _selectedMessage;

    public ObservableCollection<ResultMessage> Messages { get; } = new();

    public bool HasScore => ScoreText.Length > 0;
    public bool HasCompilerOutput => CompilerOutput.Length > 0;

    /// <summary>Shows the result of a comparison.</summary>
    public void Show(ComparisonResult result)
    {
        Clear();
        _hasResult = true;

        if (!result.CompiledSuccessfully)
        {
            InfoText = "Das C-Programm konnte nicht kompiliert werden:";
            CompilerOutput = result.CompilerOutput ?? "";
            return;
        }

        ScoreText = string.Format(German, "Bewertung: {0:0.##} / {1:0.##} Punkte ({2:0.00} %)",
            result.ReceivedPoints, result.MaxPoints, result.Percentage);
        if (result.Messages.Count == 0)
        {
            InfoText = "PAP und C-Programm stimmen überein.";
        }
        foreach (ResultMessage message in result.Messages)
        {
            Messages.Add(message);
        }
    }

    /// <summary>Shows a single hint instead of a result (e.g. "Der PAP enthält noch keine Elemente.").</summary>
    public void ShowInfo(string text)
    {
        Clear();
        _hasResult = false;
        InfoText = text;
    }

    /// <summary>Called when the flow chart changes: the shown result is no longer valid.</summary>
    public void MarkOutdated()
    {
        if (_hasResult)
        {
            IsOutdated = true;
        }
    }

    partial void OnSelectedMessageChanged(ResultMessage? value)
    {
        if (value?.RelatedNodeId is { } nodeId)
        {
            NodeSelectionRequested?.Invoke(this, nodeId);
        }
    }

    private void Clear()
    {
        Messages.Clear();
        SelectedMessage = null;
        InfoText = "";
        ScoreText = "";
        CompilerOutput = "";
        IsOutdated = false;
    }
}
