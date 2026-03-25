# Guest Ledger — Issues Analysis
> Generated: 2026-03-17 | Based on: front-office codebase + schema + documentation review

---

## HOW TO READ THIS FILE
Each issue has:
- **Severity**: CRITICAL / HIGH / MEDIUM / LOW
- **Where it is**: exact SP, table, or class
- **What is wrong**: clear description
- **Impact**: what breaks because of this
- **Fix**: what must be done

---

## ISSUE 001 — CRITICAL
### DayEnd_CompleteDayEnd calls BreakUp_Save without @IsAtDayend = 1

**Where:** `DayEnd_CompleteDayEnd.sql` → call to `Reservation_T_FolioWisePostingBreakUp_Save`

**What is wrong:**
The SP calls BreakUp_Save without passing `@IsAtDayend = 1`. This causes the breakup calculation
to recalculate ALL nights of the entire stay every single night audit — not just today's night.

**Impact:**
- For a 10-night stay, by night 10 it recalculates all 10 nights = 10× performance hit
- If rates change mid-stay (room change, rate adjustment), old nights get recalculated incorrectly
- `FolioWisePostingBreakUp` rows for past nights may be overwritten with wrong data

**Fix:**
Pass `@IsAtDayend = 1` in the DayEnd call to BreakUp_Save.
Inside BreakUp_Save, when `@IsAtDayend = 1`, only process rows where `PostingDate = CAST(GETDATE() AS DATE)`.

---

## ISSUE 002 — CRITICAL
### Duplicate reservations inserted in FolioWisePostingBreakUp

**Where:** `Reservation_T_FolioWisePostingBreakUp_Save.sql` — the SELECT loop that finds reservations to process

**What is wrong:**
The SP uses multiple WHERE clause conditions (in-house today, arrival today, etc.) with UNION or
OR conditions that can match the same reservation twice. This results in the same reservation
being processed and inserted into `FolioWisePostingBreakUp` more than once for the same night.

**Impact:**
- Room revenue is doubled (or more) in the guest ledger
- Reports show inflated revenue
- DayEndSummaryGuestLedger totals are incorrect

**Fix:**
Add `DISTINCT` or use a temp table with deduplication before processing.
Add a unique constraint on `(ReservationHeaderId, FolioHeaderId, PostingDate)` in `FolioWisePostingBreakUp`.

---

## ISSUE 003 — HIGH
### Posting tables use hard DELETE for voids instead of soft delete

**Where:** `ExtraPostingDetails`, `FolioDetails` — void operations in `FolioEntry.cs`, `PostingEntry.cs`

**What is wrong:**
When a posting is voided, the row is physically deleted from the table. There are no columns:
`IsVoided`, `VoidedDate`, `VoidedByUserId`, `VoidReasonId`.
The system has manual backup tables (`Admin_ExtraPostingIssues`) as a workaround.

**Impact:**
- No audit trail — impossible to know what was voided, when, by whom
- Guest ledger cannot identify "this posting was voided on this date"
- Revenue correction cannot distinguish "never existed" vs "existed and voided"
- Reconciliation is impossible

**Fix:**
Add soft-delete columns to both tables:
```sql
ALTER TABLE ExtraPostingDetails ADD
    IsVoided BIT NOT NULL DEFAULT 0,
    VoidedDate DATETIME NULL,
    VoidedByUserId INT NULL,
    VoidRemarks NVARCHAR(500) NULL;

ALTER TABLE FolioDetails ADD
    IsVoided BIT NOT NULL DEFAULT 0,
    VoidedDate DATETIME NULL,
    VoidedByUserId INT NULL,
    VoidRemarks NVARCHAR(500) NULL;
```
Update all void SPs to SET IsVoided = 1 instead of DELETE.

---

## ISSUE 004 — HIGH
### FolioDetails has no Primary Key constraint at DB level

**Where:** `FolioDetails` table — schema export confirms no PK

**What is wrong:**
The table has no PRIMARY KEY constraint defined at the database level.
Only an identity column `FolioDetailsId` exists but it is not constrained as PK.

**Impact:**
- Duplicate rows possible with same FolioDetailsId
- EF Core cannot reliably map this entity
- No foreign key references can be made to this table
- Joins in Guest Ledger processing are unreliable

**Fix:**
```sql
ALTER TABLE FolioDetails ADD CONSTRAINT PK_FolioDetails PRIMARY KEY (FolioDetailsId);
```
Verify no duplicates exist first:
```sql
SELECT FolioDetailsId, COUNT(*) FROM FolioDetails GROUP BY FolioDetailsId HAVING COUNT(*) > 1;
```

---

## ISSUE 005 — HIGH
### Revenue reporting pulls from FolioDetails instead of FolioWisePostingBreakUp

**Where:** Reports, GL posting, DayEndSummaryGuestLedger calculations

**What is wrong:**
Room revenue is being aggregated from `FolioDetails` (the raw charge lines) instead of
`FolioWisePostingBreakUp` (the calculated breakup per night per folio).
`FolioDetails` does not have a clean night-by-night breakdown — it has the total posted amount.

**Impact:**
- Revenue per night is incorrect for multi-rate reservations
- Package breakup (room + breakfast + extras as one rate) is not separated
- Tax per night cannot be correctly derived from FolioDetails alone
- GL posting revenue figures may be wrong

**Fix:**
All room revenue queries for the Guest Ledger should use `FolioWisePostingBreakUp` as the
authoritative source for per-night room revenue breakdown.
FolioDetails should only be used for non-room charges (F&B, laundry, misc posted to folio).

---

## ISSUE 006 — HIGH
### ChargeCodes.RevenueType column exists but is not populated

**Where:** `ChargeCodes` table — column `RevenueType nvarchar(1) NULL`

**What is wrong:**
The column exists in the schema but audit shows it is NULL for most/all charge codes.
The system uses hardcoded charge code IDs or charge code groups instead of this field.

**Impact:**
- Guest Ledger cannot classify a posting as "Room Revenue", "F&B", "Tax", etc. by code
- Revenue type detection requires fragile hardcoded ID lists
- New charge codes added by hotel staff won't be classified

**Fix:**
1. Audit all active ChargeCodes and populate RevenueType
2. Define enum values: R=Room, F=Food, B=Beverage, L=Laundry, T=Tax, D=Discount, S=Service, M=Misc
3. Add NOT NULL constraint with a default after population
4. Create a migration script to maintain classification going forward

---

## ISSUE 007 — MEDIUM
### Admin workaround tables indicate unhandled process failures

**Where:** Tables: `Admin_ExtraPostingIssues`, `Admin_Folio_RatesUpdated`, `Admin_MissingFoliosHeaders_Created_Log`

**What is wrong:**
These tables exist as manual patch mechanisms — when the system fails silently, admins manually
insert correction records here. This means there are known scenarios where the system produces
wrong data that requires manual intervention.

**Impact:**
- Guest Ledger built on top of this data inherits all these silent errors
- Cannot trust source data without first resolving or accounting for admin corrections
- Process is not repeatable or auditable

**Fix:**
In the new Guest Ledger processing pipeline:
1. JOIN against admin correction tables and apply their corrections before calculating
2. Log every admin correction applied as a "source data fix" in `PostingIssues` table
3. Long term: fix the root cause processes so admin tables are no longer needed

---

## ISSUE 008 — MEDIUM
### Room Change process: folio charges may not transfer correctly

**Where:** `RoomChangeEntry.cs`, room change SP

**What is wrong:**
When a guest changes room mid-stay, charges from the old room's folio need to be associated
with the new reservation context. The current process may leave `FolioWisePostingBreakUp` rows
pointing to the old room/reservation for nights after the change.

**Impact:**
- Night audit for nights after room change may post room revenue to the wrong folio
- Guest Ledger shows split revenue across two reservations for what is one stay
- At checkout, zeroing out the guest ledger balance may leave orphan entries

**Fix:**
The reusable functions in `GetLatestReservationHeaderIdBYRoomId.sql` and
`GetLatestRoomIdByReservationHeaderId.sql` appear designed to resolve this.
Use these in the Guest Ledger processing pipeline to always resolve the CURRENT
active reservation/room for a folio before posting.
Verify `Folio_TransferLog` is written for every room change.

---

## ISSUE 009 — MEDIUM
### No "balance = 0 at checkout" enforcement mechanism

**Where:** Check-out process — no validation found

**What is wrong:**
When a guest checks out, the guest ledger balance for that reservation should be exactly 0
(all charges either settled or transferred). There is no validation step that confirms this
before checkout completes.

**Impact:**
- Reservations can check out with open balances
- Guest Ledger accumulates "ghost" balances for checked-out guests
- Month-end guest ledger balance is overstated

**Fix:**
In the new Guest Ledger API:
1. Add endpoint: `GET /api/guest-ledger/{reservationId}/balance`
2. Checkout pre-validation: flag any reservation with non-zero balance before checkout
3. Post-checkout sweep: nightly job checks all checked-out reservations from last 7 days
   and flags any with non-zero guest ledger balance as `RequiresReview`

---

## ISSUE 010 — LOW
### DayEndSummaryGuestLedger is a summary-only table with no detail linkage

**Where:** `DayEndSummaryGuestLedger` table

**What is wrong:**
The table stores daily totals (DR/CR amounts per date) but has no foreign key to individual
posting rows. You cannot trace a summary figure back to its source transactions.

**Impact:**
- Discrepancies cannot be investigated — you know the total is wrong but not which row caused it
- Audit trail is broken at the summary level

**Fix:**
The new Guest Ledger system will maintain a `GuestLedgerEntries` table with full row-level
detail AND a separate `GuestLedgerDailySummary` table that is derived from (and linked to)
the detail entries. Summary = SUM of detail, always reconcilable.

---

---

## ADVANCE DEPOSIT ISSUES (Identified from Code & SP Analysis)

### ADV-001 — HIGH
### No FX Policy for Advance Application (Currency Conversion Gap)

**Where:** `Reservation_T_AdvanceRequest_Save.sql` and `AdvancePaymentService.cs`

**What is wrong:**
When a guest pays an advance in a foreign currency (e.g., USD 500 at 100 LKR/USD),
and the exchange rate changes before check-in (e.g., now 200 LKR/USD), the system applies
the advance at the **original request-time rate** — not the payment rate, and not the current rate.
There is no configurable FX policy (Receipt Rate vs. Current Rate).
`FolioWisePostingBreakUp.AdvanceDeposit` stores no FX rate at application time.

**Impact:**
- Guest gets less LKR credit than their USD is worth today (or more, if rate dropped)
- FX gain/loss is never recognized as a GL entry
- Hotel may under-credit or over-credit advance without knowing it
- Folios mixing LKR and USD show incorrect balances

**Fix:**
1. Add config setting: `AdvanceDepositFXPolicy` = A (Receipt Rate) or B (Current Rate)
2. In `Reservation_T_AdvanceRequest_Save`, look up `ExchangeRate` table at application date
3. Store `ExchangeRateAtApplication` in `FolioWisePostingBreakUp`
4. Calculate and post FX gain/loss as a separate GL line

---

### ADV-002 — HIGH
### Advance Currency ≠ Folio Currency Not Detected

**Where:** `Reservation_T_AdvanceRequest_Save.sql`

**What is wrong:**
When an advance is posted in LKR (`AdvanceRequestHeaders.CurrencyCode = 'LKR'`) but the
folio is billed in USD (because rate code changed or guest is on FC rate), the system does
not detect this mismatch. The advance credit is applied at face value without conversion,
resulting in a LKR 50,000 advance appearing as a USD 50,000 credit — or vice versa.

**Impact:**
- Guest balance is wildly incorrect when currencies differ
- Night audit breakup shows incorrect AdvanceDeposit in `FolioWisePostingBreakUp`
- Report shows advance as room currency without any FX conversion

**Fix:**
In new GL system: check `AdvanceRequestHeaders.CurrencyCode` vs `FolioHeader.CurrencyId`.
If different, convert using `ExchangeRate` table and log as ADV-CurrencyMismatch in GL_IssueLog.

---

### ADV-003 — HIGH
### Refund Can Exceed Original Advance Amount

**Where:** `Advance_Payment_Cancellation_T_Save.sql`

**What is wrong:**
The cancellation SP does not validate that the refund amount ≤ the original advance paid.
If called multiple times (or with a wrong amount), the system can process a refund larger
than what the guest actually paid, creating a negative advance balance.

**Impact:**
- Guest ledger shows a net credit that was never received
- Hotel pays out more than was received
- Revenue figures are understated

**Fix:**
In `Advance_Payment_Cancellation_T_Save`: add check:
`IF @RefundAmount > (AdvanceRequestDetails.PaidAmount - AlreadyRefunded) → RAISERROR`
In GL processing pipeline: flag any `RefundedAmount > PaidAmount` as `RULE-AD-003`.

---

### ADV-004 — MEDIUM
### No Partial Advance Application Support

**Where:** `Reservation_T_AdvanceRequest_Save.sql`

**What is wrong:**
The system assumes the entire advance is applied at once on check-in. There is no mechanism
to apply 30% at arrival and 70% on day 3, or to track how much of an advance has been applied
vs how much remains. `FolioWisePostingBreakUp.AdvanceDeposit` applies the full advance on
the first night of the breakup calculation.

**Impact:**
- A USD 500 advance for a 5-night stay is all applied on night 1
- Night 1 shows a -$450 credit balance; nights 2-5 show full charges
- Guest ledger balance per day is misleading
- Spread-across-stay logic is not possible

**Fix:**
Add fields to `AdvanceRequestHeaders`: `AppliedAmount`, `RemainingAmount`.
Allow multiple application records. In GL processing, distribute across stay nights proportionally
(by nightly rate) or flag for manual allocation decision.

---

### ADV-005 — MEDIUM
### No Handling of Excess Advance (Advance > Total Charges)

**Where:** Advance application flow — no code found for this scenario

**What is wrong:**
If a guest pays an advance of USD 1,000 but their total stay charges are only USD 700,
there is USD 300 excess. The system has no defined behavior for this:
- Does it carry over to the next reservation?
- Is it refunded automatically?
- Does it remain as a credit?

**Impact:**
- Undefined behavior leads to inconsistent handling per operator
- Guest ledger may show a permanent credit that is never cleared
- Checkout balance validation fails even though guest has no outstanding charges

**Fix:**
Define policy: Excess advance = automatic refund OR carryover to city ledger OR manual decision.
Add `ExcessHandlingPolicy` config. In GL_IssueLog: flag as `AdvanceExcessDetected` (RULE-AD-004).

---

### ADV-006 — MEDIUM
### Room Change After Advance Applied — Advance Not Re-Attributed

**Where:** Room change process + advance application

**What is wrong:**
When a guest changes room mid-stay after the advance has already been applied to the original
folio, the advance credit remains on the old folio. Revenue is transferred to the new folio
via `Folio_TransferLog`, but the advance deposit credit is not re-attributed.

**Impact:**
- Old folio shows advance credit with no charges → appears over-credited
- New folio shows full charges with no advance → appears underpaid
- GL balance for the reservation is correct in total but wrong per folio

**Fix:**
In room change process: check for applied advances on source folio. If found,
reverse the advance credit on source folio and re-apply on destination folio.
Use `Folio_TransferLog` to trigger advance re-attribution. Log in GL_Corrections.

---

### ADV-007 — MEDIUM
### Advance Application Has No Validation Guards

**Where:** `Reservation_T_AdvanceRequest_Save.sql`

**What is wrong:**
The SP applies the advance without checking:
1. Is the reservation still active? (guest may have cancelled)
2. Are the `chargesList` charge codes valid for this reservation's rate plan?
3. Is the advance being applied more than once (double application)?
4. Is the advance within a reasonable date range of the stay (not a stale advance)?

**Impact:**
- Cancelled guests can still have advances applied to their folio
- Wrong charge codes in `chargesList` cause wrong revenue classification
- Advance applied twice doubles the credit entry

**Fix:**
Add pre-application validation:
- Check `ReservationHeaders.Status IN ('Reserved', 'InHouse')`
- Check `AdvanceRequestHeaders.IsApplied = 0` (add this column)
- Validate `chargesList` codes exist in `ChargeCodes` and match reservation's rate plan

---

## PROCESS ISSUES (Beyond Code)

### P001 — No "starting balance" concept for a reservation
The guest ledger has no formal concept of "opening balance per reservation per day."
Each day should start with: previous day closing balance + today's charges = closing balance.
Currently each day's charges are posted independently without a running balance check.

### P002 — Advance deposits not linked to guest ledger balance
Advance payments (`AdvanceRequestHeaders/Details`) are a separate flow and not reflected
in the real-time guest ledger balance. A guest who paid a $500 advance still shows as
$500 outstanding in the ledger until the advance is "transferred" at check-in.

### P003 — Package postings (meal plans, etc.) breakup not always correct
When a room rate includes packages (e.g., room + breakfast), the breakup between
room revenue and F&B revenue depends on `FolioWisePostingBreakUp` correctly splitting
the package. If the charge code on the rate plan is wrong, the entire package posts
as "Room Revenue" with no F&B component.

---

## SUMMARY TABLE

| # | Severity | Area | One-line Summary |
|---|----------|------|-----------------|
| 001 | CRITICAL | DayEnd SP | BreakUp recalculates entire stay nightly |
| 002 | CRITICAL | BreakUp SP | Duplicate reservations → doubled revenue |
| 003 | HIGH | Void process | Hard delete loses audit trail |
| 004 | HIGH | FolioDetails | No PK constraint on table |
| 005 | HIGH | Reporting | Revenue pulled from wrong table |
| 006 | HIGH | ChargeCodes | RevenueType column empty |
| 007 | MEDIUM | Admin tables | Silent failures patched manually |
| 008 | MEDIUM | Room Change | Folio linkage after room change |
| 009 | MEDIUM | Checkout | No zero-balance enforcement |
| 010 | LOW | DayEnd Summary | Summary not traceable to detail |
| P001 | Process | Balance | No running balance per reservation |
| P002 | Process | Advance | Deposits not in real-time balance |
| P003 | Process | Packages | Package breakup may be wrong |
| ADV-001 | HIGH | Advance FX | No FX policy for advance application |
| ADV-002 | HIGH | Advance Currency | Advance currency ≠ folio currency not detected |
| ADV-003 | HIGH | Advance Refund | Refund can exceed original advance amount |
| ADV-004 | MEDIUM | Advance | No partial advance application support |
| ADV-005 | MEDIUM | Advance | No handling of excess advance |
| ADV-006 | MEDIUM | Advance | Room change after advance applied — not re-attributed |
| ADV-007 | MEDIUM | Advance | No validation guards before advance application |
