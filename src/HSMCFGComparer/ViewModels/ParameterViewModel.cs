using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HSMCFGComparer.Models;

namespace HSMCFGComparer.ViewModels;

/// <summary>
/// View model of the parameter dialog (A3): one input field per parameter with range check.
/// </summary>
public partial class ParameterViewModel : ObservableObject
{
    public ParameterViewModel(ComparerSettings current, string compilerOptimization)
    {
        CompilerOptimization = compilerOptimization;
        var defaults = new ComparerSettings();

        Fields =
        [
            new("Kosten Knoten einfügen", "Abzug, wenn im PAP ein Element fehlt.", 0, 10, defaults.NodeInsertCost, current.NodeInsertCost),
            new("Kosten Knoten löschen", "Abzug, wenn der PAP ein überflüssiges Element enthält.", 0, 10, defaults.NodeDeleteCost, current.NodeDeleteCost),
            new("Kosten Knoten umbenennen", "Abzug, wenn ein Element falsch beschriftet ist.", 0, 10, defaults.NodeRelabelCost, current.NodeRelabelCost),
            new("Kosten Kante einfügen", "Abzug, wenn im PAP eine Verbindung fehlt.", 0, 10, defaults.EdgeInsertCost, current.EdgeInsertCost),
            new("Kosten Kante löschen", "Abzug, wenn der PAP eine überflüssige Verbindung enthält.", 0, 10, defaults.EdgeDeleteCost, current.EdgeDeleteCost),
            new("Gewichtung qualitativ/quantitativ", "Verhältnis von Art (qualitativ) und Anzahl (quantitativ) der Bestandteile beim Textvergleich.", 0, 1, defaults.AstQualtoQuantWeight, current.AstQualtoQuantWeight),
            new("Gewichtung Literale", "Anteil des reinen Zeichenvergleichs am Textvergleich.", 0, 1, defaults.AstLiteralWeight, current.AstLiteralWeight),
            new("Schwellwert Textgleichheit", "Ab dieser Ähnlichkeit (0 bis 1) gelten zwei Beschriftungen als gleich.", 0, 1, defaults.EqualThreshold, current.EqualThreshold)
        ];
        foreach (ParameterField field in Fields)
        {
            field.PropertyChanged += (_, _) => ApplyCommand.NotifyCanExecuteChanged();
        }
    }

    /// <summary>Raised when the dialog should close; true = values were applied.</summary>
    public event EventHandler<bool>? CloseRequested;

    public ObservableCollection<ParameterField> Fields { get; }

    public string CompilerOptimization { get; }

    /// <summary>The entered values; only valid after "Übernehmen".</summary>
    public ComparerSettings Result { get; private set; } = new();

    [RelayCommand]
    private void ResetToDefaults()
    {
        foreach (ParameterField field in Fields)
        {
            field.Reset();
        }
    }

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(this, false);

    /// <summary>"Übernehmen" is only possible if all inputs are valid (Nielsen heuristic 5).</summary>
    [RelayCommand(CanExecute = nameof(CanApply))]
    private void Apply()
    {
        Result = new ComparerSettings
        {
            NodeInsertCost = Fields[0].Value,
            NodeDeleteCost = Fields[1].Value,
            NodeRelabelCost = Fields[2].Value,
            EdgeInsertCost = Fields[3].Value,
            EdgeDeleteCost = Fields[4].Value,
            AstQualtoQuantWeight = Fields[5].Value,
            AstLiteralWeight = Fields[6].Value,
            EqualThreshold = Fields[7].Value
        };
        CloseRequested?.Invoke(this, true);
    }

    private bool CanApply() => Fields.All(field => field.IsValid);
}

/// <summary>
/// One parameter input field: label, explanation, allowed range and the entered text.
/// Accepts decimal comma and decimal point.
/// </summary>
public partial class ParameterField : ObservableObject
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");
    private readonly double _defaultValue;

    public ParameterField(string label, string explanation, double minimum, double maximum, double defaultValue, double value)
    {
        Label = label;
        Minimum = minimum;
        Maximum = maximum;
        _defaultValue = defaultValue;
        ToolTip = $"{explanation}\nBereich: {Format(minimum)} bis {Format(maximum)}, Standard: {Format(defaultValue)}";
        Text = Format(value);
    }

    public string Label { get; }
    public string ToolTip { get; }
    public double Minimum { get; }
    public double Maximum { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsValid))]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string _text = "";

    /// <summary>True if the text is a number within the allowed range.</summary>
    public bool IsValid => TryParse(Text, out double value) && value >= Minimum && value <= Maximum;

    /// <summary>Used by the view to show the field in red.</summary>
    public bool HasError => !IsValid;

    public double Value => TryParse(Text, out double value) ? value : _defaultValue;

    public void Reset() => Text = Format(_defaultValue);

    private static bool TryParse(string text, out double value) =>
        double.TryParse(text.Trim().Replace('.', ','), NumberStyles.Float, German, out value);

    private static string Format(double value) => value.ToString("0.0##", German);
}
