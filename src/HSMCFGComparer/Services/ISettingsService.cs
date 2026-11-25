using HSMCFGComparer.Models;

namespace HSMCFGComparer.Services;

/// <summary>
/// Loads, saves and applies the comparison parameters (SPEC 6.4).
/// </summary>
public interface ISettingsService
{
    /// <summary>Loads the parameters from %APPDATA%/HSMCFGComparer/settings.json (defaults if missing or invalid).</summary>
    ComparerSettings Load();

    void Save(ComparerSettings settings);

    /// <summary>Sets the parameters on the static properties of CfgCompLib.Configuration.</summary>
    void Apply(ComparerSettings settings);

    /// <summary>Compiler optimization from CfgCompLibConfig.json (display only).</summary>
    string GetCompilerOptimization();
}
