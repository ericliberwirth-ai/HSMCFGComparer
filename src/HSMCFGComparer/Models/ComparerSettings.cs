namespace HSMCFGComparer.Models;

/// <summary>
/// Comparison parameters of the CFGComparer; names match the properties of CfgCompLib.Configuration.
/// </summary>
public sealed class ComparerSettings
{
    public double NodeInsertCost { get; set; } = 2.0;
    public double NodeDeleteCost { get; set; } = 1.0;
    public double NodeRelabelCost { get; set; } = 1.0;
    public double EdgeInsertCost { get; set; } = 1.0;
    public double EdgeDeleteCost { get; set; } = 1.0;
    public double AstQualtoQuantWeight { get; set; } = 0.5;
    public double AstLiteralWeight { get; set; } = 0.5;
    public double EqualThreshold { get; set; } = 0.8;
}
