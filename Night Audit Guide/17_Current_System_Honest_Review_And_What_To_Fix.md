# 17 — Current System: Honest Review of What You Have vs What You Need

> Based on reading the actual source code:
> - `FolioEntry.cs` (old MVC system)
> - `FolioDetail.cs`, `FolioHeader.cs`, `FolioRepository.cs` (new Profit Center API)
> - `SpaReservationFinancialLedger.cs` (new Profit Center API — Spa module)
> - `_ReportGroups.cshtml` (old SSRS report system)

---

## What You Currently Call "Guest Ledger" — And What It Actually Is

```
┌─────────────────────────────────────────────────────────────────────────────┐
│  WHAT YOU CALL IT        │  WHAT IT ACTUALLY IS     │  CORRECT?             │
│  ────────────────────────┼──────────────────────────┼──────────────────────  │
│  "Guest Ledger" report   │  FOLIO TRANSACTION LIST   │  ✗ WRONG NAME        │
│  (SSRS, In-House cat)    │  Shows rows per charge    │  This is a FOLIO VIEW │
│                          │  per guest                │  Not a ledger         │
│  ────────────────────────┼──────────────────────────┼──────────────────────  │
│  "LedgerFolioNewBranch   │  FOLIO TOTALS PER BRANCH  │  ✗ WRONG CONCEPT     │
│   Wise" report           │  Probably: Branch → Room  │  This is an           │
│                          │  → Charges total          │  In-House List        │
│                          │                           │  NOT a Guest Ledger   │
│  ────────────────────────┼──────────────────────────┼──────────────────────  │
│  DayEnd_SummaryGuest     │  CLOSEST TO REAL LEDGER   │  ✓ PARTIALLY CORRECT  │
│  Ledger_M_Save (SP)      │  Saves nightly summary    │  But missing buckets  │
└─────────────────────────────────────────────────────────────────────────────┘
```

**The honest truth:**
What you are calling "Guest Ledger" in the front office is actually a **Folio Report** — it shows transactions per guest. That is a folio view. A real Guest Ledger is a financial reconciliation document.

This is a naming problem AND a concept problem. Both need to be fixed.

---

## What Your Code Has — Reading the Actual Files

### Old System — FolioEntry.cs

```csharp
// What FolioEntry.cs actually does:
SelectFolioChargers(roomNo, reservationHeaderId)   → FolioChargers_T_Select SP
FilterTransactionsByFolioNo(folioNo, resHeaderId)  → FolioChargers_T_Select_ById SP
CalculateBillTotal(folioNo, reservationHeaderId)   → CalculateFolioChargersToBill SP
SaveBill(billJson)                                 → Save_Folio SP
RoomToRoomTransfer(...)                            → Folio_T_RoomToRoomTransfer SP
```

**What this means:**
- The "Guest Ledger" shown to users = output of `FolioChargers_T_Select` — a list of transaction rows
- The balance is calculated ON THE FLY by `CalculateFolioChargersToBill`
- No pre-calculated current balance stored anywhere
- No snapshot of daily closing balance

**Problem:** Every time someone opens the folio screen, the system recalculates the balance from scratch by summing all rows in `FolioChargers`. For a guest staying 30 days, this means summing 150+ rows every time.

---

### New System — FolioDetail.cs (Profit Center API)

```csharp
public class FolioDetail
{
    public long FolioDetailID { get; set; }
    public long FolioHeaderID { get; set; }
    public string DRCR { get; set; } = "D";        // ← GOOD: has DR/CR direction
    public decimal? ChargeAmount { get; set; }
    public DateTime ChargeDate { get; set; }
    public int? TransferRefFolioDetailID { get; set; }       // ← links to transfer
    public int? OriginalTransferRefFolioDetailID { get; set; }
    // ... other fields
}
```

**What is GOOD:**
- `DRCR` field exists — can distinguish charges from payments/credits ✓
- `TransferRefFolioDetailID` exists — can link a transfer OUT to its Transfer IN ✓
- `ChargeDate` exists — can filter by date ✓

**What is MISSING:**
- No pre-calculated current balance in `FolioHeader` — still no `CurrentBalance` field
- No `ChargeCategory` or `PostingCategoryType` that separates Room Revenue from F&B from Tax
- No nightly snapshot table — history is recomputed every time

---

### The BEST Design in Your Own Codebase — SpaReservationFinancialLedger.cs

Here is the most professionally designed entity **already in your own code** — but only for the Spa module:

```csharp
[Table("Core_SpaReservationFinancialLedger")]
public class SpaReservationFinancialLedger
{
    public string Direction { get; set; } = "C";          // C = Credit, D = Debit
    public decimal Amount { get; set; }                    // transaction amount
    public decimal BaseAmount { get; set; }                // in base currency
    public string TransactionType { get; set; }            // what kind of transaction
    public long? ParentTransactionId { get; set; }         // parent (e.g. original charge)
    public long? RootTransactionId { get; set; }           // the very first transaction in chain
    public long? AppliedFromTransactionId { get; set; }    // which advance was applied
    public long? LinkedTransactionId { get; set; }         // paired transaction (transfer pair)
    public bool IsVoided { get; set; }                     // void flag
    public string DocumentNo { get; set; }                 // the document reference
    public string? ReferenceDocumentNo { get; set; }       // the original document reference
    public string? InvoiceNo { get; set; }                 // invoice number when settled
}
```

**This is EXACTLY how a proper financial ledger should be designed.**
It tracks the full chain of every transaction — original, parent, linked pair, applied advance, void.

**The problem: This excellent design exists ONLY for Spa. The main hotel guest folio (FolioDetail) uses a simpler, older design.**

---

## The Three Levels of Design Quality in Your System

```
LEVEL 3 (BEST) — SpaReservationFinancialLedger
──────────────────────────────────────────────────────────────────────────────
  ✓ Proper Direction field (C/D)
  ✓ ParentTransactionId — links chain of transactions
  ✓ LinkedTransactionId — pairs transfer OUT with transfer IN
  ✓ AppliedFromTransactionId — tracks advance applied at checkout
  ✓ RootTransactionId — always trace back to original posting
  ✓ IsVoided flag — proper void without deletion
  ✓ DocumentNo + ReferenceDocumentNo — full audit trail
  ✓ BaseAmount + ConversionRate — proper multi-currency

LEVEL 2 (GOOD FOUNDATION) — FolioDetail (new Profit Center API)
──────────────────────────────────────────────────────────────────────────────
  ✓ DRCR field exists
  ✓ TransferRefFolioDetailID links transfers
  ✗ No ParentTransactionId chain
  ✗ No IsVoided flag (voids probably just delete or reverse)
  ✗ No pre-calculated balance
  ✗ No category separation (Room/F&B/Tax)

LEVEL 1 (OLD, WORKING BUT LIMITED) — FolioChargers (old MVC system)
──────────────────────────────────────────────────────────────────────────────
  ✓ DRCR exists (implied by the query pattern)
  ✗ Balance computed live every time from all rows
  ✗ No transaction chain tracking
  ✗ Reports are SSRS — shows transaction list, not a ledger
```

---

## What "LedgerFolioNewBranchWise" Is — And Why It Is Not a Guest Ledger

The name `LedgerFolioNewBranchWise` tells us:
- `Ledger` — they called it ledger
- `Folio` — it is based on folio transactions
- `New` — it is a newer version of an older report
- `BranchWise` — it groups by branch (property)

**What it almost certainly shows:**

```
Property: Grand Ocean Hotel            Date: 12-Mar-2026
──────────────────────────────────────────────────────────
Room  Guest           Folio  Charges   Payments   Balance
101   Arjun Mendis      1     8,500    10,000      -1,500
201   Anoma Wickrama    1    11,700         0      11,700
305   Kamal Perera      1    13,500         0      13,500
──────────────────────────────────────────────────────────
TOTAL                        33,700    10,000      23,700
```

**This is an In-House List. Not a Guest Ledger.**

The difference:
```
In-House List (what you have):         Guest Ledger (what you need):
─────────────────────────────          ────────────────────────────
Shows per room/guest                   Shows hotel total per bucket
Shows charges and payments             Shows Opening → Movement → Closing
No reconciliation to GL                MUST reconcile to GL accounts
Can be run any time                    Generated once per night by audit
```

**Is showing it to users wrong?** No. An In-House List is useful. But it should not be called "Guest Ledger" — that misleads the accountant who expects a GL-reconciled document.

---

## Is the Current Concept Correct? — The Honest Answer

```
WHAT YOU HAVE                          IS IT CORRECT?
────────────────────────────────────   ─────────────────────────────────────────
Folio transaction list per guest       ✓ Correct as a FOLIO VIEW
  called "Guest Ledger"               ✗ Wrong name — causes confusion

Branch-wise folio totals               ✓ Correct as an IN-HOUSE LIST
  called "LedgerFolioNewBranchWise"   ✗ Wrong name — not a ledger

DRCR on FolioDetail                    ✓ Correct foundation
  but no running balance stored        ✗ Missing — should store CurrentBalance

Transfer linking exists                ✓ Good
  but no chain tracking               ✗ Missing ParentId/LinkedId pattern

Night audit saves a summary            ✓ Correct direction
  but missing bucket breakdown        ✗ No Transient / Advance / City split

No GL reconciliation check             ✗ Critical gap — night audit can complete
  at end of night audit                  even if Guest Ledger ≠ GL balance
```

---

## What Modern Systems Do — And What You Should Do

### Modern System Architecture (Opera, Mews, Protel, Apaleo):

```
TRANSACTION POSTED
        │
        ▼
┌───────────────────────────────────────────────────────────────────────┐
│  FINANCIAL LEDGER TABLE (one row per transaction)                      │
│  ─────────────────────────────────────────────────────────────────    │
│  Direction (D/C)                                                       │
│  Amount + BaseAmount                                                   │
│  TransactionType (RoomRevenue, FBRevenue, Tax, CashPayment, etc.)     │
│  LinkedTransactionId  (transfer pair)                                  │
│  ParentTransactionId  (original posting this reversal/void relates to) │
│  IsVoided                                                              │
│  DocumentNo                                                            │
└───────────────────────────────────────────────────────────────────────┘
        │                               │
        ▼                               ▼
┌───────────────────┐        ┌──────────────────────────┐
│  FOLIO BALANCE     │        │  NIGHTLY SNAPSHOT         │
│  (pre-calculated) │        │  (frozen history)         │
│                   │        │                           │
│  FolioHeaderId    │        │  FolioHeaderId            │
│  CurrentBalance   │        │  BusinessDate             │
│                   │        │  OpeningBalance           │
│  Updated on EVERY │        │  TodayChargesRoom         │
│  posting (live)   │        │  TodayChargesFB           │
│                   │        │  TodayChargesTax          │
│  Used by:         │        │  TodayPayments            │
│  - In-House List  │        │  ClosingBalance           │
│  - High Balance   │        │                           │
│  - Dashboard      │        │  Written ONCE per night   │
│                   │        │  Used by:                 │
└───────────────────┘        │  - Guest Ledger Report    │
                             │  - Audit proof            │
                             └──────────────────────────┘
                                         │
                                         ▼
                             ┌──────────────────────────┐
                             │  GUEST LEDGER SUMMARY     │
                             │  (property level)         │
                             │                           │
                             │  One row per property     │
                             │  per business date        │
                             │                           │
                             │  OpenTransient            │
                             │  OpenAdvanceDeposit       │
                             │  RoomRevenue              │
                             │  FBRevenue                │
                             │  TaxPosted                │
                             │  Payments                 │
                             │  CloseTransient           │
                             │  CloseAdvanceDeposit      │
                             │  IsBalanced               │
                             │                           │
                             │  SUM(ClosingBalance from  │
                             │  NightlySnapshot) must =  │
                             │  CloseTransient here      │
                             └──────────────────────────┘
```

---

## What You Should Build — Step by Step

### Step 1: Fix the Naming (Zero Code Change)
```
CURRENT NAME                    →  CORRECT NAME
────────────────────────────────────────────────────────
"Guest Ledger" report           →  "In-House Folio List" or "Guest Folio Report"
"LedgerFolioNewBranchWise"      →  "In-House Balance Summary (Property-wise)"
DayEnd_SummaryGuestLedger       →  Keep the name — this IS the ledger
```

### Step 2: Add CurrentBalance to FolioHeader (Small Change)
```sql
ALTER TABLE FolioHeaders ADD CurrentBalance DECIMAL(18,2) NOT NULL DEFAULT 0;
-- Updated by service layer on every posting:
-- Charge posted (D): CurrentBalance += Amount
-- Payment posted (C): CurrentBalance -= Amount
-- Void posted: reverse the above
```
This makes the In-House List fast — no recalculation needed.

### Step 3: Evolve FolioDetail Toward the SpaReservationFinancialLedger Pattern

Your `SpaReservationFinancialLedger` is already perfectly designed.
For the main Guest Ledger, the `FolioDetail` should eventually have:

```
WHAT FolioDetail HAS NOW              WHAT IT SHOULD HAVE
───────────────────────────────       ────────────────────────────────────────
DRCR (char)                     ✓     Direction (same thing, keep it)
ChargeAmount                    ✓     Amount + BaseAmount (multi-currency)
TransferRefFolioDetailID        ✓     LinkedTransactionId (same concept)
                                ✗     ParentTransactionId — missing
                                ✗     TransactionType — missing (Room/FB/Tax/Adv)
                                ✗     IsVoided flag — missing (voids need this)
                                ✗     RootTransactionId — missing
```

### Step 4: Add FolioNightlyBalance (Medium Change)
```sql
CREATE TABLE FolioNightlyBalance (
    FolioHeaderId       BIGINT NOT NULL,
    PropertyId          INT NOT NULL,
    BusinessDate        DATE NOT NULL,
    OpeningBalance      DECIMAL(18,2) NOT NULL DEFAULT 0,
    TodayChargesRoom    DECIMAL(18,2) NOT NULL DEFAULT 0,
    TodayChargesFB      DECIMAL(18,2) NOT NULL DEFAULT 0,
    TodayChargesTax     DECIMAL(18,2) NOT NULL DEFAULT 0,
    TodayChargesOther   DECIMAL(18,2) NOT NULL DEFAULT 0,
    TodayPaymentsCash   DECIMAL(18,2) NOT NULL DEFAULT 0,
    TodayPaymentsCard   DECIMAL(18,2) NOT NULL DEFAULT 0,
    TodayAdvanceApplied DECIMAL(18,2) NOT NULL DEFAULT 0,
    ClosingBalance      DECIMAL(18,2) NOT NULL DEFAULT 0,
    CONSTRAINT PK_FNB PRIMARY KEY (FolioHeaderId, BusinessDate)
);
-- Written by night audit for every active folio
-- Opening = yesterday's ClosingBalance (one lookup, not recalculation)
```

### Step 5: Add GL Reconciliation Check at Night Audit End
```sql
-- After writing FolioNightlyBalance for all folios:
-- Check: SUM(ClosingBalance WHERE BusinessDate = today AND IsInHouse = 1)
-- Must equal: GL "A/R In-House Guests" account balance
-- If NOT equal → block date roll → auditor must investigate
```

### Step 6: Rename and Rename the Reports
```
ADD THIS REPORT (new):
  "Guest Ledger Reconciliation Report" — from DayEndSummaryGuestLedger
  → Shows: Opening → Room Revenue + F&B + Tax + Payments → Closing
  → Shows: GL Reconciliation at bottom
  → Available only after night audit completes
  → Category: Night Audit (already correct in your SSRS categories)

KEEP THIS REPORT (rename):
  "In-House Folio Summary (Property-wise)" — from LedgerFolioNewBranchWise
  → Shows current guest balances grouped by property
  → Category: In House (already correct)

KEEP THIS REPORT (rename):
  "Guest Folio Detail" — the per-guest transaction list
  → Shows all charges and payments for one guest
  → Category: Print Copies (already correct)
```

---

## Summary: What You Have vs What to Call It vs What to Add

```
CURRENT                      CORRECT TERM          ACTION
────────────────────────────────────────────────────────────────────────
"Guest Ledger" report        Folio Report           Rename
  (folio transaction list)   (In-House Folio List)

LedgerFolioNewBranchWise     In-House Balance       Rename
                             Summary by Property

DayEnd_SummaryGuestLedger    ✓ Guest Ledger         Extend with buckets
  (night audit summary)      Reconciliation         + GL verification

FolioDetail.DRCR             ✓ Good                 Add TransactionType,
                                                    ParentId, IsVoided

No CurrentBalance            ✗ Missing              Add to FolioHeader
  in FolioHeader

No FolioNightlyBalance       ✗ Missing              Create table,
  snapshot table                                    write at night audit

No GL balance check          ✗ Missing              Add check before
  at night audit end                                date roll — BLOCK if fail

SpaReservationFinancialLedger ✓ Excellent design    Use this as the MODEL
  (Spa module only)                                 for FolioDetail evolution
```

---

## The One-Sentence Answer to Your Question

> **"Is this correct concept or not?"**

**The folio transaction list you call 'Guest Ledger' is correct as a folio view — but it is NOT a Guest Ledger. A Guest Ledger is a financial reconciliation document that proves your Accounts Receivable balance matches the General Ledger. You have the foundation to build it (DRCR in FolioDetail, DayEnd_SummaryGuestLedger_M_Save) — but the concept is currently misnamed and missing the GL reconciliation verification that makes it a true ledger.**

The good news: your `SpaReservationFinancialLedger` entity in the Spa module is exactly the right pattern. That design should guide how you evolve the main `FolioDetail` table.

---

*File: 17_Current_System_Honest_Review_And_What_To_Fix.md*
*Created: 2026-03-13*
*Project: Scienter Hotel ERP — Guest Ledger Module*
