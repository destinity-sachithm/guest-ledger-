# 36 — DayEnd BreakUp and Guest Ledger Summary: Issues Found and Fixes

> Based on reading all SPs in `.claude/RoomTransfer/`:
> - DayEnd_CompleteDayEnd.sql
> - Reservation_T_FolioWisePostingBreakUp_Save.sql
> - Reservation_T_FolioWisePostingBreakUp_Save_History.sql
> - Reservation_T_FolioWisePostingBreakUp_ByDate.sql
> - Folio_U_CreateFolioHeaderIfNotExists.sql
> - Folio_T_RoomToRoomTransfer.sql
> - GetLatestReservationHeaderIdBYRoomId.sql
> - GetLatestRoomIdByReservationHeaderId.sql

---

## How the System Works — What I Read

### The Night Audit Flow (DayEnd_CompleteDayEnd)

```
Step 1:  Log start
Step 2:  Change conversion rate on first night (FC guests checking in today)
Step 3:  Remove folios for not-confirmed reservations
Step 4:  FolioWisePostingBreakUp — recalculate room revenue breakup for all reservations
Step 5:  DayEnd_GL_ExtraPosting_Save
Step 6:  DayEnd_GL_MainBillSettlementDetails_Save
Step 7:  DayEndCurrencyConversion_M_Save
Step 8:  DayEnd_SummaryGuestLedger_M_Save   ← Guest Ledger summary
Step 9:  DayEnd_RoomStatus_M_Save
Step 10: DayEnd_RoomPickup_M_Save
Step 11: DayEnd_Summary_M_Save
Step 12: Housekeeping status changes
```

### Who Goes Into the BreakUp Loop (Step 4)

Three inserts build the list of reservations to process:

**Insert 1:** All current in-house reservations (`InhouseReservationHeaders`)

**Insert 2:** Checked-out reservations where `Departure >= HotelDate`
(early departure guests who left before original departure date)

**Insert 3:** Day-use guests (Arrival = Departure = HotelDate)

**Insert 4 (NEW — added 2026-03-16 by Ishara):**
Checked-out reservations that have folio charges dated ON OR AFTER their departure date.
This captures the early-departure-with-changed-reservation scenario.

### How FolioWisePostingBreakUp_Save Works

For each reservation, it:
1. Reads reservation details from `InhouseReservationDetails` OR `CheckedOutReservationDetails`
2. Calculates `@DepartureDate` = MAX(ReservationDate) + 1 day from `InHouseReservationDetails`
3. **POINT A fix (by Ishara 2026-03-16):** Also reads `@LastFolioDate` = MAX(ChargeDate) + 1 from `FolioDetails`. If `@LastFolioDate > @DepartureDate`, uses LastFolioDate as the effective departure. This handles early departure where folio charges extend beyond the original departure.
4. If `@IsAtDayend = 1`: sets both @DepartureDate and @ArrivalDate = @HotelDate (only processes tonight)
5. If `@IsAtDayend = 0`: processes the entire stay from arrival to departure

---

## Issues Found

---

### Issue 1 (CRITICAL): DayEnd Calls BreakUp_Save Without @IsAtDayend = 1

**Where:** `DayEnd_CompleteDayEnd.sql`, line 232

**What the code does:**
```sql
EXEC [dbo].[Reservation_T_FolioWisePostingBreakUp_Save] @ReservationHeaderId, 1, @UserId, @PropertyId
```

**The problem:**
`@IsAtDayend` is not passed. It defaults to `0`.

When `@IsAtDayend = 0`, the SP does:
```sql
DELETE FROM FolioWisePostingBreakUp
WHERE ReservationHeaderId = @ReservationHeaderId
AND [Date] >= @HotelDate        -- deletes today AND all future dates

DELETE FROM FolioWisePostingBreakUpWiseTax
WHERE ReservationHeaderId = @ReservationHeaderId
AND [ChargeDate] >= @HotelDate  -- same
```

Then sets @ArrivalDate = actual arrival, @DepartureDate = actual departure.
Then loops through ALL nights of the entire stay.

**What should happen when `@IsAtDayend = 1`:**
```sql
DELETE FROM FolioWisePostingBreakUp
WHERE ReservationHeaderId = @ReservationHeaderId
AND [Date] = @HotelDate         -- only tonight

-- Then sets:
@DepartureDate = @HotelDate
@ArrivalDate = @HotelDate
-- Only processes tonight's breakup
```

**Consequences of the bug:**
1. Night audit is extremely slow — for a guest staying 10 nights, night audit recalculates all 10 nights instead of just tonight
2. All future breakup records are deleted and re-inserted on every night audit. If the hotel has 80 rooms × 5-night average stay, night audit is doing 400 nights of calculations instead of 80
3. For a 14-night stay processed on night 3, nights 4–14 are deleted and recalculated. This is mostly harmless for data but wastes 10× the necessary work

**The fix:**

In `DayEnd_CompleteDayEnd.sql`, line 232, change:
```sql
-- BEFORE (wrong):
EXEC [dbo].[Reservation_T_FolioWisePostingBreakUp_Save] @ReservationHeaderId, 1, @UserId, @PropertyId

-- AFTER (correct):
EXEC [dbo].[Reservation_T_FolioWisePostingBreakUp_Save] @ReservationHeaderId, 1, @UserId, @PropertyId, 1
--                                                                                                      ^ add @IsAtDayend = 1
```

---

### Issue 2 (CRITICAL): DayEnd Uses _Save But Checked-Out Reservations Need _Save_History

**Where:** `DayEnd_CompleteDayEnd.sql`, line 232 — same line as Issue 1

**The problem:**
The BreakUp loop processes checked-out reservations (Inserts 2, 3, 4).
When a guest checks out, their data moves to:
- `CheckedOutReservationHeaders` (header)
- `CheckedOutReservationDetails` (nightly rates)
- `FolioDetailsHistory` (folio charges)

The main `Reservation_T_FolioWisePostingBreakUp_Save` reads from `InHouseReservationDetails` and `FolioDetails` only. When it processes a checked-out reservation, it does:

```sql
INSERT INTO #FolioDetailsForThisReservation
SELECT A.FolioDetailID, ...
FROM FolioDetails A    -- LIVE table
WHERE RefDocNo = @ReservationNo
AND ChargeCodeID = @AccomadationChargeCodeId

INSERT INTO #FolioDetailsForThisReservation
SELECT A.FolioDetailID, ...
FROM FolioDetailsHistory A    -- History table (only in _Save, via second insert)
WHERE RefDocNo = @ReservationNo
AND ChargeCodeID = @AccomadationChargeCodeId
```

The `_Save` version does read from `FolioDetailsHistory` for the folio charges. So this specific part is OK. But for reservation headers:

```sql
-- Only reads from InhouseReservationHeaders:
INSERT INTO #tempReservationHeadersInPostingBreakup
SELECT ... FROM InhouseReservationHeaders WHERE Id = @ReservationHeaderId

INSERT INTO #tempReservationHeadersInPostingBreakup
SELECT ... FROM CheckedOutReservationHeaders WHERE Id = @ReservationHeaderId
```

Both `_Save` and `_Save_History` check both tables. So for checked-out reservations, both SPs should work.

**BUT** — the `_ByDate` SP (used for standalone recalculation) calls `_Save_History` explicitly:
```sql
exec [dbo].[Reservation_T_FolioWisePostingBreakUp_Save_History] @Id, 1, 1, @PropertyId, @HotelDate
```

The `_History` version takes an explicit `@HotelDate` parameter and does not read `@HotelDate` from FOSettings. This means when you call `_History` for a past date (historical backfill), it uses the passed date. When `_Save` is called, it reads `@HotelDate` from FOSettings (current hotel date).

**The consequence:** If you use `_ByDate` to backfill a past date (e.g., March 10), it correctly passes March 10 to `_Save_History`. But during live dayend, `_Save` reads from FOSettings which has the current date — which is correct. So this is not a bug, just a different design for two use cases. However, it creates confusion about which version to call when.

**Recommendation:** Standardise. DayEnd should call `_Save_History` with the explicit `@HotelDate` parameter. This makes it consistent and allows the same SP to work for both live dayend and historical reprocessing.

---

### Issue 3 (HIGH): Duplicate Reservations in the BreakUp Loop

**Where:** `DayEnd_CompleteDayEnd.sql`, lines 183–210

**The problem:**
The temp table `#tempInhouseReservationHeadersToBreakUp` is populated by four separate INSERTs. There is no `DISTINCT` or duplicate check.

Insert 2 (lines 188–192): Checked-out reservations where `Departure >= HotelDate`

Insert 4 (lines 203–210, newly added): Checked-out reservations that have folio charges on/after their departure date

**A guest can appear in BOTH Insert 2 AND Insert 4.**

Scenario: Guest checks out early on March 15. Original departure was March 18.
- Insert 2: `Departure >= HotelDate` → captures this guest (departure March 18 >= March 15 ✓)
- Insert 4: Has folio charge on March 15 >= departure (March 15) → also captures this guest

The same reservation is processed TWICE in the WHILE loop. Two breakup calculations for the same reservation on the same date.

The DELETE inside `_Save` runs twice:
- First call: DELETE WHERE Date = @HotelDate (with @IsAtDayend=1), then INSERT breakup for tonight
- Second call: DELETE WHERE Date = @HotelDate again (already deleted, no harm), then INSERT AGAIN → duplicate rows in FolioWisePostingBreakUp

**The fix:**
Add deduplication before the WHILE loop:

```sql
-- After all INSERTs into #tempInhouseReservationHeadersToBreakUp, add:
;WITH Deduped AS
(
    SELECT ReservationHeaderId,
           ROW_NUMBER() OVER (PARTITION BY ReservationHeaderId ORDER BY RowId) AS rn
    FROM #tempInhouseReservationHeadersToBreakUp
)
DELETE FROM Deduped WHERE rn > 1
```

OR change the INSERTs to use `WHERE NOT EXISTS`:

```sql
-- Insert 4 (new one) — add NOT EXISTS guard:
INSERT INTO #tempInhouseReservationHeadersToBreakUp
(ReservationHeaderId)
SELECT A.Id
FROM CheckedOutReservationHeaders A WITH(NOLOCK)
INNER JOIN #TempAllFoliosForSelectedDate B WITH(NOLOCK) ON B.RefDocNO = A.ReservationNo
AND B.ChargeDate >= A.Departure
AND A.ReservationType <> 'D'
WHERE NOT EXISTS (
    SELECT 1 FROM #tempInhouseReservationHeadersToBreakUp X
    WHERE X.ReservationHeaderId = A.Id        -- ← prevent duplicate
)
```

---

### Issue 4 (HIGH): GetLatestReservationHeaderIdBYRoomId Has No TOP(1)

**Where:** `GetLatestReservationHeaderIdBYRoomId.sql`

**The code:**
```sql
SELECT
@ReservationHeaderId = ReservationHeaderId
FROM InHouseReservationDetails WITH(NOLOCK)
WHERE RoomID = @RoomId
ORDER BY ReservationDate DESC
-- Missing: TOP(1) !
```

**The problem:**
If `InHouseReservationDetails` has multiple rows for this RoomId (one per night of the stay), the SELECT assigns the value from EACH row to `@ReservationHeaderId` in sequence. Since there is no `TOP(1)`, SQL Server processes all matching rows and the final value of `@ReservationHeaderId` is whichever row happened to be processed last — which may not be the most recent.

`ORDER BY ReservationDate DESC` should return the latest row first, but without `TOP(1)`, the assignment behaviour when multiple rows exist is unpredictable in SQL Server. The last assigned value in a multi-row SELECT into a variable is undefined.

**The fix:**
```sql
-- BEFORE:
SELECT
@ReservationHeaderId = ReservationHeaderId
FROM InHouseReservationDetails WITH(NOLOCK)
WHERE RoomID = @RoomId
ORDER BY ReservationDate DESC

-- AFTER:
SELECT TOP(1)
@ReservationHeaderId = ReservationHeaderId
FROM InHouseReservationDetails WITH(NOLOCK)
WHERE RoomID = @RoomId
ORDER BY ReservationDate DESC
```

---

### Issue 5 (HIGH): GetLatestRoomIdByReservationHeaderId Has No TOP(1)

**Where:** `GetLatestRoomIdByReservationHeaderId.sql`

**The code:**
```sql
SELECT @MaxReservationDate = MAX(ReservationDate)
FROM InHouseReservationDetails WITH(NOLOCK)
WHERE ReservationHeaderId = @ReservationHeaderId

SELECT
@RoomId = RoomId
FROM InHouseReservationDetails WITH(NOLOCK)
WHERE ReservationHeaderId = @ReservationHeaderId
AND CONVERT(DATE, ReservationDate) = @MaxReservationDate
-- Missing: TOP(1) !
```

**The problem:**
Same as Issue 4. If the last reservation date has multiple rows (same date, different times), the assignment of `@RoomId` is non-deterministic.

After a room transfer, the guest may have two rows in `InHouseReservationDetails` for the transfer date — one for the old room, one for the new room — both with the same `ReservationDate`. This function may return either room.

**The fix:**
```sql
-- AFTER:
SELECT TOP(1)
@RoomId = RoomId
FROM InHouseReservationDetails WITH(NOLOCK)
WHERE ReservationHeaderId = @ReservationHeaderId
AND CONVERT(DATE, ReservationDate) = @MaxReservationDate
ORDER BY ReservationDate DESC  -- most recent record first (latest timestamp wins)
```

---

### Issue 6 (HIGH): Folio_U_CreateFolioHeaderIfNotExists — Always Inserts, Even When Folio Exists

**Where:** `Folio_U_CreateFolioHeaderIfNotExists.sql`, lines 98 and 151–167

**The flow:**
```
Line 98:  EXEC UpdateNextDocNoWithUpdate → always generates @NewFolioHeaderId (consumes a sequence number)
Lines 101–131: IF NOT EXISTS (#FolioHeaderDataToInsert) → only then insert new record into temp table
Lines 151–158: UPDATE #FolioHeaderDataToInsert → sets FolioHeaderID = @NewFolioHeaderId for ALL rows in temp table
Lines 161–167: INSERT INTO [dbo].[FolioHeader] from temp table → ALWAYS runs
```

**The problem:**
When a folio ALREADY EXISTS for this reservation:
1. Temp table is populated with the existing folio's data
2. A new `@NewFolioHeaderId` is generated (sequence consumed — wasted)
3. The UPDATE changes `FolioHeaderID` to `@NewFolioHeaderId` in the temp table
4. The INSERT runs and creates a SECOND folio header with the new ID, copying all the existing folio's data

Result: A reservation that already has a folio gets a SECOND folio header created every time this SP runs.

This is the root cause of the `Admin_MissingFoliosHeaders_Created_Log` table existing — because folios are being created when they should not be.

**The fix:**
Wrap the UPDATE and INSERT in the same `IF NOT EXISTS` block — or restructure to only INSERT when the folio was genuinely new:

```sql
-- Current structure (wrong):
EXEC UpdateNextDocNoWithUpdate 'FOLIOH', 0, @NewFolioHeaderId OUTPUT  -- always runs

IF NOT EXISTS (SELECT 1 FROM #FolioHeaderDataToInsert)
BEGIN
    -- insert new row into temp table
END

UPDATE #FolioHeaderDataToInsert SET [FolioHeaderID] = @NewFolioHeaderId ...  -- always runs
INSERT INTO [dbo].[FolioHeader] FROM #FolioHeaderDataToInsert               -- always runs

-- Fixed structure:
IF NOT EXISTS (SELECT 1 FROM #FolioHeaderDataToInsert)
BEGIN
    EXEC UpdateNextDocNoWithUpdate 'FOLIOH', 0, @NewFolioHeaderId OUTPUT  -- only when new

    -- insert new row into temp table with @NewFolioHeaderId

    INSERT INTO [dbo].[FolioHeader]
    SELECT [FolioHeaderID], [ReservationHeaderID], [RoomID], [FolioNo],
           [FolioAddress], [FolioCompanyName], [OriginalRoomID], [UserID], [Id], [PropertyID]
    FROM #FolioHeaderDataToInsert

    -- set output
    SET @NewFolioHeaderId = @NewFolioHeaderId
END
ELSE
BEGIN
    -- folio already exists — return the existing FolioHeaderID
    SELECT TOP(1) @NewFolioHeaderId = FolioHeaderID FROM #FolioHeaderDataToInsert
END
```

---

### Issue 7 (MEDIUM): Room Transfer — GetLatestReservationHeaderId Used Without Property Filter

**Where:** `Folio_T_RoomToRoomTransfer.sql`, line 67

**The code:**
```sql
SET @TransferToReservationHeaderId = dbo.GetLatestReservationHeaderIdBYRoomId(@TransferToRoomId)
```

**The problem:**
`GetLatestReservationHeaderIdBYRoomId` queries `InHouseReservationDetails` with only `WHERE RoomID = @RoomId`. There is no `PropertyId` filter.

In a multi-property/multi-tenant system, two properties may share the same database. Room ID may not be globally unique. A room in Property 1 and a room in Property 3 could theoretically have the same RoomId.

The room transfer would find the wrong reservation if RoomId is not globally unique.

**The fix:**
Add `@PropertyId` parameter to the function and pass it through:

```sql
-- In the function:
ALTER FUNCTION [dbo].[GetLatestReservationHeaderIdBYRoomId]
(
    @RoomId     INT,
    @PropertyId INT = 0     -- default 0 for backward compatibility
)
RETURNS INT
AS
BEGIN
    DECLARE @ReservationHeaderId INT;
    SELECT TOP(1)
    @ReservationHeaderId = A.ReservationHeaderId
    FROM InHouseReservationDetails A WITH(NOLOCK)
    INNER JOIN InhouseReservationHeaders B WITH(NOLOCK) ON A.ReservationHeaderId = B.Id
    WHERE A.RoomID = @RoomId
    AND (B.PropertyId = @PropertyId OR @PropertyId = 0)
    ORDER BY A.ReservationDate DESC

    RETURN @ReservationHeaderId;
END
```

---

### Issue 8 (MEDIUM): Stay Change with Early Departure — @LastFolioDate Logic

**Where:** `Reservation_T_FolioWisePostingBreakUp_Save.sql`, lines 267–272

**The code (new — added 2026-03-16):**
```sql
DECLARE @LastFolioDate DATE
SELECT @LastFolioDate = DATEADD(D, 1, MAX(ChargeDate)) FROM #FolioDetailsForThisReservation

IF(@LastFolioDate > @DepartureDate)
BEGIN
    SET @DepartureDate = @LastFolioDate
END
```

**What this does:**
If the last folio charge date is after the departure date, extend the breakup calculation to cover that date.

**The scenario it fixes:**
Guest was supposed to depart March 14. But the operator changed the departure to March 12 (early departure). However, a room charge was already posted for March 13 (because night audit ran before the departure change). The folio still has a March 13 charge. The breakup should include March 13, but the departure is now March 12.

**Potential issue:**
`#FolioDetailsForThisReservation` is populated by:
```sql
SELECT ... FROM FolioDetails WHERE RefDocNo = @ReservationNo AND ChargeCodeID = @AccomadationChargeCodeId
UNION
SELECT ... FROM FolioDetailsHistory WHERE RefDocNo = @ReservationNo AND ChargeCodeID = @AccomadationChargeCodeId
```

If the folio details are in `FolioDetailsHistory` (checked-out guest), the MAX(ChargeDate) is read from history — correct.
If the guest is still in-house, it reads from `FolioDetails` — correct.

**But:** If `#FolioDetailsForThisReservation` is empty (no accommodation charge posted yet — first night guest), `@LastFolioDate = DATEADD(D, 1, NULL) = NULL`. Then `IF(NULL > @DepartureDate)` = FALSE. So `@DepartureDate` stays as calculated — correct. No bug here.

**One edge case:** What if a guest has an accommodation charge posted for a date AFTER their new departure because of a system error? `@LastFolioDate` would extend `@DepartureDate` beyond what it should be. The breakup would include extra nights that were incorrectly charged. This could mask a posting error.

**Recommendation:** Add a maximum cap — only extend if `@LastFolioDate <= @OriginalDepartureDate` (before the stay was shortened). But without knowing the original departure, this is hard to enforce here.

---

## Summary of All Issues

| # | Severity | SP / Function | Issue | Effect |
|---|---|---|---|---|
| 1 | CRITICAL | DayEnd_CompleteDayEnd | Missing `@IsAtDayend = 1` when calling BreakUp_Save | Night audit recalculates entire stay for every guest — very slow |
| 2 | HIGH | DayEnd_CompleteDayEnd | Uses `_Save` not `_Save_History` | Inconsistency; `_Save` reads @HotelDate from FOSettings not from parameter |
| 3 | HIGH | DayEnd_CompleteDayEnd | Checked-out reservation can appear twice in loop | Duplicate breakup rows for the same reservation/date |
| 4 | HIGH | GetLatestReservationHeaderIdBYRoomId | Missing `TOP(1)` | Non-deterministic result when room has multiple detail rows |
| 5 | HIGH | GetLatestRoomIdByReservationHeaderId | Missing `TOP(1)` | Wrong room returned after room transfer (multiple rows same date) |
| 6 | HIGH | Folio_U_CreateFolioHeaderIfNotExists | Always INSERTs into FolioHeader | Duplicate folio headers created when folio already exists |
| 7 | MEDIUM | Folio_T_RoomToRoomTransfer | GetLatestReservationHeaderId called without PropertyId | Wrong reservation found in multi-property system |
| 8 | LOW | BreakUp_Save (Ishara fix) | @LastFolioDate can mask posting errors | Breakup extends past departure due to erroneously posted charge |

---

## The Guest Ledger Summary SP (DayEnd_SummaryGuestLedger_M_Save)

This SP runs at **Step 8** in the night audit. It reads the final position of the night and writes one row per reservation into `DayEndSummaryGuestLedger`.

It depends on the data being correct from Steps 4–7. If Issue 1 (missing @IsAtDayend=1) causes the BreakUp table to have wrong data, the Guest Ledger summary will also be wrong.

### What the Summary SP Needs to Read Correctly

The SP joins across:
- `FolioDetails` / `FolioDetailsHistory` — for room charges, F&B, extras
- `ExtraPostingDetails` — for extra charges (spa, minibar, etc.)
- `BillSettlementDetails` — for payments
- `Folio_TransferLog` — for PostingIn / PostingOut transfer amounts
- Some mechanism for Rebates (IsRebate flag), Discount (DiscountAmount), TaxRemoval (IsTaxRemoved)

### The Column Population Issue

As established in Files 30 and 35, the summary columns depend on correctly categorising each transaction:
- `RoomRev` — should sum only accommodation charge rows
- `FnB` — should sum only F&B posting type rows
- `ExtraRev` — should sum everything else that is a charge
- `Rebates` — should sum IsRebate = 1 rows
- `Discount` — should sum DiscountAmount from charge rows
- `TaxRemoval` — should sum IsTaxRemoved rows' tax amounts

Without `ChargeCodeCategory` or a populated `RevenueType`, the SP must use `PostingTypeId` or `ChargeCodeId` or `BlockCode` lookups to categorise. This is fragile — if a posting type is miscategorised, the column is wrong.

### The Fix Path for the Summary SP

The DayEnd_GL_ExtraPosting_Save SP (Step 5) posts to `Dayend_GL_ExtraPostingDetails`. This reference table has the GL account mapping per charge. The summary SP SHOULD read from this already-categorised GL data rather than re-categorising from raw charges.

If you rebuild the Guest Ledger summary SP using `Dayend_GL_ExtraPostingDetails` as the source (which already has `BlockCode` = 'ROOM' / 'FB' / 'TAX' / etc.), the categorisation is inherited from the GL mapping and the buckets are correct.

The rebuilt SP logic for each reservation:
```
RoomRev     = SUM(Amount) from Dayend_GL_ExtraPostingDetails WHERE BlockCode = 'ROOM' (or ACCOM)
FnB         = SUM(Amount) WHERE BlockCode = 'FB'
ExtraRev    = SUM(Amount) WHERE BlockCode = 'MISC' or 'SPA' or other
Tax (new)   = SUM from Dayend_GL_ExtraPostingDetailWiseTaxes
Rebates     = SUM from ExtraPostingDetails WHERE IsRebate = 1
Discount    = SUM of DiscountAmount from FolioDetails
TaxRemoval  = SUM of Tax reversed (IsTaxRemoved rows)
Settlement  = SUM from BillSettlementDetails (grouped by PaymentTypeId for breakdown)
PostingIn   = SUM from Folio_TransferLog WHERE ToReservationHeaderId = this reservation
PostingOut  = SUM from Folio_TransferLog WHERE ReservationHeaderId = this reservation
```

This approach is more reliable because the GL SPs have already done the categorisation work.

---

## Immediate Action List

**Fix now (before next night audit):**
1. Add `, 1` to line 232 of `DayEnd_CompleteDayEnd.sql` — the `@IsAtDayend` parameter
2. Add `TOP(1)` to both UDF functions

**Fix this week:**
3. Add `WHERE NOT EXISTS` to Insert 4 in DayEnd_CompleteDayEnd
4. Fix `Folio_U_CreateFolioHeaderIfNotExists` INSERT condition

**Fix as part of Guest Ledger rebuild:**
5. Add `@PropertyId` filter to `GetLatestReservationHeaderIdBYRoomId`
6. Rebuild `DayEnd_SummaryGuestLedger_M_Save` using GL posting data as source

---

*File: 36_DayEnd_BreakUp_And_GuestLedger_Issues_And_Fixes.md*
*Created: 2026-03-16*
*Project: Scienter Hotel ERP — Night Audit SP Analysis*
*Based on: .claude/RoomTransfer/ SQL files*
