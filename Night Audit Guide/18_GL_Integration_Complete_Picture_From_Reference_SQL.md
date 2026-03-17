# 18 — The Complete GL Integration Picture (From Actual Reference SQL)

> Source: `Gl 2023-2025 Diff AND Entries.sql` — actual reconciliation script used in production
> This file corrects and extends what was said in files 14–17, based on real code.

---

## What I Got Wrong in Files 14–17 (Corrections First)

```
WHAT I SAID                              REALITY (FROM THE SQL)
──────────────────────────────────────   ──────────────────────────────────────────────
"DayEndSummaryGuestLedger is missing     WRONG. It already has ALL categories:
 the category breakdown"                 OpeningBalance, RoomRev, FnB, ExtraRev,
                                         Discount, Rebates, Deposits, DepositRefund,
                                         Settlements, ClosingBalance, TaxRemoval

"No GL reconciliation check exists"      WRONG. A reconciliation script EXISTS.
                                         It compares GL vs FO data day by day.
                                         It is run manually — not auto at night audit.

"You need a new GuestLedgerSummary       WRONG. DayEndSummaryGuestLedger already
 table with category breakdown"          IS this table — with all the right columns.
```

**The foundation is much stronger than I thought.** What is missing is automation and enforcement, not the data structure.

---

## The Two Databases — The Full Picture

```
┌──────────────────────────────────────────────────────────────────────────────┐
│  DATABASE 1: hotelresweb  (Hotel Front Office)                                │
│  ─────────────────────────────────────────────────────────────────────────   │
│  FolioChargers          — every individual transaction per guest             │
│  DayEndSummaryGuestLedger — nightly summary (already has full category split) │
│  ReservationHeaders     — guest reservations                                  │
│  FolioHeaders           — folio per reservation                               │
│  ExtraPostings          — restaurant/bar charges                              │
│                                                                                │
│  DATABASE 2: eFinancials_Accounting  (Destinity GL / Accounting System)       │
│  ─────────────────────────────────────────────────────────────────────────   │
│  AccTxnDetails          — current GL journal entries                          │
│  accHistoryAccTxnDetails — archived GL entries (older dates)                 │
│  Destinity_GLIntegrationAccountMapping — maps blockcode → GL account code    │
│    blockcode 'INH' = "In-House Guests" A/R account                           │
└──────────────────────────────────────────────────────────────────────────────┘
```

**They are two separate databases on the same SQL Server.**
The hotel FO system writes to `hotelresweb`.
The GL system reads from `hotelresweb` via the posting SPs (GL_ and DayEnd_GL_) and writes to `eFinancials_Accounting`.

---

## The Complete Flow — From Guest Charge to GL Entry

```
GUEST CHECK-IN → POSTING → GL → RECONCILIATION

Step 1: Guest posts a charge (e.g., Room 101, Room Rate 8,500)
        → INSERT into hotelresweb..FolioChargers
          (DRCR='D', ChargeAmount=8,500, Narration='Room Sale')

Step 2: Night Audit runs DayEnd_SummaryGuestLedger_M_Save
        → Aggregates FolioChargers for today
        → INSERT/UPDATE hotelresweb..DayEndSummaryGuestLedger:
          BusinessDate  = 12-Mar-2026
          OpeningBalance= 5,000        ← yesterday's ClosingBalance
          RoomRev       = 8,500        ← room charges today
          FnB           = 3,200        ← restaurant charges today
          Settlements   = -10,000      ← payments collected today
          ClosingBalance= 6,700        ← OpeningBalance + Revenue - Settlements

Step 3: GL Posting SPs run (GL_POSTING_COMMON_SP / DayEnd_GL_ SPs)
        → Read DayEndSummaryGuestLedger
        → INSERT into eFinancials_Accounting..AccTxnDetails:
          acccode = (SELECT acccode WHERE blockcode='INH')  ← A/R In-House account
          modname = 'H'                                     ← Hotel module
          Narration = 'Room Sale'                           ← identifies transaction type
          drcr = 'D'                                        ← Debit A/R (guest owes us)
          accamount = 8,500

Step 4: Reconciliation Script runs (the reference SQL)
        → Reads AccTxnDetails WHERE blockcode='INH'        ← GL side
        → Reads DayEndSummaryGuestLedger                   ← FO side
        → Calculates Diff = GL amount - FO amount for each category
        → If Diff ≠ 0 → shows as journal entry to correct
```

---

## How the GL Identifies Transaction Types — The Narration Pattern

This is critical. The GL does NOT have a structured `TransactionType` column. Instead it uses **free-text Narration matching**:

```sql
-- Room Revenue:
modname = 'H' AND Narration = 'Room Sale'

-- Restaurant / Extra (F&B):
modname = 'R'                          ← different module code for restaurant

-- Advance Deposit received:
modname = 'H' AND Narration LIKE 'Advance Received from Document No%'
-- OR:
modname = 'H' AND Narration LIKE 'Transfer of Advance Received from Document No%'

-- Advance Refund:
modname = 'H' AND Narration LIKE '%Advance Refund from Document No%'

-- Discount:
modname = 'H' AND Narration LIKE '%Discount%'

-- Settlement (payment collected):
modname = 'H' AND Narration LIKE 'Settlement of Room Sales for Invoice No%'

-- Extra Posting (bill to room):
modname = 'H' AND (Narration = 'Extra Posting Bill Settlement : BILL TO ROOM'
                OR Narration = 'Extra Posting Bills Settlement of BILL TO ROOM')

-- Rebates:
modname = 'H' AND Narration LIKE '%Rebate%'

-- Direct Entries (manual GL, not from hotel system):
modname NOT IN ('R', 'H')
```

**This is a critical risk.** If anyone changes a Narration string — even slightly (e.g., "Room Sale" becomes "Room Revenue") — the reconciliation script silently fails to match it and shows a false discrepancy.

---

## What DayEndSummaryGuestLedger Already Stores

From the reference SQL, querying this table, we can see the **full column list**:

```sql
SELECT
    BusinessDate,
    OpeningBalance,    -- yesterday's closing = today's opening
    RoomRev,           -- room charges for the night
    FnB,               -- food & beverage (restaurant)
    ExtraRev,          -- extra postings (non-restaurant extras)
    Discount,          -- discounts given
    Rebates,           -- rebates posted
    Deposits,          -- advance deposits received
    DepositRefund,     -- advance deposit refunds
    Settlements,       -- payments collected (stored as NEGATIVE)
    ClosingBalance,    -- OpeningBalance + all movements
    TaxRemoval         -- taxes removed/reversed
FROM hotelresweb..DayEndSummaryGuestLedger
WHERE PropertyId = @PropertyID
  AND BusinessDate BETWEEN @DateStart AND @DateEnd
```

**This IS the Guest Ledger summary table. It already has the full breakdown.**

---

## The Closing Balance Formula — Verified from the SQL

From the reference script, the ClosingBalance is calculated as:

```
ClosingBalance = OpeningBalance
              + RoomRev
              + FnB
              + ExtraRev
              - Discount      (reduces what guest owes)
              - Rebates        (reduces what guest owes)
              + Deposits       (advance received = hotel owes guest = increases liability)
              - DepositRefund  (refund given = reduces liability)
              - Settlements    (stored negative, so -(-x) = +x deducted)
              - TaxRemoval

Note: Settlements is stored as NEGATIVE in the table.
That is why the GL report query does: SUM(Settlements * -1) to get the positive value.
```

---

## The Reconciliation Logic — How It Works

The reference SQL is a **daily difference checker**. For each day in the date range it does:

```
GL Side (eFinancials_Accounting..AccTxnDetails WHERE acccode = INH account):
  Gl_RoomRev     = SUM of Room Sale entries on that acccode
  Gl_RestExtra   = SUM of Restaurant entries (modname='R')
  Gl_Advance     = SUM of Advance entries
  Gl_Refund      = SUM of Refund entries
  Gl_Discount    = SUM of Discount entries
  Gl_Settlements = SUM of Settlement entries
  Gl_Rebates     = SUM of Rebate entries
  DirectEntries  = SUM of anything NOT from Hotel or Restaurant modules

FO Side (hotelresweb..DayEndSummaryGuestLedger):
  RoomRev, FnB+ExtraRev, Discount, Rebates, Deposits, DepositRefund, Settlements

Output:
  Diff_RoomRev     = Gl_RoomRev - FO_RoomRev             ← should be 0
  Diff_RestExtra   = Gl_RestExtra - FO_RestExtra          ← should be 0
  Diff_Advance     = Gl_Advance - FO_Advance              ← should be 0
  ... (all categories)

Then produces a journal entry for each non-zero Diff:
  If Diff > 0 → GL has more than FO → must CREDIT to correct
  If Diff < 0 → FO has more than GL → must DEBIT to correct
```

**Note:** The script uses a `> 0.5` threshold to ignore rounding differences (LKR 0.50 and below are ignored).

---

## The modname Values — What They Mean

```
modname    Meaning in GL                     Where it comes from in FO
─────────  ─────────────────────────────    ──────────────────────────────────
'H'        Hotel module                     Front office postings (room, advance, settlement)
'R'        Restaurant module                Extra postings from POS/Restaurant
Others     Direct GL entries               Manual entries in Destinity — NOT from hotel system
```

**"Direct Entries" (modname NOT IN 'R','H') are a reconciliation problem.** These are manual GL entries made directly in the accounting system, bypassing the hotel system. They appear as unexplained differences when reconciling.

---

## The History Tables — Why They Exist

The script reads BOTH:
- `AccTxnDetails` — current live GL entries
- `accHistoryAccTxnDetails` — archived historical GL entries

Destinity periodically archives old GL entries to the history table to keep `AccTxnDetails` fast. The reference script must query BOTH to get the full picture for a date range spanning 2023–2025.

**This is why the date range in the script header is `2025-03-01` to `2025-03-31`** — it queries both live and history tables to get accurate numbers.

---

## The Three Risks in the Current System

### Risk 1: Narration-Based Classification (Most Critical)

```
The GL uses free-text Narration to classify transactions.
If anyone changes how the hotel system writes Narrations:

  Before: Narration = 'Room Sale'                 → classified as Room Revenue ✓
  After:  Narration = 'Room Revenue'              → classified as DirectEntries ✗
                                                    (falls into modname NOT IN 'R','H')

Result: Room Revenue shows as 0 on GL side, but DirectEntries shows amount.
        Reconciliation shows Diff_RoomRev = full amount.
        An auditor sees a "discrepancy" that is actually just a naming change.
```

**Fix needed:** Replace Narration matching with a structured `TransactionTypeCode` column in `AccTxnDetails`. The posting SPs should write a code (`'ROOM'`, `'FNB'`, `'ADV'`, `'SET'`) not just free text.

### Risk 2: Manual GL Entries (DirectEntries)

```
DirectEntries = GL entries NOT from hotel system (modname NOT in 'H','R')
These are posted directly in Destinity by the accountant.
They affect the A/R In-House balance in the GL.
But DayEndSummaryGuestLedger has no corresponding column for them.

Result: The reconciliation will always show a Diff equal to the DirectEntries amount
        even when everything else is perfect.
```

**Fix needed:** DayEndSummaryGuestLedger should have a `DirectGLEntries` column that the accountant manually reconciles each period.

### Risk 3: Reconciliation Is Manual — Not Enforced

```
The reference SQL is a DIAGNOSTIC TOOL run manually when someone suspects a problem.
It is NOT run automatically at the end of every night audit.

Scenario: Night audit completes, date rolls to next day.
          GL posting SP had a bug — posted wrong amount to 'INH' account.
          Nobody notices until someone manually runs this script (days or weeks later).
          By then, many more transactions have posted on top — harder to trace.
```

**Fix needed:** After `DayEnd_SummaryGuestLedger_M_Save` runs and after GL posting SPs complete, automatically run the diff check. If any Diff > threshold → set a flag. Send an alert. The night audit completion screen should show "GL Reconciled ✓" or "GL Discrepancy ⚠ — Do Not Roll Date."

---

## What the GuestLedger.xlsx and LedgerFolioNewBranchWise.xlsx Likely Show

Based on everything we know:

**GuestLedger.xlsx** — the actual Guest Ledger report output:
```
This is likely the output of DayEndSummaryGuestLedger query:
BusinessDate | Opening | RoomRev | FnB | ExtraRev | Discount | Rebates |
             Deposits | DepositRefund | Settlements | TaxRemoval | Closing

This IS a proper Guest Ledger — Opening → Movements → Closing.
One row per date.  Used by accountant / night auditor.
```

**LedgerFolioNewBranchWise.xlsx** — the folio-level summary by branch:
```
This is likely a per-room/per-reservation summary grouped by property:
Property | Room | Guest | Folio | Charges | Payments | Balance

This is an In-House List / Folio Summary by Branch.
It is NOT a Guest Ledger — it doesn't reconcile to GL.
But it is useful as an operational report for the front desk manager.
```

---

## What Is Actually Correct in Your System (Updated Verdict)

```
COMPONENT                           STATUS        NOTES
──────────────────────────────────  ──────────    ──────────────────────────────────
FolioChargers (transaction detail)  ✓ CORRECT     Per-guest, per-charge detail
DayEndSummaryGuestLedger (summary)  ✓ CORRECT     Has all categories, properly structured
GL posting to eFinancials           ✓ CORRECT     Posts to INH account via modname+Narration
Reconciliation script               ✓ EXISTS      But manual, not automatic
FolioChargers_T_Select (folio view) ✓ CORRECT     Used for front desk — right purpose
GuestLedger.xlsx report             ✓ LIKELY OK   Shows the GL ledger summary
LedgerFolioNewBranchWise.xlsx       ✓ USEFUL      But not a Guest Ledger — rename it

Narration-based GL classification   ✗ FRAGILE     Should use structured type codes
Manual reconciliation               ✗ RISKY       Should be automatic at night audit end
DirectEntries not tracked in FO     ✗ GAP         Manual GL entries cause phantom diffs
No auto-block on GL mismatch        ✗ RISKY       Night audit can complete with wrong GL
accHistoryAccTxnDetails needed      ✓ HANDLED     Script queries both — good practice
```

---

## The Three-Line Summary

```
1. Your DayEndSummaryGuestLedger IS a proper Guest Ledger — it has OpeningBalance,
   all movement categories, and ClosingBalance. The data is RIGHT.

2. Your GL integration IS working — transactions flow to eFinancials via modname/Narration.
   The reconciliation script proves both sides match (when everything works).

3. The risk is the NARRATION DEPENDENCY and MANUAL RECONCILIATION.
   If Narration text changes, or if someone posts directly to GL, the diff appears
   but no one knows until the script is run manually.
   Automate the reconciliation check at night audit end — that is the #1 priority fix.
```

---

*File: 18_GL_Integration_Complete_Picture_From_Reference_SQL.md*
*Created: 2026-03-13*
*Project: Scienter Hotel ERP — Guest Ledger Module*
*Source: Gl 2023-2025 Diff AND Entries.sql + FolioEntry.cs + DayEndEntry.cs*
