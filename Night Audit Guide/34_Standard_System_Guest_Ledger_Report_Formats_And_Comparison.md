# 34 — How a Standard System Shows the Guest Ledger: Report Formats and Comparison

> Same data as File 33.
> This file shows how OPERA, Protel, Agilysys, and similar standard hotel PMS systems
> present the Guest Ledger — the report structure, the layout, the sections, and what
> each section means to the person reading it.
> Then: how our current system compares and what is missing.

---

## What "Showing a Report" Means in Standard Systems

A standard PMS does not show one "Guest Ledger Report."
It shows a **Night Audit Pack** — a set of related reports that together tell the complete story
of one business date. Every report in the pack is linked by the same data.

**The Night Audit Pack for March 15 contains:**

| Report | Who reads it | What it answers |
|---|---|---|
| 1. Guest Ledger Trial Balance | Front Office Manager | What is every guest's balance today? |
| 2. Revenue Journal | Revenue Manager / Accountant | What revenue was earned today by category? |
| 3. Payment Journal | Cashier / Accountant | What money was actually collected today? |
| 4. Guest Ledger Movement Summary | General Manager / Controller | How did the total Guest Ledger balance move? |
| 5. City Ledger Transfer Journal | Accounts Receivable | Which guests transferred to City Ledger today? |
| 6. Advance Deposit Journal | Accounts | Which deposits were received or applied today? |
| 7. GL Journal | Accountant / Controller | What journal entries went to the General Ledger? |
| 8. Statistics Report | GM / Revenue Manager | Occupancy, RevPAR, ADR for tonight |

Each report is produced automatically at night audit close. The Front Office team prints or views the full pack. The accountant reconciles against GL using Report 7.

---

## Report 1: Guest Ledger Trial Balance

This is the main report. It shows every in-house guest's position for the selected date.

**Standard format (OPERA / Protel style):**

```
================================================================================
                          SCIENTER GRAND HOTEL
                      GUEST LEDGER TRIAL BALANCE
                        Business Date: 15-Mar-2026
                  Night Audit Completed: 16-Mar-2026  00:47
                         Printed by: Night Audit System
================================================================================

Room  Res.No    Guest Name              Arr.    Dep.    Opening   Charges  Credits  Closing
--------------------------------------------------------------------------------
TRANSIENT GUESTS
--------------------------------------------------------------------------------
 101  RES100234 Smith, John             13-Mar  17-Mar   41,492   36,973    2,996   75,469
 205  RES100301 Chen, Wei               12-Mar  16-Mar   72,600   25,300   50,000   47,900
 302  RES100412 Hassan, Ahmed (USD)     13-Mar  16-Mar  101,430   58,822        0  160,252
 401  RES100523 Kim, Sarah              13-Mar  17-Mar   32,580   25,300        0   57,880
 205  RES100601 Patel, Rajiv            15-Mar  18-Mar  -87,000   78,430        0   -8,570
                                                        ---------  -------  -------  --------
                           TRANSIENT SUBTOTAL           161,102  224,825   52,996  332,931

--------------------------------------------------------------------------------
GOVERNMENT / CORPORATE (TAX EXEMPT)
--------------------------------------------------------------------------------
 501  RES100789 Ministry of Tourism     14-Mar  16-Mar   44,275   49,550   16,825   77,000
                                                        ---------  -------  -------  --------
                  CORPORATE SUBTOTAL                     44,275   49,550   16,825   77,000

--------------------------------------------------------------------------------
GROUP
--------------------------------------------------------------------------------
 100  GRP001    Perera Group (Master)   14-Mar  18-Mar  158,760   70,840   50,000  179,600
 101  GRP001-1  Perera, Kumari (Indiv)  14-Mar  18-Mar        0    2,450        0    2,450
 102  GRP001-2  Perera, Rohan (Indiv)   14-Mar  18-Mar        0    5,987        0    5,987
 103  GRP001-3  Jayawardena, P. (Indiv) 14-Mar  18-Mar        0    8,100        0    8,100
 104  GRP001-4  Wickramasinghe (Indiv)  14-Mar  18-Mar        0    3,200        0    3,200
                                                        ---------  -------  -------  --------
                            GROUP SUBTOTAL               158,760   90,577   50,000  199,337

--------------------------------------------------------------------------------
CHECKED OUT (Paid In Full)
--------------------------------------------------------------------------------
 301  RES100444 Al-Farsi, Mohammed      10-Mar  15-Mar   48,600        0   48,600        0
                                                        ---------  -------  -------  --------
               CHECKED OUT SUBTOTAL                      48,600        0   48,600        0

================================================================================
                 GRAND TOTAL                            412,737  365,952  168,421  609,268
================================================================================

  Opening Balance (from 14-Mar close):     LKR    412,737.00
  Total Charges Today (Debits):            LKR    365,952.00
  Total Credits Today:                     LKR    168,421.00
  Closing Balance (end of 15-Mar):         LKR    609,268.00

  GL Control Account 1200 Balance:         LKR    609,268.00    ✓ BALANCED
================================================================================
```

**What standard systems do that our system does not:**

1. **Segment grouping** — Transient / Corporate / Group / Checked-Out are shown in separate sections. Our system puts everything in one flat list.

2. **GL reconciliation line at the bottom** — the report explicitly shows the GL control account balance and confirms it matches. An auditor signs this. Our system has no such confirmation line.

3. **Reservation number shown** — every row shows the reservation number. Auditors can trace any balance back to its source reservation. Our system shows Room and Name but not always a printable reservation reference.

4. **Currency indicator** — Hassan, Ahmed shows `(USD)` next to the name. The report body shows LKR amounts, but the footnote (shown later) shows the FC breakdown. Our system mixes FC and LKR display.

5. **Checked-out rows included** — guests who paid and left today still show in the report with zero closing balance. This is proof that the checkout was processed correctly. Our system only shows in-house guests.

---

## Report 2: Revenue Journal (What Was Earned Tonight)

Standard systems separate what was CHARGED to guests from what was EARNED in GL terms.

```
================================================================================
                          SCIENTER GRAND HOTEL
                           REVENUE JOURNAL
                        Business Date: 15-Mar-2026
================================================================================

DEPARTMENT: ROOMS
-----------------------------------------------------------------------
Revenue Code  Description                Rooms    Amount (LKR)  GL Acct
-----------------------------------------------------------------------
RMREV         Room Revenue               9 rooms   190,000.00   4100
RMSC          Service Charge — Rooms                19,000.00   4200
RMVAT         VAT 15% — Rooms                       31,350.00   2300 (Payable)
              ROOMS SUBTOTAL                        240,350.00

DEPARTMENT: FOOD & BEVERAGE
-----------------------------------------------------------------------
FBFOOD        F&B — Food Revenue                    38,250.00   4300
FBBEV         F&B — Beverage Revenue                 6,800.00   4310
FBSC          Service Charge — F&B                   4,505.00   4200
FBVAT         VAT 15% — F&B                          6,682.00   2300 (Payable)
              F&B SUBTOTAL                           56,237.00

DEPARTMENT: SPA
-----------------------------------------------------------------------
SPAREV        Spa Revenue                            5,000.00   4400
SPASC         Service Charge — Spa                     500.00   4200
SPAVAT        VAT 15% — Spa                            825.00   2300 (Payable)
              SPA SUBTOTAL                            6,325.00

DEPARTMENT: MINIBAR
-----------------------------------------------------------------------
MBREV         Minibar Revenue                        1,400.00   4500
MBSC          Service Charge                           140.00   4200
MBVAT         VAT                                      231.00   2300 (Payable)
              MINIBAR SUBTOTAL                        1,771.00

ADJUSTMENTS
-----------------------------------------------------------------------
REBATE        Rebates                               -2,000.00   4100 (contra)
TAXRMV        Tax Removal (Exempt Guests)          -11,550.00   2300 (reversal)
              ADJUSTMENTS SUBTOTAL                 -13,550.00

================================================================================
              TOTAL REVENUE (NET of adjustments)    291,133.00
              TOTAL TAX COLLECTED (NET)              27,538.00
              TOTAL SERVICE CHARGE                   24,145.00
================================================================================
```

**What standard systems do that our system does not:**

1. **GL account number shown on every line** — an accountant can tick this report against the GL journal. Our system generates revenue numbers but does not show the GL codes on the report.

2. **Department breakdown** — Rooms / F&B / Spa / Minibar are shown separately. Our system shows RoomRev + FnB + ExtraRev but does not break ExtraRev into sub-departments.

3. **Tax shown separately from Revenue** — the accountant needs to know: what is revenue (goes to P&L) and what is VAT payable (goes to liability). Our system mixes these in the revenue total.

4. **Rebates shown as contra-revenue** — a rebate reduces Room Revenue in the revenue journal. It is not a separate expense. Our system shows Rebates as a movement column but doesn't attribute it back to the revenue line it reduced.

---

## Report 3: Payment Journal (What Money Was Collected)

```
================================================================================
                          SCIENTER GRAND HOTEL
                            PAYMENT JOURNAL
                        Business Date: 15-Mar-2026
================================================================================

Time     Room  Guest Name         Payment Type        Amount (LKR)  GL Acct
-----------------------------------------------------------------------
16:00    205   Chen, Wei          Cash                  50,000.00   1100
23:47    301   Al-Farsi, Mohammed Visa Credit Card      48,600.00   1500
------------------ END OF PAYMENT TRANSACTIONS ---------------
                                                      -----------
         TOTAL PAYMENTS COLLECTED TODAY                98,600.00

PAYMENT SUMMARY BY TYPE:
  Cash:                   50,000.00    (GL 1100)
  Credit Card — Visa:     48,600.00    (GL 1500)
  Credit Card — Master:        0.00    (GL 1510)
  City Ledger Transfer:        0.00    (GL 1300)
  Advance Deposit Applied: 87,000.00   (GL 2100 → 1200)
  -------------------------------------------------------
  TOTAL CREDITS TO GUEST LEDGER:      185,600.00

Note: Advance Deposit Applied (87,000) is a ledger transfer, not a cash receipt.
      Cash and card receipts = 98,600.00. Advance = 87,000.00. Total = 185,600.00.
================================================================================
```

**Why this report matters:**

The Payment Journal is what the cashier reconciles against the cash drawer and credit card terminal totals at the end of the day. If the terminal shows Visa sales of 48,600 and this report shows 48,600 — the cashier's shift balances.

Our system shows settlements in the Guest Ledger movement columns but does not produce a cashier-level payment journal separately. There is no clear separation between "cash collected" vs "advance deposit applied" — both appear as credits.

---

## Report 4: Guest Ledger Movement Summary

This is the one-page roll-up that the General Manager signs off on.

```
================================================================================
                          SCIENTER GRAND HOTEL
                  GUEST LEDGER MOVEMENT SUMMARY
                        Business Date: 15-Mar-2026
================================================================================

                              LKR
----------------------------------------------
  OPENING BALANCE (14-Mar close)     412,737.00

  ADD: CHARGES POSTED TODAY
    Room Revenue                     190,000.00
    Food & Beverage Revenue           47,835.00
    Spa Revenue                        5,000.00
    Minibar Revenue                    1,400.00
    Service Charge                    24,145.00
    VAT                               34,357.00
                                    ----------
    Total Charges                    302,737.00

  LESS: ADJUSTMENTS
    Rebates                           -2,000.00
    Tax Removal (Exemptions)         -11,550.00
                                    ----------
    Net Adjustments                  -13,550.00

  LESS: CREDITS
    Cash Received                    -50,000.00
    Credit Card Received             -48,600.00
    Advance Deposit Applied          -87,000.00
                                    ----------
    Total Credits                   -185,600.00

----------------------------------------------
  CLOSING BALANCE (15-Mar)           516,324.00

----------------------------------------------
  RECONCILIATION:
  GL Account 1200 Balance:           516,324.00   ✓
  Sum of Open Folios:                516,324.00   ✓
  DIFFERENCE:                              0.00   BALANCED
----------------------------------------------

Authorised by: ___________________________  Date: ___________
Night Audit Manager
================================================================================
```

**The key difference from our current system:**

Our DayEndSummaryGuestLedger table has most of these columns. But the report generated from it does not show the GL reconciliation line. The accountant has to manually compare the GL and the summary. In a standard system, the reconciliation is done automatically and shown on this report — it either says BALANCED or shows the difference amount and the break must be explained before the books are closed.

The signature line is also significant. A standard Night Audit Movement Summary requires a human sign-off. This is a control point. Our system has no formal sign-off mechanism.

---

## Report 5: City Ledger Transfer Journal

```
================================================================================
                          SCIENTER GRAND HOTEL
                   CITY LEDGER TRANSFER JOURNAL
                        Business Date: 15-Mar-2026
================================================================================

No transfers to City Ledger on 15-Mar-2026.

Note: Ministry of Tourism balance remains in Guest Ledger.
      Expected transfer at checkout (scheduled 16-Mar).

--------------------------------------------------------------------------------
PENDING CITY LEDGER (guests with company billing, still in-house):
  Room 501  Ministry of Tourism        Balance:  77,000.00   Acct: MOT-GOV-001
--------------------------------------------------------------------------------
================================================================================
```

If a guest had checked out and transferred to City Ledger today:

```
Room  Guest              Company              Invoice#   Amount    GL Account
501   Ministry Tourism   Ministry of Tourism  INV-10234  77,000   1300 (City Ledger AR)

  Total transferred to City Ledger today:     77,000.00
  GL Journal:
    DR  1300  City Ledger AR       77,000.00
    CR  1200  Guest Ledger                    77,000.00
```

Our system has a `CityLedgerLog` table and the City Ledger transfer process. But there is no standard report that shows "what transferred today vs what is pending." The status of company-billed guests is not visible until someone runs a separate query.

---

## Report 6: The Guest Folio (Guest-Facing Document)

When a guest checks out, they receive the Folio. This is a legal document in most countries.

**Standard folio format (OPERA style):**

```
================================================================================
                          SCIENTER GRAND HOTEL
                              123 Galle Road, Colombo 03
                                  Tel: +94 11 234 5678
                              VAT Registration: VAT123456789
================================================================================
                                    FOLIO
================================================================================
Guest:    Mr. John Smith                     Room:     101
Address:  15 Baker Street, London            Check-in: 13-Mar-2026
          United Kingdom                     Check-out: 17-Mar-2026
Res. No:  RES100234                          Folio No: FOL-2026-00847
================================================================================
Date        Description                      Charges     Credits     Balance
--------------------------------------------------------------------------------
13-Mar-26   Room Charge — Deluxe             15,000.00               15,000.00
13-Mar-26   Service Charge 10%               1,500.00                16,500.00
13-Mar-26   VAT 15%                          2,475.00                18,975.00
14-Mar-26   Lunch — Colombo Restaurant       2,800.00                21,775.00
14-Mar-26   Service Charge 10%                 280.00                22,055.00
14-Mar-26   VAT 15%                            462.00                22,517.00
14-Mar-26   Room Charge — Deluxe             15,000.00               37,517.00
14-Mar-26   Service Charge 10%               1,500.00                39,017.00
14-Mar-26   VAT 15%                          2,475.00                41,492.00
15-Mar-26   Spa Treatment                    5,000.00                46,492.00
15-Mar-26   Service Charge 10%                 500.00                46,992.00
15-Mar-26   VAT 15%                            825.00                47,817.00
15-Mar-26   Rebate — F&B Dispute (Approved)              -2,000.00   45,817.00
15-Mar-26   Room Charge — Suite Upgrade      25,000.00               70,817.00
15-Mar-26   Service Charge 10%               2,500.00                73,317.00
15-Mar-26   VAT 15%                          4,125.00                77,442.00
16-Mar-26   Minibar                            420.00                77,862.00
16-Mar-26   Service Charge 10%                  42.00                77,904.00
16-Mar-26   VAT 15%                             69.30                77,973.30
17-Mar-26   Room Charge — Suite              25,000.00               102,973.30
17-Mar-26   Service Charge 10%               2,500.00               105,473.30
17-Mar-26   VAT 15%                          4,125.00               109,598.30
17-Mar-26   Visa Payment — Checkout                    -109,598.30        0.00
--------------------------------------------------------------------------------
                                    BALANCE DUE:          LKR         0.00
================================================================================
REVENUE SUMMARY:
  Accommodation:                    80,000.00
  Food & Beverage:                   2,800.00
  Spa:                               5,000.00
  Minibar:                             420.00
  Service Charge:                    8,322.00
  VAT:                              14,056.30
  Rebates:                          -2,000.00
  TOTAL CHARGED:                   108,598.30
  LESS: Payments:                 -109,598.30
  BALANCE:                               0.00

This document is your VAT receipt.
VAT Number: VAT123456789
================================================================================
```

**What standard systems do that our system does not:**

1. **Revenue summary at the bottom of every folio** — the guest sees a clean breakdown: accommodation, F&B, spa, SC, VAT. Not a raw list of every line. Our system produces a folio but the summary breakdown at the bottom is not always generated.

2. **Explicit "This document is your VAT receipt"** — required by tax law in most jurisdictions. The folio IS the VAT receipt for corporate guests who need to claim back VAT. Our system does not have this statement.

3. **Running balance column** — every line shows the balance after that transaction. The guest can follow the arithmetic. Our system's folio shows charges and credits but the running balance column is not always present.

4. **Rebate shows with the word "Approved"** and the reason — not just a negative number. The guest can see why the credit appeared.

---

## Report 7: GL Journal Report (Accountant's Copy)

```
================================================================================
                          SCIENTER GRAND HOTEL
                    GENERAL LEDGER JOURNAL — NIGHT AUDIT
                        Business Date: 15-Mar-2026
================================================================================

Journal Type: Night Audit Auto-Post
Period: March 2026
Journal Ref: JNL-20260315-NA

DEBIT ENTRIES:
Acct    Account Name               Description              Amount (LKR)
1200    Guest Ledger — Transient   Room Revenue Posted       190,000.00
1200    Guest Ledger — Transient   F&B Revenue Posted         47,835.00
1200    Guest Ledger — Transient   Spa Revenue Posted          6,325.00
1200    Guest Ledger — Transient   Minibar Revenue Posted      1,771.00
1100    Cash                       Cash Received — Chen Wei   50,000.00
1500    Credit Card Receivable     Visa — Al-Farsi            48,600.00
2100    Advance Deposits           Patel Advance Applied      87,000.00
2300    VAT Payable                Tax Reversal — Exempt      11,550.00
                                                           -----------
                    TOTAL DEBITS                           443,081.00

CREDIT ENTRIES:
Acct    Account Name               Description              Amount (LKR)
4100    Room Revenue               Rooms Posted             -190,000.00
4200    Service Charge Revenue     SC on All Charges         -24,145.00
4300    F&B Revenue                F&B Posted                -47,835.00
4400    Spa Revenue                Spa Posted                 -5,000.00
4500    Minibar Revenue            Minibar Posted             -1,400.00
2300    VAT Payable                VAT on All Charges         -34,357.00
4100    Room Revenue               Rebate Contra              +2,000.00
1200    Guest Ledger — Transient   Cash Payment Received     -50,000.00
1200    Guest Ledger — Transient   Credit Card Payment       -48,600.00
1200    Guest Ledger — Transient   Advance Applied           -87,000.00
1200    Guest Ledger — Transient   VAT Exemption Credit      -11,550.00
                                                           -----------
                    TOTAL CREDITS                          443,081.00

================================================================================
   JOURNAL BALANCES:    ✓  Debits = Credits = 443,081.00
================================================================================
```

**What standard systems do that our system does not:**

1. **One journal per night audit, referenced** — `JNL-20260315-NA` is the journal reference. An accountant can pull this journal by reference number from the GL system. Our system has GL posting steps in the Night Audit but no named journal reference.

2. **Total Debits = Total Credits shown explicitly** — the journal proves it is balanced before it posts. If it does not balance, it cannot post. Our system does not have this pre-check visible to the accountant.

3. **Rebate shown as contra-revenue** (positive credit entry to reduce Account 4100) — not as a separate expense. In our system, rebates appear as a movement column but the GL attribution to the correct revenue account is not guaranteed.

---

## Report 8: Statistics Report (GM's Morning Pack)

```
================================================================================
                          SCIENTER GRAND HOTEL
                     DAILY STATISTICS — 15-Mar-2026
================================================================================

OCCUPANCY
  Total Rooms Available:           85
  Rooms Occupied:                  41   (incl. group: 5 rooms)
  Rooms Out of Order:               2
  Complimentary Rooms:              1
  House Use:                        1
  Occupancy %:                  48.2%   (41 of 85)

RATE STATISTICS
  Average Daily Rate (ADR):    LKR  4,633.00   (Room Revenue / Occupied Rooms)
  RevPAR:                      LKR  2,233.00   (Room Revenue / Available Rooms)
  Total Room Revenue:          LKR 190,000.00

REVENUE BREAKDOWN
  Room Revenue:                190,000.00
  F&B Revenue:                  47,835.00
  Spa Revenue:                   5,000.00
  Minibar:                       1,400.00
  Total Revenue (excl. tax):   244,235.00

GUEST LEDGER POSITION
  Opening Balance:             412,737.00
  Closing Balance:             609,268.00
  Net Movement:               +196,531.00

YEAR TO DATE (1-Jan to 15-Mar)
  Total Room Revenue:       14,250,000.00
  Total Occupancy:              61.3%
  ADR:                      LKR  4,280.00
================================================================================
```

This report is what the GM reads at 7am. It is not available from our current system in this format. The statistics table (`DayEndSummary`) has the data but there is no single consolidated morning report.

---

## The Critical Difference: Standard System vs Our System

### What a Standard System Does Well

**One number, many views.** The same underlying transaction data powers all 8 reports in the pack. The Revenue Journal, the Payment Journal, the Movement Summary, and the GL Journal all derive from the same posted transactions. They cross-reference each other. An accountant can reconcile in minutes.

**Every report reconciles.** The Trial Balance footer ties to GL. The Revenue Journal ties to GL Journal. The Payment Journal ties to cashier drawers. Nothing requires manual comparison — the reconciliation is built into the report.

**Category drives everything.** Because every transaction has a category (room revenue, F&B, rebate, tax, payment), every report can slice the data correctly. The Revenue Journal knows what goes to Account 4100 vs 4300 because the category is on the transaction row.

**Audit trail is the report.** When an auditor wants to verify March 15 revenue, they print Report 2 (Revenue Journal) and Report 7 (GL Journal) side by side. They match. No manual reconciliation needed.

### What Our System Has

- The data: `DayEndSummaryGuestLedger` has opening/closing balance and movement columns ✓
- The transactions: `ExtraPostingDetails` and `FolioDetails` have every charge ✓
- DRCR column: exists on both tables ✓
- Tax data: `ExtraPostingDetailWiseTaxes` exists ✓

### What Our System Is Missing to Produce Standard Reports

| Gap | What is needed |
|---|---|
| No ChargeCodeCategory / RevenueType populated | Cannot split Revenue Journal by department |
| No GL account on each transaction | Cannot produce GL Journal report automatically |
| No reconciliation check in Night Audit | GL and GL Journal can diverge silently |
| No payment type breakdown | Cannot produce Payment Journal (cash vs card vs advance) |
| No formal journal reference | Cannot trace night audit to GL by reference |
| No folio revenue summary section | Folio shows all lines but no summary block at bottom |
| No ADR / RevPAR calculation | Statistics report incomplete |
| No report sign-off workflow | No formal sign-off or approval before books close |
| Checked-out guests not shown in trial balance | Cannot confirm all checkouts processed correctly |

### The Smallest Change That Unlocks the Most Reports

**Populate `ChargeCodes.RevenueType` for every charge code.**

This one action — assigning a category code to every existing charge code — enables:
- Revenue Journal (split by department)
- Correct DayEndSummaryGuestLedger columns (RoomRev vs FnB vs ExtraRev correctly filled)
- GL Journal with correct account mapping per transaction type
- Movement Summary that breaks down rebates and tax removals properly

Without this, even if the underlying amounts are correct, the system cannot split them into the right buckets for any of the standard reports.

---

*File: 34_Standard_System_Guest_Ledger_Report_Formats_And_Comparison.md*
*Created: 2026-03-16*
*Project: Scienter Hotel ERP — Reporting Standards*
*Scope: Night Audit report pack formats — standard PMS vs current system*
