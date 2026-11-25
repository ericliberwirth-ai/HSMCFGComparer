using HSMCFGComparer.Models;

namespace HSMCFGComparer.Services;

/// <summary>
/// Common interface for analyses that check a student solution against a C program.
/// </summary>
public interface IAnalysisService
{
    string Name { get; }
    Task<ComparisonResult> CompareAsync(string cFilePath, FlowChart flowChart, CancellationToken ct = default);
}

/// <summary>
/// Thrown when the C compiler GCC cannot be started (not installed or not in PATH).
/// </summary>
public sealed class GccNotFoundException : Exception
{
    public GccNotFoundException(Exception? innerException = null)
        : base("GCC was not found.", innerException)
    {
    }
}
