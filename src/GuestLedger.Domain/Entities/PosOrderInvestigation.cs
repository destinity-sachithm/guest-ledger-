namespace GuestLedger.Domain.Entities;

/// <summary>
/// Investigation result for a POS order mismatch — checks void status + suggests GL correction
/// </summary>
public class PosOrderInvestigation
{
    public string OrderNo { get; set; } = string.Empty;
    public decimal PosAmount { get; set; }
    public decimal FoAmount { get; set; }

    // Is it voided in FO? (VoidExtraPostingDetails)
    public bool IsVoidedInFo { get; set; }
    public DateTime? FoVoidDate { get; set; }

    // Was there a void request? (ExtraPosting_T_Void_ByDocumentNo_SP_Para)
    public bool HasVoidRequest { get; set; }
    public string? VoidRequestDocumentNo { get; set; }
    public DateTime? VoidRequestDate { get; set; }

    // Is it voided in POS? (Categlog_vrV2..VoidBillHeader)
    public bool IsVoidedInPos { get; set; }

    // Is the bill still active in POS? (Categlog_vrV2..BillHeader)
    public bool IsActiveInPos { get; set; }

    // Bill total vs payment breakdown
    public decimal PosBillTotal { get; set; }       // BillHeader.BillTotal
    public decimal PosBillToRoomAmount { get; set; } // Paytrans WHERE PayCode='BR'
    public decimal PosOtherPayments { get; set; }    // Paytrans WHERE PayCode<>'BR' (cash, card, advance, etc.)
    public bool HasSplitPayment => PosBillToRoomAmount > 0 && PosOtherPayments > 0;
    public bool HasBillAmountMismatch => Math.Abs(PosBillTotal - (PosBillToRoomAmount + PosOtherPayments)) > 0.5m;
    public bool HasFoOvercharge => FoAmount > 0 && Math.Abs(FoAmount - PosBillTotal) < 0.5m && PosBillToRoomAmount < PosBillTotal;
    // FO charged full bill but only Bill To Room portion should have been charged

    public string Diagnosis
    {
        get
        {
            // Check split payment overcharge first (most common hidden issue)
            if (HasFoOvercharge)
                return $"OVERCHARGE: POS bill total is {PosBillTotal:N2} but guest paid {PosOtherPayments:N2} at POS (cash/card/advance). " +
                       $"Only {PosBillToRoomAmount:N2} should be Bill To Room, but FO charged {FoAmount:N2} (full bill). " +
                       $"Guest is double-charged by {(FoAmount - PosBillToRoomAmount):N2}";

            if (HasSplitPayment && Math.Abs(FoAmount - PosBillToRoomAmount) > 0.5m)
                return $"SPLIT PAYMENT MISMATCH: Bill total={PosBillTotal:N2}, Bill To Room={PosBillToRoomAmount:N2}, " +
                       $"Other payments={PosOtherPayments:N2}. FO shows {FoAmount:N2} — should match Bill To Room portion only";

            if (FoAmount == 0 && PosAmount > 0)
            {
                if (IsVoidedInFo)
                    return IsVoidedInPos
                        ? "Voided in both FO and POS — OK, no action needed"
                        : "Voided in FO but still active in POS — POS void sync issue";
                if (HasVoidRequest)
                    return "Void was requested but FO posting was removed — check void log";
                return IsActiveInPos
                    ? "POS bill exists and is active, but never posted to FO — Bill To Room failed"
                    : "POS bill exists but not active, and not in FO — investigate POS status";
            }
            if (PosAmount == 0 && FoAmount > 0)
                return "FO has posting but POS has no Bill To Room record — manual posting or POS data missing";
            if (Math.Abs(PosAmount - FoAmount) > 0.5m)
                return $"Amount mismatch: POS Bill To Room={PosAmount:N2}, FO={FoAmount:N2} — check if partial void or amount correction";
            return "No issue";
        }
    }

    public string CorrectionType
    {
        get
        {
            if (HasFoOvercharge)
                return "REVERSE OVERCHARGE";
            if (HasSplitPayment && Math.Abs(FoAmount - PosBillToRoomAmount) > 0.5m)
                return "ADJUST SPLIT PAYMENT";
            if (FoAmount == 0 && PosAmount > 0)
            {
                if (IsVoidedInFo && !IsVoidedInPos)
                    return "GL REVERSAL";
                if (!IsVoidedInFo && IsActiveInPos)
                    return "POST TO FO";
                return "INVESTIGATE";
            }
            if (PosAmount == 0 && FoAmount > 0)
                return "VERIFY MANUAL POSTING";
            if (Math.Abs(PosAmount - FoAmount) > 0.5m)
                return PosAmount > FoAmount ? "POST DIFFERENCE" : "REVERSE DIFFERENCE";
            return "NONE";
        }
    }

    public string CorrectionAction
    {
        get
        {
            if (HasFoOvercharge)
            {
                var overcharge = FoAmount - PosBillToRoomAmount;
                return $"OVERCHARGE DETECTED!\n" +
                       $"POS Bill Total: {PosBillTotal:N2}\n" +
                       $"Guest paid at POS (cash/card/advance): {PosOtherPayments:N2}\n" +
                       $"Bill To Room portion: {PosBillToRoomAmount:N2}\n" +
                       $"FO charged to room: {FoAmount:N2} (WRONG — should be {PosBillToRoomAmount:N2})\n\n" +
                       $"Action: Reverse {overcharge:N2} from the reservation\n" +
                       $"Narration: \"Correction - POS bill {OrderNo} split payment. Guest paid {PosOtherPayments:N2} at POS. " +
                       $"Only {PosBillToRoomAmount:N2} should be charged to room, not {FoAmount:N2}\"";
            }

            if (HasSplitPayment && Math.Abs(FoAmount - PosBillToRoomAmount) > 0.5m)
            {
                var diff = FoAmount - PosBillToRoomAmount;
                return $"SPLIT PAYMENT ADJUSTMENT NEEDED\n" +
                       $"POS Bill Total: {PosBillTotal:N2}\n" +
                       $"Bill To Room: {PosBillToRoomAmount:N2}\n" +
                       $"Other Payments: {PosOtherPayments:N2}\n" +
                       $"FO Amount: {FoAmount:N2}\n\n" +
                       $"Action: Adjust FO by {Math.Abs(diff):N2} ({(diff > 0 ? "reverse excess" : "post shortfall")})\n" +
                       $"Narration: \"Split payment correction - POS bill {OrderNo}\"";
            }

            var diffAmt = Math.Abs(PosAmount - FoAmount);

            if (FoAmount == 0 && PosAmount > 0)
            {
                if (IsVoidedInFo && !IsVoidedInPos)
                    return $"1. Reverse GL revenue of {PosAmount:N2} for order {OrderNo}\n" +
                           $"2. Void POS bill {OrderNo} manually in POS system\n" +
                           $"Narration: \"Reversal - POS bill {OrderNo} voided in FO on {FoVoidDate:yyyy-MM-dd}, POS void sync pending\"";
                if (!IsVoidedInFo && IsActiveInPos)
                    return $"1. Post extra charge of {PosAmount:N2} to the reservation from POS bill {OrderNo}\n" +
                           $"2. Guest was NOT charged for this bill — revenue is missing\n" +
                           $"Narration: \"Bill To Room correction - POS bill {OrderNo} was not transferred to FO\"";
                return $"Investigate order {OrderNo} — unclear state. Check POS and FO systems manually.";
            }
            if (PosAmount == 0 && FoAmount > 0)
                return $"Verify FO posting for {OrderNo} (amount: {FoAmount:N2}).\n" +
                       "If manual charge is legitimate — no action needed.\n" +
                       "If error — void the FO posting to generate GL reversal.";
            if (Math.Abs(PosAmount - FoAmount) > 0.5m)
            {
                if (PosAmount > FoAmount)
                    return $"FO under-charged by {diffAmt:N2}. Post additional charge of {diffAmt:N2} to reservation.\n" +
                           $"Narration: \"Correction - POS bill {OrderNo} under-posted to FO by {diffAmt:N2}\"";
                return $"FO over-charged by {diffAmt:N2}. Reverse {diffAmt:N2} from reservation.\n" +
                       $"Narration: \"Correction - POS bill {OrderNo} over-posted to FO by {diffAmt:N2}\"";
            }
            return "No correction needed.";
        }
    }
}
