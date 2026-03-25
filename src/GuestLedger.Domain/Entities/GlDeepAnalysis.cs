namespace GuestLedger.Domain.Entities;

/// <summary>
/// Single row comparing GL (eFinancials) vs BreakUp (revenue + tax) per category
/// </summary>
public class CategoryComparisonRow
{
    public string Category { get; set; } = string.Empty;
    public string GlNarration { get; set; } = string.Empty;

    // GL side (eFinancials AccTxnDetails)
    public decimal GlAmount { get; set; }

    // BreakUp side
    public decimal BreakUpRevenue { get; set; }
    public decimal BreakUpTax { get; set; }
    public decimal BreakUpTotal => BreakUpRevenue + BreakUpTax;

    // Difference
    public decimal Difference => GlAmount - BreakUpTotal;
    public bool HasMismatch => Math.Abs(Difference) > 0.5m;
}

/// <summary>
/// BreakUp revenue per Room Category + Charge Code
/// </summary>
public class BreakUpCategoryRow
{
    public string RoomCategory { get; set; } = string.Empty;
    public string ChargeCode { get; set; } = string.Empty;
    public decimal Revenue { get; set; }
    public decimal Tax { get; set; }
    public decimal Total => Revenue + Tax;
    public decimal Amount => Revenue;
}

/// <summary>
/// Tax breakdown by Tax Type
/// </summary>
public class BreakUpTaxRow
{
    public string TaxType { get; set; } = string.Empty;
    public decimal Amount { get; set; }
}

public class TaxBreakdownItem
{
    public string TaxType { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public decimal Percentage { get; set; }
}

public class CategoryTaxComparison
{
    public string ChargeCode { get; set; } = string.Empty;
    public decimal ChargeTotal { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal GrandTotal => ChargeTotal + TaxTotal;
    public decimal ExpectedTaxRate => ChargeTotal != 0 ? Math.Round(TaxTotal / ChargeTotal * 100, 2) : 0;
    public List<TaxBreakdownItem> TaxBreakdown { get; set; } = new();
}

public class RoomCategoryComparison
{
    public string RoomCategory { get; set; } = string.Empty;
    public decimal BreakUp_Revenue { get; set; }
    public decimal BreakUp_Tax { get; set; }
    public decimal BreakUp_Total => BreakUp_Revenue + BreakUp_Tax;
    public decimal Folio_Revenue { get; set; }
    public decimal Folio_Tax { get; set; }
    public decimal Folio_Total => Folio_Revenue + Folio_Tax;
    public decimal Diff_Revenue => BreakUp_Revenue - Folio_Revenue;
    public decimal Diff_Tax => BreakUp_Tax - Folio_Tax;
    public decimal Diff_Total => BreakUp_Total - Folio_Total;
    public bool HasMismatch => Math.Abs(Diff_Total) > 0.5m;
}

public class MissingFolioNight
{
    public int ReservationHeaderId { get; set; }
    public string ReservationNo { get; set; } = string.Empty;
    public string RoomNo { get; set; } = string.Empty;
    public string GuestName { get; set; } = string.Empty;
    public bool HasReservationNight { get; set; }
    public bool HasFolioCharge { get; set; }
    public string Issue { get; set; } = string.Empty;
}

/// <summary>
/// GL narration parsed into Room Category × Charge Code, compared with BreakUp
/// e.g. "Room Charge : Deluxe Room King" → GlChargeType="Room Charge", RoomCategory="Deluxe Room King", ChargeCode="Accommodation"
/// </summary>
public class GlNarrationComparison
{
    public string RoomCategory { get; set; } = string.Empty;
    public string ChargeCode { get; set; } = string.Empty;
    public string GlChargeType { get; set; } = string.Empty;
    public string TxnNo { get; set; } = string.Empty;
    public decimal GlAmount { get; set; }
    public decimal BreakUpAmount { get; set; }
    public decimal Difference => GlAmount - BreakUpAmount;
    public bool HasMismatch => Math.Abs(Difference) > 0.5m;
    public string Narration { get; set; } = string.Empty;
}

/// <summary>
/// GL entries that don't match the "ChargeType : RoomCategory" pattern (taxes, Room Sale, rebates etc.)
/// </summary>
public class GlUnmatchedEntry
{
    public string TxnNo { get; set; } = string.Empty;
    public string Narration { get; set; } = string.Empty;
    public string AccCode { get; set; } = string.Empty;
    public string DrCr { get; set; } = string.Empty;
    public decimal Amount { get; set; }
}

/// <summary>
/// Investigation of a single GL transaction — what happened, why, and how to fix
/// </summary>
public class GlTransactionDiagnosis
{
    public string TxnNo { get; set; } = string.Empty;
    public string TxnType { get; set; } = string.Empty;        // "Night Audit" / "Manual Entry" / "Batch Entry"
    public string TxnPrefix { get; set; } = string.Empty;      // J, B, etc.
    public DateTime BusinessDate { get; set; }
    public DateTime PostedDate { get; set; }
    public int DaysAfterBusinessDate { get; set; }
    public decimal RoomSaleAmount { get; set; }                 // DR side (guest ledger)
    public decimal RevenueTotal { get; set; }                   // Sum of CR revenue entries
    public decimal TaxTotal { get; set; }                       // Sum of CR tax entries
    public int EntryCount { get; set; }
    public List<string> NarrationSummary { get; set; } = new(); // Key entries in this txn
    public string Diagnosis { get; set; } = string.Empty;       // What happened
    public string Impact { get; set; } = string.Empty;          // How it affects guest ledger
    public string CorrectionAction { get; set; } = string.Empty;// How to fix
    public string Severity { get; set; } = string.Empty;        // "info" / "warning" / "error"
    public List<GlCorrectionEntry> CorrectionEntries { get; set; } = new();
}

/// <summary>
/// Suggested GL journal entry line to correct the issue
/// </summary>
public class GlCorrectionEntry
{
    public string AccountName { get; set; } = string.Empty;
    public string AccCode { get; set; } = string.Empty;
    public decimal DebitAmount { get; set; }
    public decimal CreditAmount { get; set; }
    public string Narration { get; set; } = string.Empty;
}

/// <summary>
/// Overall correction summary — root cause + what to do
/// </summary>
public class CorrectionSuggestion
{
    public string RootCause { get; set; } = string.Empty;        // "GL Manual Entry" / "Front Office Error" / "BreakUp Calculation Error"
    public string Description { get; set; } = string.Empty;
    public string Severity { get; set; } = string.Empty;          // "error" / "warning"
    public List<string> Steps { get; set; } = new();              // Step-by-step fix
    public List<GlCorrectionEntry> JournalEntries { get; set; } = new();
}

public class GlDeepAnalysisResponse
{
    public int PropertyId { get; set; }
    public string Date { get; set; } = string.Empty;

    // Main comparison: GL vs BreakUp+Tax per category
    public List<CategoryComparisonRow> CategoryComparisons { get; set; } = new();

    // BreakUp by Room Category + Charge Code
    public List<BreakUpCategoryRow> BreakUpCategories { get; set; } = new();
    public decimal BreakUpTotal => BreakUpCategories.Sum(c => c.Revenue);

    // BreakUp Tax by Tax Type
    public List<BreakUpTaxRow> BreakUpTaxes { get; set; } = new();
    public decimal BreakUpTaxTotal => BreakUpTaxes.Sum(t => t.Amount);

    // GL Tax amounts (from AccTxnDetails narrations)
    public List<BreakUpTaxRow> GlTaxes { get; set; } = new();
    public decimal GlTaxTotal => GlTaxes.Sum(t => t.Amount);

    // Per charge code tax comparison
    public List<CategoryTaxComparison> CategoryTaxComparisons { get; set; } = new();

    // BreakUp vs Folio per Room Category
    public List<RoomCategoryComparison> RoomCategoryComparisons { get; set; } = new();

    // GL narration vs BreakUp per Room Category × Charge Code
    public List<GlNarrationComparison> NarrationComparisons { get; set; } = new();

    // GL entries not matching room category pattern (taxes, Room Sale, rebates)
    public List<GlUnmatchedEntry> GlUnmatchedEntries { get; set; } = new();

    // Transaction investigation — diagnosis per TxnNo
    public List<GlTransactionDiagnosis> TransactionDiagnoses { get; set; } = new();

    // Correction suggestions
    public List<CorrectionSuggestion> CorrectionSuggestions { get; set; } = new();

    // Missing folio nights
    public List<MissingFolioNight> MissingNights { get; set; } = new();
}
