-- REFERENCE: Original GL vs DayEndSummaryGuestLedger Diff Query
-- Source: Production reconciliation script used by the team
-- Purpose: Compares eFinancials_Accounting GL entries against DayEndSummaryGuestLedger
--          to find differences per revenue type per day
-- Used as the BASIS for the Guest Ledger Reconciliation feature
--
-- Revenue types compared:
--   1. Room Revenue      (modname='H', Narration='Room Sale')
--   2. Restaurant/Extra  (modname='R' + Extra Posting narrations)
--   3. Discounts         (narration LIKE '%Discount%')
--   4. Rebates           (narration LIKE '%Rebate%')
--   5. Advances          (narration LIKE 'Advance Received from Document No%')
--   6. Refunds           (narration LIKE '%Advance Refund from Document No%')
--   7. Settlements       (narration LIKE 'Settlement of Room Sales for Invoice No%')
--   8. Direct Entries    (modname NOT IN ('R','H'))
--   9. Tax Removals      (from DayEndSummaryGuestLedger only)
--
-- Key tables:
--   [eFinancials_Accounting]..AccTxnDetails          — Current GL entries
--   [eFinancials_Accounting]..accHistoryAccTxnDetails — Historical GL entries
--   [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping — Account mapping (blockcode='INH' = In-House)
--   hotelresweb..DayEndSummaryGuestLedger            — Night audit daily summary
--
-- Parameters: @PropertyID (int), @DateStart (date), @DateEndDate (date)
-- Output: Day-by-day comparison with GL amount, Summary amount, and Diff per revenue type
--         Plus a DR/CR summary of all differences

use hotelresweb

DECLARE @PropertyID AS INT = 20
DECLARE @DateStart AS Date = '2025-03-01'
DECLARE @DateEndDate AS Date =  '2025-03-31'

DECLARE @DateEnd AS Date

CREATE TABLE #TempAll
(
	BusinessDate		Date,
	Gl_Room_Rev			Money,
	RoomRev				Money,
	Diff_RoomRev		Money,
	Gl_ExtraANDRest		Money,
	RestAndExtra		Money,
	Diff_RestAndExtra	Money,
	GL_Discount			Money,
	Discount			Money,
	Diff_Discount		Money,
	GL_Rebates			Money,
	Rebates				Money,
	Diff_Rebates		Money,
	GL_Advance			Money ,
	Advance				Money,
	Diff_Advance		Money,
	Gl_Refund			Money,
	Refund				Money,
	Diff_Refund			Money,
	Gl_Settlements		Money,
	Settlements			Money,
	Diff_Settlements	Money,
	TaxRemoval			Money,
	DirectEntries		Money,
	OpeningBalance		Money,
	ClosingBalance		Money
)

-- ... (full query preserved in original file the user provided)
