namespace GuestLedger.Domain.Entities;

/// <summary>
/// Per-date GL category comparison: eFinancials AccTxnDetails vs BreakUp/AI
/// Shows which revenue category has the wrong amount in GL
/// </summary>
public class GlCategoryComparison
{
    public string Category { get; set; } = string.Empty;
    public string GlNarration { get; set; } = string.Empty;
    public decimal GlAmount { get; set; }
    public decimal AiAmount { get; set; }
    public decimal Difference => GlAmount - AiAmount;
    public bool HasMismatch => Math.Abs(Difference) > 0.5m;
}

/// <summary>
/// Full GL breakdown response for a selected date
/// </summary>
public class GlBreakdownResponse
{
    public int PropertyId { get; set; }
    public string Date { get; set; } = string.Empty;
    public List<GlCategoryComparison> Categories { get; set; } = new();
    public int MismatchCount => Categories.Count(c => c.HasMismatch);
    public decimal TotalGlAmount => Categories.Sum(c => c.GlAmount);
    public decimal TotalAiAmount => Categories.Sum(c => c.AiAmount);
    public decimal TotalDifference => TotalGlAmount - TotalAiAmount;
}
