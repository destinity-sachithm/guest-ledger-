# 20 — What Your Report Really Is, What It's Called, and the Best Modern Version

> Forgetting your current system entirely.
> Pure hotel industry knowledge: what do top systems actually produce?

---

## First — What Is Your Report Actually Called in the Industry?

Your GuestLedger.xlsx shows:
```
One row per reservation | One business date | Opening → Charges → Credits → Closing
```

In the hotel industry this report has SEVERAL names depending on which system you use:

```
SYSTEM          WHAT THEY CALL THIS REPORT
──────────────  ──────────────────────────────────────────────────────────
Opera PMS       "In-House Guest Ledger" (under Night Audit Reports)
Mews            "Accommodation Revenue Breakdown" or "In-House Report"
Protel          "Guest Ledger Detail"
Cloudbeds       "In-House Guest Balance Report"
RoomKey         "Folio Balance Report"
Apaleo          "In-House Ledger"
Hotelogix       "Guest Ledger Summary"
IDS Next        "In-House Guest Ledger"
YOUR SYSTEM     "Guest Ledger" ← the name is actually CORRECT for this report
```

**Conclusion: Your name is fine. It IS called "Guest Ledger" in most hotel PMS systems.**

---

## But Here Is the Problem — One Name, Two Different Things

The hotel industry uses "Guest Ledger" for TWO different reports:

```
┌─────────────────────────────────────────────────────────────────────────────┐
│  REPORT TYPE 1 — "Guest Ledger DETAIL" (what you have)                       │
│  ──────────────────────────────────────────────────────────────────────────  │
│  Level:    One row per reservation                                            │
│  Shows:    This guest's balance movement for today                           │
│  Users:    Night Auditor, Front Desk Manager                                 │
│  Question: "What is each guest's balance as of tonight?"                     │
│  Opera:    Print from → Night Audit → Guest Ledger (Detail)                 │
│                                                                                │
│  REPORT TYPE 2 — "Guest Ledger SUMMARY" (what you partially have in         │
│                   DayEndSummaryGuestLedger table)                             │
│  ──────────────────────────────────────────────────────────────────────────  │
│  Level:    ONE ROW for the whole hotel                                        │
│  Shows:    Hotel's total A/R movement for today                              │
│  Users:    Financial Controller, General Manager, Accountant                 │
│  Question: "What is our total Accounts Receivable position as of tonight?"   │
│  Opera:    Print from → Night Audit → Guest Ledger (Summary)                │
│            This is what reconciles to the General Ledger                     │
└─────────────────────────────────────────────────────────────────────────────┘
```

**You have Report Type 1. You have the DATA for Report Type 2 (in DayEndSummaryGuestLedger). But you only show Type 1 to users.**

Modern systems always produce BOTH — printed together as the "Night Audit Pack."

---

## What Opera Cloud Produces — The Gold Standard

Opera Cloud (the market leader used by Marriott, Hilton, IHG) produces this Night Audit pack every night:

### Opera Report 1: Guest Ledger (Summary) — 1 page

```
═══════════════════════════════════════════════════════════════════════════════
  GUEST LEDGER                                    Property: Grand Ocean Hotel
  Business Date: 12-Mar-2026                      Printed: 13-Mar-2026 00:28
═══════════════════════════════════════════════════════════════════════════════

                          TRANSIENT    ADVANCE DEP    CITY LEDGER    TOTAL
                          ─────────    ───────────    ───────────    ─────
  OPENING BALANCE          386,200       -82,000         38,400     342,600

  ROOM REVENUE             186,000             0              0     186,000
  FOOD & BEVERAGE           52,400             0              0      52,400
  MINOR OPERATING            8,200             0              0       8,200
  TAX                       24,660             0              0      24,660
  ALLOWANCES/REBATES        -3,200             0              0      -3,200
  ADVANCE DEPOSITS               0       -25,000              0     -25,000
  ADVANCE APPLIED            8,000        -8,000              0           0
  TRANSFER TO CITY               0             0         12,000      12,000
  PAYMENTS                -238,960             0        -14,200    -253,160
                          ─────────    ───────────    ───────────    ─────
  CLOSING BALANCE          423,700      -115,000         36,200     344,900

═══════════════════════════════════════════════════════════════════════════════
  GL RECONCILIATION:
  A/R In-House Guests (GL):         423,700  ✓
  Advance Deposits Liability (GL):  -115,000  ✓
  City Ledger A/R (GL):              36,200  ✓
  STATUS: BALANCED
═══════════════════════════════════════════════════════════════════════════════
```

### Opera Report 2: Guest Ledger (Detail) — multiple pages

```
═══════════════════════════════════════════════════════════════════════════════
  IN-HOUSE GUEST LIST                             Business Date: 12-Mar-2026
═══════════════════════════════════════════════════════════════════════════════

  Room  Name              Arr.Date   Dep.Date  Nights  Room Rev   F&B   Misc
  ────  ────────────────  ─────────  ────────  ──────  ────────   ────  ────
  008   Henri Alain       09-Mar     13-Mar     4      8,500        0      0
  009   Larsen Morten     12-Mar     15-Mar     1      8,500    4,233      0
  009   Sorensen Dorota   05-Mar     12-Mar     7          0        0      0  ← checkout day
  ...

  Column totals:          Room Rev: 186,000  F&B: 52,400  Misc: 8,200

  TOTAL CLOSING BALANCE: 423,700  (must equal Summary Report above)
═══════════════════════════════════════════════════════════════════════════════
```

**The key: Both reports are printed the same night. The Detail total = the Summary total = the GL.**

---

## What Mews Produces — The Modern Cloud Standard

Mews (used by CitizenM, Generator Hostels, many boutique hotels) uses a completely different approach:

### Mews Does NOT Have a Traditional "Guest Ledger" Report

Instead it has a **real-time dashboard** and **period-end accounting exports**:

```
MEWS APPROACH:
─────────────────────────────────────────────────────────────────────────────
During the day:
  → Accounting Report (live, updates in real-time)
  → Shows: Revenue by service type, by accounting category
  → Any accountant can see the current position at any moment

At "Night Audit" (Mews calls it "End of Day"):
  → Revenue Report: Room, F&B, Spa, Other → totals per category
  → Payments Report: Cash, Card, City Ledger → totals per method
  → Accounting Ledger: Opening → Movements → Closing (like Opera Summary)
  → Guest Balance Report: per reservation, current balance

Key difference from Opera:
  → No "print and sign" culture
  → Everything is digital, stored, retrievable anytime
  → No "print" button — you export to PDF/Excel when needed
  → The reconciliation is AUTOMATIC — no manual step
```

**Mews principle: The system should never need manual reconciliation. If it doesn't balance, the transaction is rejected at the time of posting.**

---

## What Apaleo Produces — The API-First Modern Standard

Apaleo (newest generation, API-first, used by tech-forward hotels):

```
APALEO APPROACH:
─────────────────────────────────────────────────────────────────────────────
There is no "Night Audit" concept.
The system is always balanced — every transaction is double-entry from the start.

"Guest Ledger" = a live view of all open folio balances
  → Queryable via API anytime
  → Each folio has: current balance, aging (0-30 days, 31-60 days)

Financial statements are generated from the same underlying data:
  → Revenue Report (by accounting period, by charge code)
  → Accounts Receivable Aging Report
  → Journal Entry Export (to Xero, QuickBooks, SAP)

The concept of "printing the Guest Ledger at midnight" doesn't exist.
The accounting system always has the correct balance.
```

**Apaleo principle: No overnight batch. Every posting is real-time, double-entry, immediately in the GL.**

---

## The Three Generations of Hotel PMS

```
GENERATION 1 (1990s–2010s)        GENERATION 2 (2010s)           GENERATION 3 (2020s+)
Opera, Protel, IDS Next            Opera Cloud, Cloudbeds         Mews, Apaleo, Clock PMS
────────────────────────           ──────────────────────         ─────────────────────────
Nightly batch process              Cloud-based, real-time         API-first, always on
Print reports at midnight          Digital reports, export        No print concept
Manual reconciliation              Semi-automated reconciliation  Automatic, always balanced
Single property                    Multi-property                 Multi-property, multi-currency
On-premise SQL Server              Cloud SQL / Azure SQL          Event-driven, microservices
SSRS / Crystal Reports             Web reports + Excel export     REST API + BI tools

YOUR SYSTEM = Generation 1 + some Generation 2 elements
```

---

## Is Your Guest Ledger Report Good, Bad, or Average?

```
COMPARED TO...    VERDICT
────────────────  ──────────────────────────────────────────────────────────────
Gen 1 (Opera 5)   ✓ SAME LEVEL — similar columns, similar structure
                  Your report is equivalent to what Opera printed in 2005–2015

Gen 2 (Opera      ⚠ BEHIND — Opera Cloud adds:
Cloud)              - Tax as separate column
                    - Automatic GL reconciliation (no manual script needed)
                    - City Ledger section
                    - Digital storage, searchable history

Gen 3 (Mews/      ✗ SIGNIFICANTLY BEHIND — different philosophy entirely
Apaleo)             - No batch/overnight concept
                    - Real-time always-balanced
                    - API-queryable guest balances
                    - No "print and sign" culture
```

**Your system is a solid Generation 1 / early Generation 2 system. The report is correct for its generation but missing features that modern systems (Gen 2+) consider standard.**

---

## What the BEST Modern Guest Ledger Report Looks Like

If you were building this from scratch today, the best version is:

### Screen 1: Live In-House Dashboard (replaces the printed report)

```
┌─────────────────────────────────────────────────────────────────────────────┐
│  IN-HOUSE BALANCE    12-Mar-2026 23:58    Grand Ocean Hotel                  │
│  [Search guest...]   [Sort: Balance ▼]   [Filter: High Bal | Credit | All]  │
├────┬───────────────────┬──────────┬───────────┬──────────┬──────────────────┤
│ Rm │ Guest             │ Arr.Date │ Dep.Date  │ Balance  │ Status           │
├────┼───────────────────┼──────────┼───────────┼──────────┼──────────────────┤
│030 │ Hallavainio Sisko │ 01-Mar   │ 15-Mar    │ 573,992  │ ⚠ HIGH BALANCE  │
│032 │ Peter Shepherd    │ 25-Feb   │ 14-Mar    │ 1,253,906│ ⚠ HIGH BALANCE  │
│018 │ Jenny Kloeppel    │ 08-Mar   │ 14-Mar    │ -163,701 │ ⚠ CREDIT        │
│016 │ Katja Baenninger  │ 11-Mar   │ 14-Mar    │ -21,036  │ ⚠ CREDIT        │
│009 │ Larsen Morten     │ 12-Mar   │ 15-Mar    │  70,580  │ Normal           │
│011 │ Hans Boersting    │ 12-Mar   │ 15-Mar    │  56,480  │ Normal           │
│014 │ Norsker Sussie    │ 12-Mar   │ 15-Mar    │  44,496  │ Normal           │
│... │                   │          │           │          │                  │
├────┴───────────────────┴──────────┴───────────┴──────────┴──────────────────┤
│ In-House: 42 guests   Total Balance: LKR 423,700   GL Match: ✓ BALANCED    │
└─────────────────────────────────────────────────────────────────────────────┘
```

This replaces the printed folio list. It is live, searchable, filterable. The "GL Match: ✓ BALANCED" line is calculated automatically — no manual reconciliation script.

### Report 1: Night Audit Summary (printed/PDF, 1 page)

```
GUEST LEDGER SUMMARY — Night Audit
Business Date: 12-Mar-2026
═══════════════════════════════════════════════════════════
                    TRANSIENT   ADVANCE DEP   CITY LEDGER
OPENING BALANCE       386,200      -82,000        38,400
Room Revenue          186,000            0             0
F&B Revenue            52,400            0             0
Other Revenue           8,200            0             0
Tax Charged            24,660            0             0
Rebates / Allowances   -3,200            0             0
Advance Deposits            0      -25,000             0
Advance Applied         8,000       -8,000             0
City Ledger Transfer        0            0        12,000
Cash/Card Payments   -238,960            0       -14,200
─────────────────────────────────────────────────────────
CLOSING BALANCE       423,700     -115,000        36,200
═══════════════════════════════════════════════════════════
GL: A/R In-House:     423,700  ✓
GL: Adv. Deposits:   -115,000  ✓
GL: City Ledger A/R:   36,200  ✓
STATUS: ✓ BALANCED — Date rolled to 13-Mar-2026
═══════════════════════════════════════════════════════════
```

### Report 2: Revenue Breakdown (for accountant, PDF/Excel)

```
REVENUE BREAKDOWN — 12-Mar-2026
══════════════════════════════════════════════════════════
ROOM REVENUE
  Standard Rate Rooms:        142,500
  Package Rate Rooms:          32,000
  Complimentary:                    0
  Total Room Revenue (net):   174,500
  Room Tax (12% VAT):          20,940
  Room Service Charge (9%):    15,705
  TOTAL ROOM GROSS:           211,145

F&B REVENUE
  Restaurant:                  38,200
  Bar:                          9,400
  Room Service:                 4,800
  Total F&B Revenue (net):     52,400
  F&B Tax:                      6,288
  TOTAL F&B GROSS:             58,688

OTHER REVENUE
  Laundry:                      4,200
  Spa:                          3,000
  TOTAL OTHER GROSS:            7,200

TOTAL REVENUE TODAY:          277,033
══════════════════════════════════════════════════════════
```

### Report 3: In-House Guest Detail (per reservation, printed if needed)

```
Exactly like your current GuestLedger.xlsx PLUS:
  - Tax Posted as separate column
  - Total row at bottom = matches GL
  - High Balance flagged with ⚠
  - Credit balance flagged with ↓
  - Departing today flagged with ✈
```

---

## The One-Line Answer to "Is There a Better Version?"

**YES. The better version is NOT a bigger report — it is THREE separate, focused reports instead of one report trying to do everything:**

```
Report 1: SUMMARY (1 page, accountant)
  → Hotel-wide totals, three ledger buckets, GL reconciliation
  → Your DayEndSummaryGuestLedger already has this data — just format it

Report 2: REVENUE BREAKDOWN (1 page, financial controller)
  → Revenue by type, net + tax separated
  → New: needs tax to be stored separately by type

Report 3: IN-HOUSE DETAIL (many pages, night auditor)
  → Your current GuestLedger.xlsx + tax column + GL footer
  → Small additions to existing report
```

**What you currently have is Report 3 only — and it's trying to do the job of all three.**

---

## Practical Recommendation: What to Build Next (Priority Order)

```
PRIORITY 1 — FORMAT Report 1 (Summary) from existing data     [1 day work]
  → Query DayEndSummaryGuestLedger for the business date
  → Add GL account balances comparison
  → Format as a one-page summary with reconciliation footer
  → This gives you what Opera/Protel/IDS Next print every night

PRIORITY 2 — ADD Tax column to Report 3 (Detail/your current) [2 days work]
  → Add a Tax Posted column to GuestLedger report
  → Separate tax from room revenue in FolioChargers query
  → Fix rounding to ROUND(x, 2) in SP

PRIORITY 3 — ADD Revenue Breakdown Report                      [3 days work]
  → One page showing Room (net+tax), F&B (net+tax), Other (net+tax)
  → Totals per revenue category
  → Used by accountant for posting to external accounts

PRIORITY 4 — ADD Live In-House Dashboard (replaces print)      [1 week work]
  → Screen with current balances, sort/filter
  → GL reconciliation status always visible
  → High balance alerts
  → This is the Generation 2/3 approach
```

---

*File: 20_What_This_Report_Really_Is_And_Best_Modern_Version.md*
*Created: 2026-03-13*
*Project: Scienter Hotel ERP — Guest Ledger Module*
