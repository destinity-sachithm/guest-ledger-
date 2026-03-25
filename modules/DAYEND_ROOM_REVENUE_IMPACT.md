# DayEnd Night Audit — Impact on Room Revenue & What to Fix
**Version:** 1.0 | Date: 2026-03-23
**Author:** BA Agent
**Purpose:** Trace exactly how room revenue is affected in DayEnd and what our AI system needs to handle

---

## NIGHT AUDIT FLOW (DayEnd_CompleteDayEnd)

```
Step 1:  Log start
Step 2:  Change conversion rate on first night (FC guests)
Step 3:  Remove folios for not-confirmed reservations         ← DELETE from FolioDetails
Step 4:  FolioWisePostingBreakUp — recalculate room revenue   ← MAIN ROOM REVENUE CALCULATION
Step 5:  DayEnd_GL_ExtraPosting_Save                          ← GL entries for extras
Step 6:  DayEnd_GL_MainBillSettlementDetails_Save             ← GL entries for settlements
Step 7:  DayEndCurrencyConversion_M_Save                      ← FX conversion
Step 8:  DayEnd_SummaryGuestLedger_M_Save                     ← GUEST LEDGER SUMMARY
Step 9:  DayEnd_RoomStatus_M_Save
Step 10: DayEnd_RoomPickup_M_Save
Step 11: DayEnd_Summary_M_Save
Step 12: Housekeeping status changes
```

---

## ISSUES IN DAYEND THAT AFFECT ROOM REVENUE

### ISSUE 1 (CRITICAL): Recalculates Entire Stay Every Night
**Where:** DayEnd_CompleteDayEnd line 232
**Bug:** `@IsAtDayend` parameter not passed → defaults to 0 → ALL nights from arrival to departure recalculated
**Impact on Revenue:**
- 10-night stay on night 3: nights 1-10 all recalculated (should only be night 3)
- If rate changed mid-stay, old nights get new rate (DATA CORRUPTION)
- Performance: 400 calculations instead of 80 for 80 rooms

**What Our AI Code Needs:**
- When comparing AI values vs original, this issue means original DayEndSummaryGuestLedger may have WRONG values for past nights
- Our comparison should flag: "BreakUp rate differs from contracted rate for past nights"

**Fix in source system:**
```sql
-- BEFORE:
EXEC Reservation_T_FolioWisePostingBreakUp_Save @ReservationHeaderId, 1, @UserId, @PropertyId
-- AFTER (add @IsAtDayend=1):
EXEC Reservation_T_FolioWisePostingBreakUp_Save @ReservationHeaderId, 1, @UserId, @PropertyId, 1
```

---

### ISSUE 2 (CRITICAL): Duplicate Reservations → Doubled Revenue
**Where:** DayEnd_CompleteDayEnd lines 183-210
**Bug:** 4 separate INSERTs build the reservation list with NO DISTINCT. Same reservation can appear in Insert 2 AND Insert 4.
**Impact on Revenue:**
- Same reservation processed TWICE in WHILE loop
- BreakUp_Save DELETE + INSERT runs twice → DUPLICATE BreakUp rows
- Room revenue DOUBLED in DayEndSummaryGuestLedger

**What Our AI Code Needs:**
- Detect duplicate BreakUp rows: `COUNT(*) > 1 WHERE (ReservationHeaderId, Date)` in FolioWisePostingBreakUp
- If found → FLAG as "Duplicate BreakUp — revenue may be doubled"
- Show both values and the difference

**Fix in source system:**
```sql
;WITH Deduped AS (
    SELECT ReservationHeaderId, ROW_NUMBER() OVER (PARTITION BY ReservationHeaderId ORDER BY RowId) AS rn
    FROM #tempInhouseReservationHeadersToBreakUp
)
DELETE FROM Deduped WHERE rn > 1
```

---

### ISSUE 3 (HIGH): GetLatestRoomId — No TOP(1), Non-deterministic
**Where:** GetLatestRoomIdByReservationHeaderId UDF
**Bug:** After room transfer, multiple rows exist for same date. Without TOP(1), result is unpredictable.
**Impact on Revenue:**
- Wrong room assigned to reservation → room revenue posted to WRONG room
- Guest ledger shows revenue on old room after transfer

**What Our AI Code Needs:**
- For each reservation, check: does `Folio_TransferLog` have a transfer for this date?
- If yes, verify the RoomId in DayEndSummaryGuestLedger matches the LATEST room (from `GetLatestRoomIdByReservationHeaderId` WITH TOP(1))
- FLAG if room mismatch after transfer

---

### ISSUE 4 (HIGH): Duplicate Folio Headers Created
**Where:** Folio_U_CreateFolioHeaderIfNotExists
**Bug:** Always generates new FolioHeaderId and inserts, even when folio exists
**Impact on Revenue:**
- Multiple folio headers for same reservation
- Room charges may be split across folios unintentionally
- Sum of charges across all folios = correct, but per-folio balance wrong

**What Our AI Code Needs:**
- For each reservation, check: `COUNT(DISTINCT FolioHeaderId) FROM FolioHeader WHERE ReservationHeaderId = X`
- If > expected number → FLAG "Multiple folio headers detected"

---

### ISSUE 5 (HIGH): Early Departure with Charges After Departure
**Where:** BreakUp_Save, @LastFolioDate logic (added 2026-03-16)
**Scenario:**
- Guest departure changed from March 18 to March 12 (early departure)
- But room charge for March 13 already posted by previous night audit
- BreakUp extends to cover March 13
**Impact on Revenue:**
- Revenue correctly calculated for extended period
- BUT: DayEndSummaryGuestLedger may not pick this up if reservation is already in CheckedOut tables

**What Our AI Code Needs:**
- For checked-out reservations, check: does FolioDetails have charges AFTER Departure date?
- If yes → FLAG "Early departure with post-departure charges"
- Verify these charges are included in the summary

---

### ISSUE 6 (HIGH): ChargeCodes.RevenueType Not Populated
**Where:** ChargeCodes table
**Bug:** RevenueType column is NULL for most/all codes. System uses hardcoded ChargeCodeId lists.
**Impact on Revenue:**
- Cannot classify revenue by type programmatically
- Must use hardcoded ID lists (fragile, breaks when new codes added)
- Room revenue identification depends on specific IDs (e.g., 3, 6, 8 in the reference SQL)

**What Our AI Code Needs:**
- Use BOTH approaches: ChargeCodes.RevenueType WHERE NOT NULL, plus hardcoded fallback
- FLAG any ChargeCode used in room postings that has NULL RevenueType

---

### ISSUE 7 (MEDIUM): Room Transfer Missing PropertyId
**Where:** Folio_T_RoomToRoomTransfer line 67
**Bug:** `GetLatestReservationHeaderIdBYRoomId(@TransferToRoomId)` has no PropertyId filter
**Impact on Revenue:**
- Multi-property: wrong reservation found → folio moved to wrong guest
- Revenue attributed to wrong reservation

**What Our AI Code Needs:**
- For room transfers, verify: does the TransferToReservationHeaderId belong to the correct property?
- FLAG if PropertyId mismatch

---

## SUMMARY: WHAT OUR AI CODE MUST CHECK

For each reservation on each date:

| Check # | What to Check | Source Tables | What to Flag |
|---------|--------------|---------------|-------------|
| 1 | **Duplicate BreakUp rows** | FolioWisePostingBreakUp | COUNT > 1 for same (Reservation, Date) |
| 2 | **FolioDetails total ≠ BreakUp total** | FolioDetails vs FolioWisePostingBreakUp | Amount differs by > ±0.50 |
| 3 | **Tax on folio ≠ Tax on BreakUp** | FoliowiseTaxDetails vs BreakUpWiseTax | Tax differs by > ±0.50 |
| 4 | **Summary RoomRev ≠ Folio room charges** | DayEndSummaryGuestLedger vs FolioDetails | Summary wrong |
| 5 | **AI RoomRev ≠ Original RoomRev** | AI table vs Original table | AI calculation differs |
| 6 | **Room changed but revenue on old room** | Folio_TransferLog + DayEndSummary | RoomId mismatch after transfer |
| 7 | **Multiple folio headers** | FolioHeader | COUNT(DISTINCT) > expected |
| 8 | **Charges after departure date** | FolioDetails vs CheckedOutReservation.Departure | Early departure charges exist |
| 9 | **Closing balance yesterday ≠ Opening balance today** | DayEndSummaryGuestLedger consecutive days | Balance chain broken |
| 10 | **NULL RevenueType on charge code** | ChargeCodes | Room posting with unclassified code |

---

## IMPLEMENTATION PLAN FOR OUR AI SYSTEM

### What to Build (FR-02 Room Revenue Validation):

**SP: `AI_RoomRevenue_Validate`** — For a selected property + date:

```sql
-- For each reservation on this date:
-- 1. Get FolioDetails room charges (base)
-- 2. Get FolioDetails room tax
-- 3. Get BreakUp room charges (GL side)
-- 4. Get BreakUp room tax
-- 5. Get DayEndSummaryGuestLedger.RoomRev
-- 6. Get AI table RoomRev
-- 7. Check Folio_TransferLog for room changes
-- 8. Check for duplicate BreakUp rows
-- 9. Check for charges after departure
-- 10. Compare all and FLAG differences
```

**Output:** Per-reservation table showing:
- ReservationNo, RoomNo, GuestName
- FO_RoomRev, FO_Tax, FO_Total (from FolioDetails)
- GL_RoomRev, GL_Tax, GL_Total (from BreakUp)
- Summary_RoomRev (from DayEndSummaryGuestLedger)
- AI_RoomRev (from AI table)
- Differences in RED
- Issue flags (duplicate, transfer, early departure, etc.)
