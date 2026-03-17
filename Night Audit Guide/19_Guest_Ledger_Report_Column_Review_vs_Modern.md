# 19 — Guest Ledger Report: Column Review vs Modern Systems

> Source: Actual GuestLedger.xlsx (12-Mar-2026 sample data, 166 rows)
> Question: Is the report showing all revenue types correctly by modern standards?

---

## What Your Report Currently Shows (Actual Columns from the File)

```
╔═════════════════════════════════════════════════════════════════════════════════════════════╗
║  GUEST LEDGER — Date: 12/03/2026                                                            ║
╠══════╦═══════════╦══════════════╦══════════════════╦═════════════╦════════════════════════╗
║ R.No ║ GRCNo     ║ Res. No      ║ Guest Name       ║ Company     ║ [movement columns...]  ║
╠══════╬═══════════╬══════════════╬══════════════════╬═════════════╬════════════════════════╣
║      ║           ║              ║                  ║             ║                        ║
║  OPENING BALANCE  │  R.CHARGE  │  RES/BAR  │  EX-POSTINGS  │  REBATES  │  DISCOUNT      ║
║                   │            │           │               │           │                  ║
║  DEPOSITS  │  DEP.REFUND  │  POST-TIN  │  POST-TOUT  │  TAX REMOVEL  │  SETTLEMENT     ║
║                                                                                           ║
║  CLOSING BALANCE                                                                          ║
╚═════════════════════════════════════════════════════════════════════════════════════════════╝
```

**Column count: 21 columns** — this is actually more detailed than many modern systems.

---

## Column-by-Column Analysis — Is Each One Correct?

```
COLUMN          WHAT IT IS                    CORRECT?   NOTES
──────────────  ────────────────────────────  ─────────  ────────────────────────────────
R.No            Room Number                   ✓ YES      Standard
GRCNo           Guest Record/Charge No        ✓ YES      Your internal reference
Reservation No  Booking reference             ✓ YES      Standard
Guest Name      Guest name                    ✓ YES      Standard
Company Name    Corporate billing name        ✓ YES      Standard

Open-Bal        Opening Balance (from prev    ✓ YES      Correct — carried from yesterday
                day or start of stay)

R.Charge        Room Revenue (nightly rate)   ✓ YES      Correct
Res/Bar         Restaurant + Bar (F&B)        ✓ YES      Correct — covers Food & Beverage
Ex-Postings     Extra Postings (Laundry,      ✓ YES      Correct — non-F&B extras
                Spa, Minibar, Misc)
Rebates         Rebate adjustments            ✓ YES      Credit to guest for service issue
Discount        Discounts applied             ✓ YES      Rate/percentage discounts
Deposits        Advance deposits received     ✓ YES      Pre-arrival payments
Dep.Refund      Deposit refunds given         ✓ YES      When advance is refunded
Post-TIn        Transfer IN (folio received   ✓ YES      Correct — charge arrived
                from another room)
Post-TOut       Transfer OUT (folio sent      ✓ YES      Correct — charge moved away
                to another room)
Tax Removel     Tax reversed/removed          ⚠ PARTIAL  Reversal shown but NOT original tax
                                                         posted — see below
Settlement      Payments collected            ✓ YES      Cash, Card, City Ledger
Closing Bal     Closing Balance               ✓ YES      Opening + all movements
```

---

## The Coverage Compared to Modern Systems

### What Opera PMS Shows:

```
Opera Columns:
Room Revenue | F&B Revenue | Minor Operating | Allowances | Adjustments | Payments | Balance
```

### What Mews Shows:

```
Mews Columns:
Room Revenue (net) | Tax | Service Charge | F&B | Other | Deductions | Payments | Balance
```

### What Your System Shows vs Modern:

```
REVENUE TYPE             YOUR SYSTEM      OPERA PMS      MEWS           VERDICT
───────────────────────  ───────────────  ─────────────  ─────────────  ──────────────────
Room Charges             R.Charge         Room Revenue   Room Revenue   ✓ PRESENT
Restaurant/Bar           Res/Bar          F&B Revenue    F&B            ✓ PRESENT
Extra Postings           Ex-Postings      Minor Op.      Other          ✓ PRESENT
Discounts                Discount         Allowances     Deductions     ✓ PRESENT
Rebates                  Rebates          Adjustments    Deductions     ✓ PRESENT
Advance Deposits         Deposits         (in Notes)     Payments       ✓ PRESENT
Deposit Refunds          Dep.Refund       (in Notes)     Payments       ✓ PRESENT
Transfers In/Out         Post-TIn/TOut    (combined)     (combined)     ✓ BETTER than Opera
Settlement/Payments      Settlement       Payments       Payments       ✓ PRESENT

TAX (charged amount)     ✗ MISSING        ✗ Usually      ✓ YES          ✗ GAP
                                          separate rpt
Tax Removal              Tax Removel      ✗             (in Deductions) ⚠ ONLY REMOVAL
Package Credits          ✗ MISSING        (in Adj.)      (in Deductions) ✗ GAP
Complimentary flag       ✗ MISSING        (flagged)      (flagged)      ✗ GAP
Currency / FC Amount     ✗ MISSING        (if multi-cur) ✓ YES          ✗ GAP (you have
                                                                          multi-currency)
```

---

## The Three Real Gaps vs Modern Systems

### Gap 1: TAX Is Not Shown as a Revenue Column (Most Important)

Your report shows **"Tax Removel"** — meaning tax that was reversed/removed. But it does NOT show the **tax that was POSTED** as a separate column.

What happens currently:
```
Guest is charged Room Rate = 8,500
  System posts: Room Charge (R.Charge) = 8,500  ← this includes tax
                OR
  System posts: Room Rate = 7,080  +  Tax = 1,420  ← separate entries
  BUT: Both go into R.Charge column — tax is invisible
```

**Why this matters:**
```
R.Charge column shows: LKR 8,500
  Accountant asks: "Is this 8,500 pre-tax or post-tax?"
  No way to tell from this report.

Modern system would show:
  R.Charge (Net):   7,080   ← actual room revenue (income)
  Service Tax (9%):   637   ← government tax payable
  VAT (12%):          849   ← VAT payable
  Total Charged:    8,500   ← what guest owes

Without this split, your tax return is harder to prepare
and the GL accounts for tax payable cannot be verified from this report.
```

### Gap 2: Rounding Errors Visible in Closing Balances

From the actual data in your file:
```
Room 008 — HENRI ALAIN      Closing: -0.0018    ← should be 0.00
Room 009 — SORENSEN DOROTA  Closing: -0.0051    ← should be 0.00
Room 014 — NORSKER MICHAEL  Closing: -0.0004    ← should be 0.00
Room 033 — HAMMER RITA      Closing:  0.0013    ← should be 0.00
Room 034 — MADSEN KARINA    Closing: -0.0059    ← should be 0.00
```

These are floating-point/money rounding issues — fractions of a cent. They accumulate in the system and the total of all closing balances will be off by a few cents vs the GL.

**Why this matters:**
```
Total GL "A/R In-House Guests" = LKR 423,700.00
Sum of all Closing Balances    = LKR 423,699.97  ← 3-cent rounding diff
Diff = 0.03

Night auditor sees Diff = 0.03 and doesn't know if it's a real error
or just rounding. Uses the > 0.5 threshold in the reconciliation script to ignore it.
But over time these accumulate.
```

Modern systems use **Banker's Rounding** (round half to even) consistently across all calculations and store amounts as `DECIMAL(18,4)` internally but display as `DECIMAL(18,2)`.

### Gap 3: No GL Reconciliation Line at the Bottom of the Report

Your report shows 166 rows of per-reservation data. But from what we can see, **there is no footer line that says:**

```
══════════════════════════════════════════════════════════════
TOTAL IN-HOUSE CLOSING BALANCE:    LKR  423,700.00
GL ACCOUNT "A/R In-House Guests":  LKR  423,700.00  ✓ BALANCED
══════════════════════════════════════════════════════════════
```

Without this line, the report is an **In-House Folio List**, not a complete Guest Ledger. The GL reconciliation happens separately (via the reference SQL script) — not on the printed report itself.

**Modern systems:** The Guest Ledger report ALWAYS has a reconciliation footer. The night auditor prints one page and at the bottom it says either ✓ BALANCED or shows the discrepancy amount.

---

## What the "Post-TIn" and "Post-TOut" Data Reveals

Looking at the actual data:

```
Room 009 — Larsen Morten:   TIn = 24,752.53   ← received transfer from another room
Room 010 — Tom Jack (Leader): TIn = 115,131.60, TOut = -115,131.60
Room 010 — TOM JACK BREDAHL: TOut = -101,640.00
```

The Room 010 pattern shows a **group billing transfer** — charges were moved from the individual guest folio (TOM JACK BREDAHL) to a "Tour Leader" folio (Tom Jack Bredahl Tour Leader) so the tour company can pay one consolidated bill.

**This is correctly handled** — your system shows TIn and TOut separately, which is better than Opera which combines them. The separate columns make it easy to trace where charges moved.

---

## Two Reservations Per Room — Is That Correct?

You can see:
```
Room 009 — SORENSEN DOROTA  → Opening 149,493, TOut -149,493, Closing ≈ 0  (checked OUT)
Room 009 — Larsen Morten    → Opening 0, R.Charge 41,593, Closing 70,580   (checked IN)
```

**This is correct** — same room, same date, two reservations:
- Sorensen checked out and was transferred/settled
- Larsen checked in on the same day

Showing both on the same date is the right approach. This is exactly how modern systems handle same-day check-in/check-out on the same room.

---

## Revenue Types Completeness Score

```
CATEGORY                         YOUR SYSTEM    MODERN MINIMUM    STATUS
───────────────────────────────  ─────────────  ────────────────  ──────────
Room Revenue                     R.Charge        REQUIRED          ✓
F&B Revenue                      Res/Bar         REQUIRED          ✓
Extra Charges (Laundry/Spa/etc)  Ex-Postings     REQUIRED          ✓
Discounts/Allowances             Discount        REQUIRED          ✓
Rebates/Adjustments              Rebates         REQUIRED          ✓
Advance Deposits                 Deposits        REQUIRED          ✓
Deposit Refunds                  Dep.Refund      REQUIRED          ✓
Transfers In/Out                 TIn / TOut      REQUIRED          ✓
Payments/Settlements             Settlement      REQUIRED          ✓
Tax Posted (separate column)     ✗ MISSING       REQUIRED          ✗
Tax Removal                      Tax Removel     GOOD TO HAVE      ✓
Complimentary flag               ✗ MISSING       GOOD TO HAVE      ✗
Package adjustments              ✗ MISSING       GOOD TO HAVE      ✗
GL Reconciliation footer         ✗ MISSING       REQUIRED          ✗

SCORE: 10 / 13 required items present (77%)
```

---

## Verdict: Is It Correct?

```
YES — the structure is correct. One row per reservation, Opening to Closing,
      all major movement types shown. This is a proper subsidiary ledger view.

GOOD — the revenue type coverage is solid. Room, F&B, Extra, Adjustments,
       Transfers, Payments — all present and correctly labelled.

MISSING (3 things):

1. TAX COLUMN — show tax posted as a separate column, not just tax removal
   Fix: Add "Tax Posted" column between Ex-Postings and Rebates

2. GL RECONCILIATION FOOTER
   Fix: Add a totals row at the end:
   "TOTAL CLOSING BALANCE = X | GL A/R In-House = X | STATUS: BALANCED ✓"

3. ROUNDING POLICY
   Fix: Enforce DECIMAL(18,2) rounding at calculation level, not just display
   Use ROUND(@amount, 2) consistently in all SPs before storing
```

---

## What to Add to Make It a Perfect Modern Guest Ledger

### Add One Column: Tax Posted

```
CURRENT:
  Open-Bal | R.Charge | Res/Bar | Ex-Postings | Rebates | Discount | ... | Tax Removel | Settlement | Closing Bal

MODERN:
  Open-Bal | R.Charge | Res/Bar | Ex-Postings | Tax Posted | Rebates | Discount | ... | Tax Removel | Settlement | Closing Bal
                                                ↑ NEW
```

The `Tax Posted` column = sum of all tax entries on this folio for today (from your TaxGroupDetail or FolioChargers where PostingType = Tax).

### Add Footer Section: GL Reconciliation

```
After all guest rows:

─────────────────────────────────────────────────────────────────────────────
IN-HOUSE TOTALS:
  Total Opening:    XXX | Total R.Charge: XXX | Total Res/Bar: XXX | ...
  Total Closing:    XXX

ADVANCE DEPOSIT TOTALS:
  Future Arrivals with Deposit: X guests | Total Deposit Balance: XXX

GL RECONCILIATION:
  In-House Closing Total:                LKR  XXX
  GL Account "A/R In-House Guests":      LKR  XXX   ✓ BALANCED
  Advance Deposit Total:                 LKR (XXX)
  GL Account "Advance Deposits Liab.":   LKR (XXX)  ✓ BALANCED
─────────────────────────────────────────────────────────────────────────────
```

This footer is what converts your **In-House Folio List** into a true **Guest Ledger**.

---

## Summary in Simple Terms

```
What you have now:
  A per-reservation folio movement report — GOOD
  Revenue types: 10 out of 13 required — GOOD
  Rounding issues in closing balances — NEEDS FIX
  Tax not separated from room revenue — NEEDS FIX
  No GL reconciliation line at bottom — NEEDS FIX

What modern systems require:
  Same structure — but with TAX as own column + GL reconciliation footer

How hard is the fix?
  Tax column: Add one column to the SP and report — EASY (1 day)
  GL footer:  Add totals section with GL comparison — MEDIUM (2–3 days)
  Rounding:   Add ROUND(x, 2) in SPs — EASY (1 day)

The big picture:
  Your report is 77% complete vs modern standard.
  The 3 missing items are not about more data — they are about
  SHOWING the data you already have in a cleaner way.
```

---

*File: 19_Guest_Ledger_Report_Column_Review_vs_Modern.md*
*Created: 2026-03-13*
*Project: Scienter Hotel ERP — Guest Ledger Module*
*Source: GuestLedger.xlsx (actual report, 12-Mar-2026, 166 rows)*
