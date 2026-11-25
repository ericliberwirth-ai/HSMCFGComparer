using System.Text.Json;
using CfgCompLib;
using HSMCFGComparer.Models;

namespace HSMCFGComparer.Services;

/// <summary>
/// Stores the comparison parameters as JSON in the user's application data folder and
/// passes them to CfgCompLib.Configuration.
/// </summary>
public sealed class SettingsService : ISettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly string _settingsPath;

    public SettingsService()
        : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "HSMCFGComparer", "settings.json"))
    {
    }

    /// <summary>Constructor with a custom file path (used by tests).</summary>
    public SettingsService(string settingsPath)
    {
        _settingsPath = settingsPath;
    }

    public ComparerSettings Load()
    {
        try
        {
            if (File.Exists(_settingsPath))
            {
                return JsonSerializer.Deserialize<ComparerSettings>(File.ReadAllText(_settingsPath), JsonOptions)
                       ?? new ComparerSettings();
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            // Invalid or unreadable file: continue with the default values.
        }
        return new ComparerSettings();
    }

    public void Save(ComparerSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_settingsPath)!);
        File.WriteAllText(_settingsPath, JsonSerializer.Serialize(settings, JsonOptions));
    }

    public void Apply(ComparerSettings settings)
    {
        Configuration.NodeInsertCost = settings.NodeInsertCost;
        Configuration.NodeDeleteCost = settings.NodeDeleteCost;
        Configuration.NodeRelabelCost = settings.NodeRelabelCost;
        Configuration.EdgeInsertCost = settings.EdgeInsertCost;
        Configuration.EdgeDeleteCost = settings.EdgeDeleteCost;
        Configuration.AstQualtoQuantWeight = settings.AstQualtoQuantWeight;
        Configuration.AstLiteralWeight = settings.AstLiteralWeight;
        Configuration.EqualThreshold = settings.EqualThreshold;
    }

    public string GetCompilerOptimization()
    {
        try
        {
            string path = Path.Combine(AppContext.BaseDirectory, "CfgCompLibConfig.json");
            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            });
            string? value = document.RootElement.GetProperty("Settings").GetProperty("CompilerOptimization").GetString();
            return string.IsNullOrWhiteSpace(value) ? "-O1" : value;
        }
        catch (Exception ex) when (ex is IOException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return "-O1"; // default of CfgCompLib
        }
    }
}
