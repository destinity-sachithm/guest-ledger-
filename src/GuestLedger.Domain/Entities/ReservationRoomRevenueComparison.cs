namespace GuestLedger.Domain.Entities;

/// <summary>
/// Per-reservation room revenue comparison: BreakUp (GL) vs FolioDetails (FO)
/// With detailed breakdown and correction suggestions
/// </summary>
public class ReservationRoomRevenueComparison
{
    public int ReservationHeaderId { get; set; }
    public string ReservationNo { get; set; } = string.Empty;
    public string RoomNo { get; set; } = string.Empty;
    public string GuestName { get; set; } = string.Empty;

    // GL Side (FolioWisePostingBreakUp + Tax)
    public decimal GL_RoomCharge { get; set; }
    public decimal GL_RoomTax { get; set; }
    public decimal GL_Total => GL_RoomCharge + GL_RoomTax;
    public int GL_BreakUpCount { get; set; }

    // FO Side (FolioDetails + FoliowiseTaxDetails)
    public decimal FO_RoomCharge { get; set; }
    public decimal FO_RoomTax { get; set; }
    public decimal FO_Total => FO_RoomCharge + FO_RoomTax;
    public int FO_FolioCount { get; set; }

    // Differences
    public decimal Diff_RoomCharge => GL_RoomCharge - FO_RoomCharge;
    public decimal Diff_RoomTax => GL_RoomTax - FO_RoomTax;
    public decimal Diff_Total => GL_Total - FO_Total;

    // Per-tax-type breakdown
    public List<TaxTypeDetail> TaxBreakdown { get; set; } = new();

    // Transfer info
    public bool HasRoomTransfer { get; set; }

    // Issue flags
    public bool HasMismatch => Math.Abs(Diff_Total) > 0.5m;
    public bool HasChargeMismatch => Math.Abs(Diff_RoomCharge) > 0.5m;
    public bool HasTaxMismatch => Math.Abs(Diff_RoomTax) > 0.5m;
    // Note: Multiple BreakUp rows per reservation is NORMAL (Room=6, Food=8, Bev=3 are separate codes)
    // True duplicate = same ChargeCodeId appears twice for same date (not detectable at this level)
    public bool HasDuplicateBreakUp => false; // TODO: detect per-charge-code duplicates
    public bool HasDuplicateFolio => false;
    public bool IsMissingInBreakUp => GL_RoomCharge == 0 && FO_RoomCharge != 0;
    public bool IsMissingInFolio => FO_RoomCharge == 0 && GL_RoomCharge != 0;

    public string IssueType
    {
        get
        {
            if (!HasMismatch) return "OK";
            var issues = new List<string>();
            if (IsMissingInBreakUp) issues.Add("Missing in BreakUp");
            if (IsMissingInFolio) issues.Add("Missing in Folio");
            if (HasChargeMismatch && !IsMissingInBreakUp && !IsMissingInFolio) issues.Add("Charge Mismatch");
            if (HasTaxMismatch && !IsMissingInBreakUp && !IsMissingInFolio) issues.Add("Tax Mismatch");
            if (HasRoomTransfer) issues.Add("Room Transfer");
            return issues.Count > 0 ? string.Join(" | ", issues) : "OK";
        }
    }

    public string DetailBreakdown
    {
        get
        {
            var lines = new List<string>
            {
                $"Reservation: {ReservationNo} | Room: {RoomNo} | Guest: {GuestName}",
                "",
                $"--- BreakUp (GL Side) ---",
                $"Room Charge: {GL_RoomCharge:N2}",
                $"Room Tax: {GL_RoomTax:N2}",
                $"Total: {GL_Total:N2}",
                $"BreakUp Row Count: {GL_BreakUpCount}",
                "",
                $"--- FolioDetails (FO Side) ---",
                $"Room Charge: {FO_RoomCharge:N2}",
                $"Room Tax: {FO_RoomTax:N2}",
                $"Total: {FO_Total:N2}",
                $"Folio Entry Count: {FO_FolioCount}",
                "",
                $"--- Differences ---",
                $"Charge Diff: {Diff_RoomCharge:N2}",
                $"Tax Diff: {Diff_RoomTax:N2}",
                $"Total Diff: {Diff_Total:N2}",
                HasRoomTransfer ? "\nRoom Transfer detected for this reservation" : "",
                TaxBreakdown.Count > 0 ? "\n--- Tax Per Type ---" : "",
                TaxBreakdown.Count > 0 ? string.Join("\n", TaxBreakdown.Select(t =>
                    $"{t.TaxType}: BreakUp={t.GlAmount:N2}, Folio={t.FoAmount:N2}, Diff={t.Difference:N2}" +
                    (t.IsMissingInFolio ? " [MISSING IN FOLIO]" : "") +
                    (t.IsMissingInBreakUp ? " [MISSING IN BREAKUP]" : ""))) : ""
            };
            return string.Join("\n", lines.Where(l => l != null));
        }
    }

    public string CorrectionSuggestion
    {
        get
        {
            if (HasDuplicateBreakUp)
                return $"DUPLICATE BREAKUP: {GL_BreakUpCount} rows in FolioWisePostingBreakUp for this reservation on this date.\n" +
                       $"Root Cause: DayEnd_CompleteDayEnd processes this reservation {GL_BreakUpCount} times (ISSUE RR-002).\n" +
                       $"Action: Keep 1 BreakUp row, remove {GL_BreakUpCount - 1} duplicates.\n" +
                       $"Revenue overstated by: {GL_RoomCharge * (GL_BreakUpCount - 1) / GL_BreakUpCount:N2}\n" +
                       $"Fix in source: Add deduplication to #tempInhouseReservationHeadersToBreakUp before WHILE loop.";

            if (HasDuplicateFolio)
                return $"DUPLICATE FOLIO: {FO_FolioCount} folio entries for room charge on this reservation.\n" +
                       $"Root Cause: Room charge posted more than once — possibly from Folio_U_CreateFolioHeaderIfNotExists (ISSUE RR-006).\n" +
                       $"Action: Keep 1 folio entry, void {FO_FolioCount - 1} duplicates.\n" +
                       $"Guest overcharged by: {FO_RoomCharge * (FO_FolioCount - 1) / FO_FolioCount:N2}";

            if (IsMissingInBreakUp)
                return $"MISSING IN BREAKUP: Folio shows room charge of {FO_Total:N2} but BreakUp has no row.\n" +
                       $"Root Cause: Night audit BreakUp calculation missed this reservation (ISSUE RR-001).\n" +
                       $"Or: Reservation was checked out before BreakUp ran.\n" +
                       $"Action: Re-run BreakUp for this reservation using Reservation_T_FolioWisePostingBreakUp_Save.\n" +
                       $"GL Impact: Room revenue missing from GL by {FO_Total:N2}.";

            if (IsMissingInFolio)
                return $"MISSING IN FOLIO: BreakUp shows {GL_Total:N2} but no folio entry found.\n" +
                       $"Root Cause: Room charge was voided from folio (hard DELETE), or folio not created.\n" +
                       $"Check: Was the folio voided? Check VoidExtraPostingDetails.\n" +
                       $"Or: Folio_U_CreateFolioHeaderIfNotExists failed to create FolioHeader.\n" +
                       $"GL Impact: BreakUp/GL shows revenue but guest was not charged.";

            if (HasChargeMismatch && HasTaxMismatch)
                return $"CHARGE + TAX MISMATCH:\n" +
                       $"Charge: BreakUp={GL_RoomCharge:N2}, Folio={FO_RoomCharge:N2}, Diff={Diff_RoomCharge:N2}\n" +
                       $"Tax: BreakUp={GL_RoomTax:N2}, Folio={FO_RoomTax:N2}, Diff={Diff_RoomTax:N2}\n" +
                       $"Root Cause: BreakUp recalculated with different rate than what was posted to folio.\n" +
                       (HasRoomTransfer ? "Room Transfer detected — rate may have changed after transfer.\n" : "") +
                       $"Check: Was rate changed mid-stay? BreakUp recalculates ALL nights (ISSUE RR-001).\n" +
                       $"Action: Verify contracted rate vs posted rate. Adjust folio if wrong.";

            if (HasChargeMismatch)
                return $"CHARGE MISMATCH: BreakUp={GL_RoomCharge:N2}, Folio={FO_RoomCharge:N2}, Diff={Diff_RoomCharge:N2}\n" +
                       (HasRoomTransfer ? "Room Transfer detected — charge may include old room rate.\n" : "") +
                       $"Root Cause: BreakUp amount differs from folio posted amount.\n" +
                       $"Check: Is the rate correct? Was there a rate change or discount applied to folio?\n" +
                       $"Action: If BreakUp is correct, adjust folio by {Math.Abs(Diff_RoomCharge):N2}.";

            if (HasTaxMismatch)
            {
                var taxDetail = TaxBreakdown.Count > 0
                    ? "\n\nTax breakdown per type:\n" + string.Join("\n", TaxBreakdown.Select(t =>
                        $"  {t.TaxType}: BreakUp={t.GlAmount:N2}, Folio={t.FoAmount:N2}, Diff={t.Difference:N2}" +
                        (t.IsMissingInFolio ? " → TAX MISSING IN FOLIO" : "") +
                        (t.IsMissingInBreakUp ? " → TAX MISSING IN BREAKUP" : "")))
                    : "";
                var missingTypes = TaxBreakdown.Where(t => t.IsMissingInFolio).Select(t => t.TaxType).ToList();
                var missingNote = missingTypes.Count > 0
                    ? $"\n\nMissing tax types in Folio: {string.Join(", ", missingTypes)}\n" +
                      $"Root Cause: These taxes exist in BreakUp but were NOT posted to the folio. " +
                      $"The night audit calculated them but folio posting failed or was skipped."
                    : "";
                return $"TAX MISMATCH: BreakUp Tax={GL_RoomTax:N2}, Folio Tax={FO_RoomTax:N2}, Diff={Diff_RoomTax:N2}\n" +
                       $"Root Cause: Tax calculated differently between BreakUp and Folio.\n" +
                       $"Check: Tax is calculated client-side (ISSUE EP-004). Was TaxGroupId correct?\n" +
                       $"Action: Recalculate tax on the room charge amount. Adjust folio tax by {Math.Abs(Diff_RoomTax):N2}." +
                       taxDetail + missingNote;
            }

            return "No correction needed.";
        }
    }

    public string TaxBreakdownDetail
    {
        get
        {
            if (TaxBreakdown.Count == 0) return "";
            var lines = TaxBreakdown
                .Where(t => Math.Abs(t.Difference) > 0.01m)
                .Select(t => $"• {t.TaxType}: BreakUp={t.GlAmount:N2}, Folio={t.FoAmount:N2}, Diff={t.Difference:N2}" +
                             (t.IsMissingInFolio ? " ⚠ MISSING IN FOLIO" : "") +
                             (t.IsMissingInBreakUp ? " ⚠ MISSING IN BREAKUP" : ""));
            return string.Join("\n", lines);
        }
    }
}

public class TaxTypeDetail
{
    public string TaxType { get; set; } = string.Empty;
    public decimal GlAmount { get; set; }
    public decimal FoAmount { get; set; }
    public decimal Difference => GlAmount - FoAmount;
    public bool HasMismatch => Math.Abs(Difference) > 0.01m;
    public bool IsMissingInFolio => FoAmount == 0 && GlAmount != 0;
    public bool IsMissingInBreakUp => GlAmount == 0 && FoAmount != 0;
}
