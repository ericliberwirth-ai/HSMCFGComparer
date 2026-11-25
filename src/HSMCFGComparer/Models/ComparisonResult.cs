namespace HSMCFGComparer.Models;

/// <summary>
/// Result of comparing a flow chart with the control flow graph of a C program.
/// </summary>
public sealed record ComparisonResult(
    bool CompiledSuccessfully,
    string? CompilerOutput,
    double ReceivedPoints, double MaxPoints, double Percentage,
    (double NodeInsert, double NodeDelete, double NodeRelabel, double EdgeInsert, double EdgeDelete) SplitCosts,
    IReadOnlyList<ResultMessage> Messages,
    IReadOnlySet<string> DeviatingNodeIds);

/// <summary>
/// A single message of the comparison (German text, original English text, related flow chart node if any).
/// </summary>
public sealed record ResultMessage(string Text, string OriginalText, string? RelatedNodeId);
