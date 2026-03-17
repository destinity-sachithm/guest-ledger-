# 28 — Current System: What Must Change vs What Can Stay — DRCR, TransferLog, Minimum Viable Upgrades

> Question: We don't have a proper DRCR column on FolioChargers.
>           We do have a TransferLog for tracking folio transfers.
>           Can we manage all the scenarios without changing DRCR?
>           What is the minimum we actually need to change?

---

## First — What Does "Not Having DRCR" Actually Mean?

There are TWO possible situations. Which one you have changes everything:

```
SITUATION A — Signed Amounts (positive and negative mixed)
──────────────────────────────────────────────────────────────────────
FolioCharger rows:
  Amount =  8,500   ← Room charge (positive = debit)
  Amount =    765   ← Tax (positive = debit)
  Amount = -8,500   ← Payment (negative = credit)
  Amount =  -765   ← Tax Removal (negative = credit)

Balance = SUM(Amount) = 8,500 + 765 - 8,500 - 765 = 0  ✓

Works mathematically. Many older systems do this.
The "sign" carries the direction. No separate DRCR column needed.

──────────────────────────────────────────────────────────────────────
SITUATION B — All Positive, Direction Implied by Type
──────────────────────────────────────────────────────────────────────
FolioCharger rows:
  Amount = 8,500   PostingType = 'CHARGE'
  Amount =   765   PostingType = 'TAX'
  Amount = 8,500   PostingType = 'PAYMENT'
  Amount =   765   PostingType = 'TAXREMOVAL'

Balance = SUM(Charges) + SUM(Tax) - SUM(Payments) - SUM(TaxRemoval)
  ← direction comes from PostingType. Each type hard-coded as + or -.

This is FRAGILE. If a new PostingType is added and the balance SP is not updated,
balance is WRONG and nobody notices until reconciliation fails.
```

**Which situation is your system? The answer determines what needs to change.**

---

## Part 1: The Honest Assessment — What CAN You Manage Without Changing DRCR?

```
OPERATION                         SIGNED AMOUNTS    DRCR COLUMN    VERDICT
──────────────────────────────    ──────────────    ───────────    ─────────────────────────
Balance calculation               ✓ WORKS           ✓ WORKS        Signed amounts fine
Folio display (running balance)   ✓ WORKS           ✓ WORKS        Signed amounts fine
Payment posting                   ✓ WORKS           ✓ WORKS        Negative amount = payment
Simple reversal (void charge)     ✓ WORKS           ✓ WORKS        Post negative of original
Night charge posting              ✓ WORKS           ✓ WORKS        Positive = DR charge
Transfer tracking                 ✓ TransferLog      ✓ LinkedTxnId  BOTH WORK — different approach
Tax removal (post close date)     ⚠ RISKY           ✓ WORKS        Need to distinguish from payment
FX gain/loss                      ⚠ RISKY           ✓ WORKS        Need to know direction
Reporting by category             ✗ BROKEN          ✓ WORKS        Signed amount alone not enough
Audit trail (void vs real CR)     ✗ BROKEN          ✓ WORKS        Cannot tell void from payment
GL mapping per transaction type   ✗ BROKEN          ✓ WORKS        Cannot map negative = which GL?
```

**The verdict:** Signed amounts CAN maintain a correct balance. But reporting and GL mapping will always be fragile or broken without knowing WHAT each negative row IS.

---

## Part 2: The Real Problem — One Negative Has Many Meanings

```
Amount = -1,000

What does it mean?

  OPTION A: Guest made a payment of 1,000  (Category = P)
  OPTION B: Manager gave a 1,000 discount  (Category = K)
  OPTION C: Tax removal of 1,000           (Category = M)
  OPTION D: Void of a wrong charge         (Category = void/reversal)
  OPTION E: Transfer OUT to another folio  (Category = X)
  OPTION F: Package credit of 1,000        (Category = N)
  OPTION G: Advance deposit applied        (Category = A)

All of these are Amount = -1,000.
All of them reduce the guest's balance by the same LKR amount.
From the balance perspective: all identical.
From the GL perspective: all go to DIFFERENT accounts.
From the report perspective: all show in DIFFERENT columns.

This is the CORE PROBLEM with using only signed amounts without a category column.
```

### What the Reconciliation Script Has to Do Today

```
Because there is no Category column, the script does this:

IF Narration LIKE '%Room%'          → Room Revenue
IF Narration LIKE '%Tax%'           → Tax
IF Narration LIKE '%Settlement%'    → Payment
IF Narration LIKE '%Transfer%'      → Transfer
IF Narration LIKE '%Removal%'       → Tax Removal
ELSE                                → Unknown/Manual

This is the "narration dependency" problem from File 18.
It works until someone changes the narration wording.
Then silently miscategorizes → wrong report → wrong GL reconciliation.
```

---

## Part 3: What You MUST Add (Non-Negotiable for Correct System)

These are the minimum changes that directly fix the above problems.
All are **ADD COLUMN** operations — no existing data needs to change.

### Change 1: Add ChargeCodeCategory Column

```sql
-- Most important change. Fixes reporting, GL mapping, audit trail.
-- Backward compatible: existing rows get default 'O' (Other), then batch-updated.

ALTER TABLE FolioChargers ADD
    ChargeCodeCategory   CHAR(1)   NULL;
    -- R = Room Revenue
    -- F = F&B
    -- O = Other/Extra
    -- T = Tax
    -- P = Payment (was: Settlement)
    -- M = Tax Removal
    -- K = Discount
    -- J = Rebate/Allowance
    -- X = Transfer Out
    -- Y = Transfer In
    -- N = Package Credit
    -- Q = Refund
    -- Z = Complimentary Offset
    -- A = Advance Deposit Applied

-- Batch update existing data (one-time migration):
UPDATE FolioChargers SET ChargeCodeCategory =
    CASE
        WHEN PostingType = 'ROOM'        THEN 'R'
        WHEN PostingType = 'FNB'         THEN 'F'
        WHEN PostingType = 'TAX'         THEN 'T'
        WHEN PostingType = 'SETTLEMENT'  THEN 'P'
        WHEN PostingType = 'TAXREMOVAL'  THEN 'M'
        WHEN PostingType = 'TRANSFER'    THEN 'X'
        WHEN PostingType = 'DISCOUNT'    THEN 'K'
        ELSE 'O'  -- everything else = Other
    END
WHERE ChargeCodeCategory IS NULL;

-- Make it required for new rows:
ALTER TABLE FolioChargers ALTER COLUMN ChargeCodeCategory CHAR(1) NOT NULL;
```

**Effect:**
- Every negative row now has a NAME. `-1,000 Category='P'` = Payment. `-1,000 Category='M'` = Tax Removal.
- GL mapping can now use Category instead of Narration text matching.
- Reports split correctly: Room Revenue | Tax | Payments | Tax Removal | Transfers.
- Reconciliation script replaced with clean query: `SUM(Amount) WHERE Category='P'`.

---

### Change 2: Add IsVoided Flag

```sql
-- Separates "voided/reversed rows" from "real credit rows".
-- Without this: a void looks identical to a payment in your data.

ALTER TABLE FolioChargers ADD
    IsVoided           BIT       NOT NULL DEFAULT 0,
    VoidedByUserId     INT       NULL,
    VoidedOn           DATETIME  NULL;

-- Clean folio balance (what guest sees):
SELECT SUM(Amount)
FROM FolioChargers
WHERE FolioHeaderId = @FolioHeaderId
  AND IsVoided = 0;           -- ← excludes voided rows AND their reversals

-- Full audit balance (must equal zero if correctly voided):
SELECT SUM(Amount)
FROM FolioChargers
WHERE FolioHeaderId = @FolioHeaderId;  -- includes everything, should still = 0
```

---

### Change 3: Add ParentChargeId (Optional But Valuable)

```sql
-- Links a void/reversal/tax-removal/transfer-in to the original charge.
-- Without this: you can't answer "which original posting did this reversal cancel?"

ALTER TABLE FolioChargers ADD
    ParentChargeId     INT       NULL REFERENCES FolioChargers(FolioChargerId);

-- Tax removal example:
--   Original: FolioChargerId=102, Category='T', Amount=900
--   Removal:  FolioChargerId=201, Category='M', Amount=-900, ParentChargeId=102
-- Now you can trace: "what tax was removed?" → find Category='M', join ParentChargeId

-- This is OPTIONAL. If you have the TransferLog and your void process already
-- links rows some other way, ParentChargeId can be deferred.
```

---

### Change 4: Add DRCR as Computed Column (Zero Migration Cost)

```sql
-- THIS IS THE KEY INSIGHT:
-- You don't need to change how amounts are stored.
-- Just add DRCR as a persisted computed column derived from the sign of Amount.

ALTER TABLE FolioChargers ADD
    DRCR AS (CASE WHEN Amount >= 0 THEN 'D' ELSE 'C' END) PERSISTED;

-- Now every row has DRCR.
-- No existing SP breaks — Amount unchanged.
-- New SPs and reports can use DRCR.
-- Old SPs still use Amount signs — both work.

-- Balance query using DRCR (for new code):
SELECT
    SUM(CASE WHEN DRCR = 'D' THEN  Amount ELSE 0 END) AS TotalDebits,
    SUM(CASE WHEN DRCR = 'C' THEN -Amount ELSE 0 END) AS TotalCredits,
    SUM(Amount)                                         AS Balance
FROM FolioChargers
WHERE FolioHeaderId = @FolioHeaderId AND IsVoided = 0;
```

**This gives you the DRCR column the clean design requires — with zero data migration, zero risk to existing SPs.**

---

## Part 4: The TransferLog — Can It Replace LinkedTransactionId?

### What LinkedTransactionId Does in the Clean Design

```
FolioTransaction (Transfer OUT on Folio 1):
  FolioChargerId = 301, FolioHeaderId = 1, Amount = -8,500 (X)
  LinkedTransactionId = 302  ← points to the matching Transfer IN

FolioTransaction (Transfer IN on Folio 2):
  FolioChargerId = 302, FolioHeaderId = 2, Amount = +8,500 (Y)
  LinkedTransactionId = 301  ← points to the matching Transfer OUT

From any row: "Where did this transfer come from/go to?" → follow LinkedTransactionId.
```

### What TransferLog Does

```
TransferLog:
  TransferLogId = 50
  SourceFolioHeaderId = 1
  TargetFolioHeaderId = 2
  Amount = 8,500
  TransferDate = 2026-03-10
  TransferredByUserId = 7
  Reason = 'Guest request — move F&B to company folio'

  SourceFolioChargerId = 301   ← NEW FIELD (if you add it)
  TargetFolioChargerId = 302   ← NEW FIELD (if you add it)
```

### Comparison: TransferLog vs LinkedTransactionId

```
CAPABILITY                          TRANSFER LOG    LINKED TXN ID    VERDICT
──────────────────────────────────  ────────────    ─────────────    ──────────────────────
Find counterpart of a transfer row  Need JOIN       Direct ID        LinkedTxnId is simpler
List all transfers for a date       Direct          Need GROUP BY    TransferLog is cleaner
Report: transfers by reason/type    Direct          Not possible     TransferLog wins
Audit: who transferred what/why     Direct          Not possible     TransferLog wins
"Did this charge move from?"        JOIN needed     Direct           LinkedTxnId is simpler
Prevent orphan transfers            Enforced        Enforced by FK   Both work
Self-joining complexity             None            Minor            TransferLog is cleaner

VERDICT: TransferLog is BETTER than LinkedTransactionId for OPERATIONAL queries.
         LinkedTransactionId is better for ROW-LEVEL traversal.
         If you have TransferLog AND you add the FK references above: YOU WIN BOTH.
```

### Add Two FK Fields to Your Existing TransferLog

```sql
-- Existing TransferLog already has the business data.
-- Just add references to the specific charge rows:

ALTER TABLE FolioTransferLog ADD
    SourceFolioChargerId   INT   NULL REFERENCES FolioChargers(FolioChargerId),
    TargetFolioChargerId   INT   NULL REFERENCES FolioChargers(FolioChargerId);

-- Now you have:
--   TransferLog: why, when, who, which folios
--   FolioChargerId links: which exact rows were created
-- This is BETTER than pure LinkedTransactionId alone.
```

---

## Part 5: The Complete Minimum Viable Upgrade — What to Do

```
CHANGE                          EFFORT    RISK      VALUE     DO IT?
──────────────────────────────  ────────  ────────  ────────  ──────────────────────────
ADD ChargeCodeCategory column   Low       Low       CRITICAL  ✓ YES — do this first
  (batch-update existing rows)
  (enforce on new rows via SP)

ADD IsVoided column             Low       Low       HIGH      ✓ YES
  (default 0 for existing)

ADD DRCR computed column        Zero      Zero      MEDIUM    ✓ YES — zero cost, free win
  (CASE WHEN Amount>=0 THEN D)

ADD SourceFolioChargerId &      Low       Low       MEDIUM    ✓ YES — enhances existing
TargetFolioChargerId to                                         TransferLog
TransferLog

ADD ParentChargeId column       Medium    Low       MEDIUM    ⚠ DEFER — nice to have,
  (for void/reversal chains)                                    not critical for V1

DO NOT change Amount signs      Zero      Zero      —         ✓ KEEP signed amounts
  (existing SPs still work)                                     Don't break what works

DO NOT add LinkedTransactionId  Zero      Zero      —         ✓ SKIP — TransferLog
  (redundant with TransferLog)                                  already handles this

DO NOT rename FolioChargers     —         HIGH      Low       ✗ SKIP — table rename
  to FolioTransaction                                           breaks all SPs, views,
                                                                reports, ORM mappings
```

---

## Part 6: The Before and After — Same System, Minimal Changes

### BEFORE (Current System)

```sql
-- How balance is calculated today (risky: depends on PostingType logic)
SELECT SUM(
    CASE
        WHEN PostingType IN ('ROOM', 'FNB', 'TAX', 'EXTRA')    THEN  Amount
        WHEN PostingType IN ('SETTLEMENT', 'TAXREMOVAL', 'DISC') THEN -Amount
        WHEN PostingType = 'TRANSFER'                            THEN
             CASE WHEN SourceFolioHeaderId = @FolioHeaderId     THEN -Amount
                  ELSE                                                Amount END
        ELSE 0
    END
) AS Balance
FROM FolioChargers
WHERE FolioHeaderId = @FolioHeaderId;

-- Problem: add a new PostingType and forget to add it here → balance wrong
-- Problem: Transfer logic depends on knowing which side of the transfer we're on
-- Problem: Narration-based GL mapping breaks silently
```

### AFTER (Four Columns Added)

```sql
-- Balance query (clean, stable, never needs updating for new types):
SELECT SUM(Amount) AS Balance
FROM FolioChargers
WHERE FolioHeaderId = @FolioHeaderId
  AND IsVoided = 0;
-- Amount is already signed. Sum is balance. Done.

-- Revenue breakdown for Guest Ledger report (now possible):
SELECT
    SUM(CASE WHEN ChargeCodeCategory = 'R' AND DRCR = 'D' THEN Amount ELSE 0 END) AS RoomRevenue,
    SUM(CASE WHEN ChargeCodeCategory = 'F' AND DRCR = 'D' THEN Amount ELSE 0 END) AS FnBRevenue,
    SUM(CASE WHEN ChargeCodeCategory = 'T' AND DRCR = 'D' THEN Amount ELSE 0 END) AS TaxPosted,
    SUM(CASE WHEN ChargeCodeCategory = 'M'                THEN Amount ELSE 0 END) AS TaxRemoval,
    SUM(CASE WHEN ChargeCodeCategory = 'P'                THEN Amount ELSE 0 END) AS Settlements,
    SUM(CASE WHEN ChargeCodeCategory = 'X'                THEN Amount ELSE 0 END) AS TransferOut,
    SUM(CASE WHEN ChargeCodeCategory = 'Y'                THEN Amount ELSE 0 END) AS TransferIn
FROM FolioChargers
WHERE FolioHeaderId = @FolioHeaderId
  AND IsVoided = 0;
-- This is what feeds DayEndSummaryGuestLedger correctly.

-- GL mapping (clean, no narration matching):
SELECT m.GLAccountCode, m.DefaultDRCR, fc.Amount, fc.ChargeCodeCategory
FROM FolioChargers fc
JOIN GLAccountMapping m ON m.ChargeCodeCategory = fc.ChargeCodeCategory
WHERE fc.FolioHeaderId = @FolioHeaderId
  AND fc.IsVoided = 0
  AND fc.GLPosted = 0;
-- Replaces the entire Narration LIKE pattern matching in GL script.
```

---

## Part 7: The Migration SP — Safe, Rollback-Able

```sql
-- Run this once. Test on dev. Then on prod during low-traffic window.
-- Estimated time: < 5 minutes even on large tables (only adding columns, no row updates except category batch)

BEGIN TRANSACTION;

-- Step 1: Add columns with safe defaults
ALTER TABLE FolioChargers ADD
    ChargeCodeCategory   CHAR(1)   NULL,
    IsVoided             BIT       NOT NULL DEFAULT 0,
    VoidedByUserId       INT       NULL,
    VoidedOn             DATETIME  NULL;

-- Step 2: Batch update category from existing PostingType
-- ADJUST THESE CASE VALUES TO MATCH YOUR ACTUAL PostingType VALUES:
UPDATE FolioChargers SET ChargeCodeCategory =
    CASE
        WHEN PostingType LIKE '%Room%'       THEN 'R'
        WHEN PostingType LIKE '%FnB%'
          OR PostingType LIKE '%Restaurant%' THEN 'F'
        WHEN PostingType LIKE '%Tax%'
         AND Amount > 0                      THEN 'T'
        WHEN PostingType LIKE '%Tax%'
         AND Amount < 0                      THEN 'M'
        WHEN PostingType LIKE '%Settl%'
          OR PostingType LIKE '%Payment%'    THEN 'P'
        WHEN PostingType LIKE '%Transfer%'
         AND Amount < 0                      THEN 'X'
        WHEN PostingType LIKE '%Transfer%'
         AND Amount > 0                      THEN 'Y'
        WHEN PostingType LIKE '%Disc%'       THEN 'K'
        WHEN PostingType LIKE '%Rebate%'
          OR PostingType LIKE '%Allow%'      THEN 'J'
        ELSE 'O'
    END;

-- Step 3: Add FK links to TransferLog
ALTER TABLE FolioTransferLog ADD
    SourceFolioChargerId   INT   NULL REFERENCES FolioChargers(FolioChargerId),
    TargetFolioChargerId   INT   NULL REFERENCES FolioChargers(FolioChargerId);

-- Step 4: Verify category is set on all rows
IF EXISTS (SELECT 1 FROM FolioChargers WHERE ChargeCodeCategory IS NULL)
BEGIN
    ROLLBACK;
    PRINT 'Migration failed: some rows still have NULL ChargeCodeCategory. Check PostingType values.';
    RETURN;
END

-- Step 5: Add computed DRCR column (after Amount column exists)
ALTER TABLE FolioChargers ADD
    DRCR AS (CASE WHEN Amount >= 0 THEN 'D' ELSE 'C' END) PERSISTED;

-- Step 6: Make ChargeCodeCategory required (now that all rows have it)
ALTER TABLE FolioChargers ALTER COLUMN ChargeCodeCategory CHAR(1) NOT NULL;

COMMIT TRANSACTION;
PRINT 'Migration complete. Zero existing SP changes required.';
```

---

## Part 8: What You Get After These Four Changes

```
CAPABILITY                              BEFORE          AFTER (4 columns)
──────────────────────────────────────  ──────────────  ─────────────────────────────
Balance calculation                     ✓ Works          ✓ Works (cleaner)
Guest Ledger report by category         ✗ Broken         ✓ Works
GL mapping without narration matching   ✗ Broken         ✓ Works
Distinguish void from payment           ✗ Impossible     ✓ IsVoided flag
Tax removal tracing                     ✗ Fragile        ✓ Category='M' + ParentChargeId
Transfer source/target tracking         ✓ TransferLog    ✓ Even better (FK to rows)
Report: Room vs FnB vs Tax vs Other     ✗ Impossible     ✓ GROUP BY ChargeCodeCategory
FX direction for gain/loss calc         ✗ Fragile        ✓ DRCR='C' = credit = FX gain eligible
New PostingType added — balance breaks? ✗ YES            ✓ Never — SUM(Amount) is stable
Narration change — GL mapping breaks?  ✗ YES            ✓ Never — Category-based
Void vs real negative                   ✗ Same thing     ✓ IsVoided separates them
```

---

## Part 9: The One-Sentence Summary

```
DO:    Add ChargeCodeCategory, IsVoided, and DRCR (computed) to FolioChargers.
       Add SourceFolioChargerId + TargetFolioChargerId to FolioTransferLog.
       Keep signed amounts — they already work.
       Keep TransferLog — it's better than LinkedTransactionId.

DON'T: Rename tables. Change amount signs. Add LinkedTransactionId (redundant).
       Force a full revamp when these four columns solve 90% of the problems.

RESULT: 4 columns added. 0 existing SPs broken. System gains correct reporting,
        GL mapping, void tracking, and transfer tracing.
        Guest Ledger report becomes accurate.
        Night audit GL reconciliation becomes automatable.
```

---

*File: 28_Current_System_What_To_Change_vs_Keep_DRCR_And_TransferLog.md*
*Created: 2026-03-16*
*Project: Scienter Hotel ERP — Current System Upgrade Path*
*Decision: Minimum viable changes to get 90% of clean design benefits without full revamp*
