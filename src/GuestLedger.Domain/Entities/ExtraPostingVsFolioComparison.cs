namespace GuestLedger.Domain.Entities;

/// <summary>
/// Compares ExtraPostingDetails vs FolioDetails per document number
/// Checks: missing, duplicate, amount, tax, DRCR, IsBillToRoom issues
/// </summary>
public class ExtraPostingVsFolioComparison
{
    public string DocumentNo { get; set; } = string.Empty;
    public string? RefDocNo { get; set; }
    public int ReservationHeaderId { get; set; }
    public string? ReservationNo { get; set; }
    public string? RoomNo { get; set; }
    public string? DRCR { get; set; }
    public bool IsBillToRoom { get; set; }

    // Extra Posting side
    public decimal EP_ChargeAmount { get; set; }    // WITH tax (total)
    public decimal EP_OrginalAmount { get; set; }   // WITHOUT tax (net)
    public decimal EP_TaxAmount { get; set; }       // From ExtraPostingDetailWiseTaxes

    // Folio side
    public decimal Folio_ChargeAmount { get; set; } // WITHOUT tax (net)
    public decimal Folio_TaxAmount { get; set; }    // From FoliowiseTaxDetails
    public int Folio_EntryCount { get; set; }
    public string? Folio_DRCR { get; set; }

    // Validations
    public decimal Diff_NetAmount => EP_OrginalAmount - Folio_ChargeAmount;
    public decimal Diff_TaxAmount => EP_TaxAmount - Folio_TaxAmount;
    public decimal Diff_TotalAmount => EP_ChargeAmount - (Folio_ChargeAmount + Folio_TaxAmount);
    public bool EP_AmountConsistent => Math.Abs(EP_ChargeAmount - (EP_OrginalAmount + EP_TaxAmount)) < 0.5m;

    // Issue flags
    public bool IsMissingInFolio => EP_OrginalAmount != 0 && Folio_ChargeAmount == 0 && Folio_EntryCount == 0;
    public bool IsOrphanInFolio => EP_OrginalAmount == 0 && Folio_ChargeAmount != 0;
    public bool IsDuplicateInFolio => Folio_EntryCount > 1;
    public bool HasNetAmountMismatch => !IsMissingInFolio && !IsOrphanInFolio && Math.Abs(Diff_NetAmount) > 0.5m;
    public bool HasTaxMismatch => !IsMissingInFolio && !IsOrphanInFolio && Math.Abs(Diff_TaxAmount) > 0.5m;
    public bool HasDRCRMismatch => !IsMissingInFolio && !IsOrphanInFolio && DRCR != null && Folio_DRCR != null && DRCR != Folio_DRCR;
    public bool HasBillToRoomIssue => !IsBillToRoom && Folio_EntryCount > 0; // Not Bill To Room but has folio entry
    public bool HasEPAmountIssue => !EP_AmountConsistent; // ChargeAmount ≠ OrginalAmount + Tax

    public bool HasAnyIssue => IsMissingInFolio || IsOrphanInFolio || IsDuplicateInFolio ||
                               HasNetAmountMismatch || HasTaxMismatch || HasDRCRMismatch ||
                               HasBillToRoomIssue || HasEPAmountIssue;

    public string IssueType
    {
        get
        {
            var issues = new List<string>();
            if (IsMissingInFolio) issues.Add("Missing in Folio");
            if (IsOrphanInFolio) issues.Add("Orphan Folio Entry");
            if (IsDuplicateInFolio) issues.Add($"Duplicate ({Folio_EntryCount}x)");
            if (HasNetAmountMismatch) issues.Add("Amount Mismatch");
            if (HasTaxMismatch) issues.Add("Tax Mismatch");
            if (HasDRCRMismatch) issues.Add("DR/CR Wrong");
            if (HasBillToRoomIssue) issues.Add("Not Bill To Room");
            if (HasEPAmountIssue) issues.Add("EP Amount Wrong");
            return issues.Count > 0 ? string.Join(" | ", issues) : "OK";
        }
    }

    public string DetailBreakdown
    {
        get
        {
            var lines = new List<string>();
            lines.Add($"Document: {DocumentNo}");
            lines.Add($"EP Net Amount: {EP_OrginalAmount:N2}");
            lines.Add($"EP Tax Amount: {EP_TaxAmount:N2}");
            lines.Add($"EP Total (with tax): {EP_ChargeAmount:N2}");
            lines.Add($"Folio Charge: {Folio_ChargeAmount:N2}");
            lines.Add($"Folio Tax: {Folio_TaxAmount:N2}");
            lines.Add($"Folio Total: {Folio_ChargeAmount + Folio_TaxAmount:N2}");
            lines.Add($"Folio Entries: {Folio_EntryCount}");
            lines.Add($"EP DR/CR: {DRCR} | Folio DR/CR: {Folio_DRCR}");
            lines.Add($"IsBillToRoom: {IsBillToRoom}");
            return string.Join("\n", lines);
        }
    }

    public string CorrectionSuggestion
    {
        get
        {
            if (IsDuplicateInFolio)
                return $"DUPLICATE FOUND: {Folio_EntryCount} folio entries for document {DocumentNo}.\n" +
                       $"Action: Remove {Folio_EntryCount - 1} duplicate folio entries. Keep only 1.\n" +
                       $"Check: Was this posted twice by POS retry or manual double-post?\n" +
                       $"GL Impact: Revenue overstated by {Folio_ChargeAmount * (Folio_EntryCount - 1) / Folio_EntryCount:N2}. Reverse the duplicate.";

            if (IsMissingInFolio)
                return $"MISSING IN FOLIO: Extra posting {DocumentNo} exists but no folio entry found.\n" +
                       $"Action: Check if this posting was voided from folio but not from ExtraPostingDetails.\n" +
                       $"Or: Posting was created but FolioHeader not linked. Check Folio_U_CreateFolioHeaderIfNotExists.\n" +
                       $"GL Impact: Guest balance may be incorrect — charge exists in extra posting but not reflected in folio.";

            if (IsOrphanInFolio)
                return $"ORPHAN FOLIO: Folio entry exists for {DocumentNo} but no extra posting found.\n" +
                       $"Action: Check if extra posting was voided (hard DELETE) after folio was created.\n" +
                       $"Check VoidExtraPostingDetails for this document.\n" +
                       $"GL Impact: Folio shows charge but source posting is missing — audit trail broken.";

            if (HasNetAmountMismatch)
                return $"AMOUNT MISMATCH: EP net={EP_OrginalAmount:N2}, Folio charge={Folio_ChargeAmount:N2}, Diff={Diff_NetAmount:N2}\n" +
                       $"Action: Check if amount was modified after posting. Look for admin corrections.\n" +
                       $"If EP > Folio: Folio under-charged — post additional {Math.Abs(Diff_NetAmount):N2}\n" +
                       $"If EP < Folio: Folio over-charged — reverse {Math.Abs(Diff_NetAmount):N2}";

            if (HasTaxMismatch)
                return $"TAX MISMATCH: EP tax={EP_TaxAmount:N2}, Folio tax={Folio_TaxAmount:N2}, Diff={Diff_TaxAmount:N2}\n" +
                       $"Action: Tax calculated differently between ExtraPostingDetailWiseTaxes and FoliowiseTaxDetails.\n" +
                       $"Check: Was tax calculated client-side? Was TaxGroupId correct at posting time?\n" +
                       $"GL Impact: Tax payable is {(Diff_TaxAmount > 0 ? "overstated" : "understated")} by {Math.Abs(Diff_TaxAmount):N2}";

            if (HasDRCRMismatch)
                return $"DR/CR MISMATCH: EP posted as '{DRCR}' but Folio has '{Folio_DRCR}'.\n" +
                       $"Action: This means the posting direction is wrong — charge vs credit is reversed.\n" +
                       $"CRITICAL: Revenue is posted in wrong direction. Reverse and re-post with correct DR/CR.";

            if (HasBillToRoomIssue)
                return $"BILL TO ROOM FLAG: IsBillToRoom=0 but folio entry exists for {DocumentNo}.\n" +
                       $"Action: This posting was not flagged as Bill To Room but still created a folio entry.\n" +
                       $"Check: Was this a direct room posting or manual entry? Verify the posting path.";

            if (HasEPAmountIssue)
                return $"EP AMOUNT INCONSISTENT: ChargeAmount={EP_ChargeAmount:N2} but OrginalAmount+Tax={EP_OrginalAmount + EP_TaxAmount:N2}\n" +
                       $"Difference: {EP_ChargeAmount - (EP_OrginalAmount + EP_TaxAmount):N2}\n" +
                       $"Action: ExtraPosting.ChargeAmount should = OrginalAmount + Tax. Data integrity issue.\n" +
                       $"Check: Was tax modified after posting? Was amount manually corrected?";

            return "No correction needed.";
        }
    }
}
