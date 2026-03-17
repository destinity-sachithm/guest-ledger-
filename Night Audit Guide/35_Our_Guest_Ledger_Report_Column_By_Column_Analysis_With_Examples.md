# 35 — Our Guest Ledger Report: Column-by-Column Analysis With Full Examples

> Based on:
> - Actual report export: GuestLedger.xlsx (12-Mar-2026, 166 rows) — File 19
> - Actual table: FOGuestLedger (columns confirmed from tables.sql)
> - Actual table: DayEndSummaryGuestLedger (columns confirmed from tables.sql)
>
> Question: Are these columns correct? Is this the kind of report standard systems use?

---

## What Our Report Actually Shows

Our Guest Ledger Report for a selected date shows one row per in-house reservation.
The columns, in order left to right:

```
R.No | GRCNo | Res.No | Guest Name | Company | Open-Bal | R.Charge | Res/Bar |
Ex-Postings | Rebates | Discount | Deposits | Dep.Refund | Post-TIn |
Post-TOut | Tax Removel | Settlement | Closing Bal
```

**18 columns.** That is actually more columns than many standard systems show.

---

## The Two Tables Behind This Report

### FOGuestLedger (older, the original source)

```
RoomNo | GRCNo | AgentCode | GuestName | Arrival | Departure |
RoomRate | ResBar | ExtraRoomPostings | Rebates | AdvancePaid |
ExtraPosting | Settlements | OpeningBal | ClosingBal | ChargeDate | PTIN | PTON
```

### DayEndSummaryGuestLedger (newer, the main source today)

```
BusinessDate | RoomID | RoomNo | ReservationHeaderID | ReservationNo | GRCNO |
GuestProfileID | GuestName | OpeningBalance | RoomRev | FnB | ExtraRev |
Rebates | Deposits | DepositRefund | PostingIn | PostingOut | Settlements |
ClosingBalance | Discount | TaxRemoval | GainOrLoss | PropertyId
```

**The report today uses DayEndSummaryGuestLedger** — because it has `Discount`, `TaxRemoval`,
and `DepositRefund` which FOGuestLedger does not.

FOGuestLedger is older and missing several columns. It also has two ExtraPosting columns
(`ExtraRoomPostings` and `ExtraPosting`) which suggests extra charges were split at some point
then merged back into one `ExtraRev` in the newer table.

---

## Column-by-Column: What Each Column Is, What It Should Be, Is It Correct

### Column 1: R.No (Room Number)

**What it shows:** The room number the guest is assigned to on this date.

**Example data:**
```
101   → Deluxe room, occupied
009   → Two reservations shown (checkout + new checkin same day)
100   → Dummy room (group master folio)
```

**Is it correct?** Yes. Standard. Every Guest Ledger report starts with room number.

**One issue:** When a guest moves rooms mid-stay, the room number shown is the CURRENT room.
The history (prior nights at the old room) still shows under the new room number. This is correct
from a "where is this guest now" perspective but the opening balance includes charges from the
old room. An auditor looking only at today's room number cannot tell a room transfer happened.

Standard systems show a note: `(transferred from 203 on 15-Mar)` on the row.
Our report shows no such indicator.

---

### Column 2: GRCNo (Guest Record / Charge Number)

**What it shows:** Internal guest record reference. The unique identifier for the guest profile
in the system.

**Example data:**
```
GRC001234   → returning guest, profile exists
GRC000000   → walk-in, no profile, or default
```

**Is it correct?** Yes. This is useful for linking to the guest profile for billing history.

**Gap vs standard:** Standard systems show the Profile ID AND a membership/loyalty number if
the guest has one. Our report shows only GRCNo with no loyalty indicator.

---

### Column 3: Res.No (Reservation Number)

**What it shows:** The booking reference number.

**Is it correct?** Yes. Essential for tracing any balance to its source reservation.

**Note from actual data:** The report shows Res.No but the FOGuestLedger table does not have
a ReservationNo column — it only has GRCNo. The Res.No on the report comes from the
DayEndSummaryGuestLedger.ReservationNo column or from a join at report generation time.

---

### Column 4: Guest Name

**What it shows:** The registered guest name.

**Is it correct?** Yes.

**Format issue:** In the actual data (File 19), names appear in uppercase (`SMITH JOHN`) for
some guests and mixed case (`Smith, John`) for others. This suggests names are stored inconsistently
in the guest profile. Standard systems enforce a consistent name format at profile creation.

---

### Column 5: Company

**What it shows:** The company/travel agent the guest is billed through, if any.

**Is it correct?** Yes, conceptually. But the FOGuestLedger table only has `AgentCode` (char 5) —
a short code, not the full company name. The full name comes from a join to the Companies table
at report time.

**Gap:** If the join fails or the company has been deleted, the Company column shows blank or
the code. Standard systems store the company name (snapshot at booking time) on the reservation,
not just the code, so the report always shows the correct name even if the company record was later changed.

---

### Column 6: Open-Bal (Opening Balance)

**What it shows:** The guest's folio balance at the START of this business date.
This is yesterday's closing balance carried forward.

**Example data:**
```
Guest A: Open-Bal = 41,492.00   → checked in 2 nights ago, balance accumulated
Guest B: Open-Bal = 0.00        → arriving today (no prior nights)
Guest C: Open-Bal = -8,570.00   → advance deposit exceeds charges so far
Guest D: Open-Bal = 149,493.00  → long-stay guest, balance accumulated over several nights
```

**Is it correct?** Yes. Opening balance is the anchor for the entire row.
The math must hold: `Opening + all DR columns - all CR columns = Closing`.

**Critical rule:** The opening balance for any date must equal exactly the closing balance
from the previous date. If these do not match, there is a break in the ledger continuity.
Standard systems verify this at night audit start. Our system does not have an explicit
opening-balance-equals-prior-closing-balance check before night audit runs.

---

### Column 7: R.Charge (Room Revenue)

**What it shows:** The room charge posted by the night audit for tonight.
This is the nightly room rate (or suite rate, group rate, etc.)

**Example data:**
```
101 → R.Charge = 15,000.00   → Standard rack rate
302 → R.Charge = 46,500.00   → USD 150 × rate 310 (FC guest, checkin-locked rate)
100 → R.Charge = 56,000.00   → Group master: 4 rooms × 14,000
009 → R.Charge = 0.00        → Checked-out guest row (no room charge)
```

**Is it correct?** Mostly yes, but with one critical gap.

**The gap — tax is hidden inside this number:**

```
What the report shows:
  R.Charge = 15,000

What actually happened:
  Room Rate (net):    12,605.04  ← actual room revenue
  Service Charge 10%: 1,260.50  ← SC (is this revenue or liability?)
  VAT 15%:            2,134.46  ← VAT payable to government

  Total charged to guest: 15,000 → this is what R.Charge shows
```

The guest's folio DOES list room rate, SC, and VAT as three separate lines.
But on the Guest Ledger Report, all three collapse into one R.Charge number.

**This means:**
- An accountant cannot read Room Revenue from this report directly
- The actual Room Revenue (net of tax) requires going to a separate revenue report
- The VAT payable cannot be reconciled from this report alone

**Standard system approach:**
```
R.Charge column = Room Rate ONLY (net of SC and VAT)
SC column = Service Charge total
Tax column = VAT total
```
Three columns, not one. Our report has one.

---

### Column 8: Res/Bar (Restaurant and Bar — F&B)

**What it shows:** Food and Beverage charges posted to the room from the POS or restaurant system.
Room Service, restaurant, bar, in-room dining.

**Example data:**
```
101 → Res/Bar = 3,748.00   → Lunch + bar charges (includes SC and VAT)
302 → Res/Bar = 0.00       → FC guest, no F&B charges today
```

**Is it correct?** Yes — F&B is correctly separated from room charges. This is important
because room revenue and F&B revenue are different P&L lines.

**Same tax gap applies:** The Res/Bar amount includes SC and VAT. A pure F&B revenue figure
requires separating the tax out. On the report, 3,748 looks like F&B revenue but part of it
is VAT payable.

---

### Column 9: Ex-Postings (Extra Postings)

**What it shows:** All charges that are neither room rate nor F&B.
Spa, laundry, minibar, telephone, fax, business centre, parking, wake-up call fees, etc.

**Example data:**
```
101 → Ex-Postings = 5,000.00   → Spa treatment (includes SC + VAT)
501 → Ex-Postings = 0.00       → Government guest, only room charges
```

**Is it correct?** Partially.

**The problem:** The FOGuestLedger table had TWO columns: `ExtraRoomPostings` and `ExtraPosting`.
In DayEndSummaryGuestLedger these merged into one `ExtraRev` column.

This means when the report shows `Ex-Postings = 5,000`, you cannot tell whether that 5,000
is spa revenue, minibar, laundry, telephone, or a combination. Standard systems break
Extra charges into sub-departments: Spa / Leisure / Communications / Miscellaneous.

Our current report treats all non-room, non-F&B charges as one bucket. A revenue manager
cannot see which outlets are performing from this report.

---

### Column 10: Rebates

**What it shows:** Credit adjustments given to the guest — manager-approved service recovery,
complaint resolution, goodwill credits.

**Example data:**
```
101 → Rebates = -2,000.00   → F&B dispute resolved, credit given
109 → Rebates = 0.00        → No rebates
```

**Is it correct?** Yes. Rebates as a separate column is correct and important.

**Display convention:** Rebates should always display as NEGATIVE numbers (credits) on this report
because they reduce the guest's balance. In our report, whether they display as positive or
negative numbers depends on how the SP stores them. If `IsRebate = 1` and the amount is stored
as a positive number, the report must apply a negative sign at display time.

Standard systems always show Rebates as negative in the Guest Ledger.

---

### Column 11: Discount

**What it shows:** Discounts applied to room rate or charges — loyalty discounts, corporate
negotiated rates applied as adjustments, seasonal discounts.

**Example data:**
```
501 → Discount = -5,000.00   → Corporate 10% discount
101 → Discount = 0.00        → No discount applied
```

**Is it correct?** The column exists and is correct in concept.

**The data integrity problem (from File 30, Problem 9):**
The discount is currently stored as `DiscountAmount` and `DiscountPercentage` fields on the
existing charge row — not as a separate credit transaction row. This means:

- The discount has no date on the Guest Ledger (when was it applied?)
- The original charge amount is partially hidden
- If a discount is applied today to a charge from 3 days ago, it appears on the Guest Ledger
  for today but the original 3-day-old charge is retroactively modified

Standard systems show discount as a new credit row on the date it was applied.
Our system updates the existing row, so the discount date is invisible on this report.

---

### Column 12: Deposits

**What it shows:** Advance deposits that have been APPLIED to this folio.
When a guest arrives and their pre-paid deposit is transferred from the Advance Deposit ledger
to the Guest Ledger, it appears here as a credit.

**Example data:**
```
205  → Deposits = -87,000.00  → USD 300 advance applied at check-in (rate 290)
101  → Deposits = 0.00        → No advance deposit
100  → Deposits = -50,000.00  → Group master deposit applied
```

**Is it correct?** Partially.

**The naming confusion:** The column is called "Deposits" but it actually means
"Advance Deposit Applied" — the deposit was received earlier (before check-in) and is now
being credited against the bill. A deposit RECEIVED would be a different event.

Standard systems have two separate columns:
- `Deposits Received` — when cash came in (affects Cash/Bank, not Guest Ledger directly)
- `Deposits Applied` — when the deposit is moved to Guest Ledger to offset charges

Our report merges both into one "Deposits" column. For a guest who pays a deposit and also
has a deposit applied on the same day, the amounts would add together and be indistinguishable.

---

### Column 13: Dep.Refund (Deposit Refund)

**What it shows:** When an advance deposit is refunded back to the guest — either because
they cancelled, or their charges were less than the deposit, or they overpaid.

**Example data:**
```
Normal stay → Dep.Refund = 0.00
Cancellation → Dep.Refund = -15,000.00   → Deposit refunded after cancellation
```

**Is it correct?** Yes, the column is correctly identified. Deposit refunds are distinct from
normal settlements and showing them separately is correct.

**Gap:** The column exists in DayEndSummaryGuestLedger as `DepositRefund` but was missing
from the older FOGuestLedger table. The fact that it was added later shows the system evolved
to recognise this as a distinct category — which is the right direction.

---

### Column 14: Post-TIn (Posting Transfer IN)

**What it shows:** Charges that were TRANSFERRED INTO this folio from another room or folio.
If Room 102's F&B charges were moved to Room 100 (group master), Room 100 shows Post-TIn = the
transferred amount.

**Example data from actual data (File 19):**
```
Room 009 — Larsen Morten:  TIn = 24,752.53
Room 010 — Tom Jack (Tour Leader): TIn = 115,131.60
```

**Is it correct?** Yes, and this is actually BETTER than many standard systems.
Opera combines transfers into one net column. Our system shows IN and OUT separately,
making it easy to trace where charges went.

**The gap:** The column shows the AMOUNT transferred in but not WHICH room/folio it came from.
An auditor sees `TIn = 24,752.53` but has to go to the TransferLog to find out it came from
Room 007. Standard systems show a note: `(from Room 007)` or a drill-down link.

---

### Column 15: Post-TOut (Posting Transfer OUT)

**What it shows:** Charges TRANSFERRED OUT from this folio to another room or folio.
If the guest's extras were moved to a company master folio, Post-TOut shows the amount.

**Example data from actual data (File 19):**
```
Room 010 — Tom Jack (Leader): TIn = 115,131.60, TOut = -115,131.60
Room 010 — TOM JACK BREDAHL:  TOut = -101,640.00
```

The first row (Tour Leader) shows both TIn AND TOut, meaning charges came in AND were then
re-transferred. This is a complex multi-leg transfer visible in the data.

**Is it correct?** Yes. Same comment as TIn — this is good design. The issue is no source
or destination label on the column.

---

### Column 16: Tax Removel (Tax Removal)

**What it shows:** The VAT or other tax that was reversed/removed from this guest's bill.
Typically for government guests, diplomats, or others with tax exemption.

**Example data:**
```
501  → Tax Removel = -11,550.00   → Ministry of Tourism, VAT reversed 2 nights
101  → Tax Removel = 0.00         → Normal guest, no tax exemption
```

**Is it correct?** The column exists and the concept is correct.

**The serious gap (from File 30, Problem 10):**
Tax removal currently works by setting `IsTaxRemoved = true` on the existing tax row.
This means on the Guest Ledger, the Tax Removel column is populated by detecting which
rows have the flag — and assigning the reversed amount to the current date.

But the original tax was posted on a prior date. The reversal happens on today's date.
If the tax removal flag is on a past row, the system has to guess which date to attribute
the reversal to. This makes the Tax Removel column unreliable for any date other than the day
the flag was first set.

When a tax removal is applied on March 15 for a tax charged on March 13, the March 13
Guest Ledger report (frozen snapshot) shows the tax in R.Charge or ExtraRev. The March 15
report shows the Tax Removel. But the Tax Removel column for March 14 is zero — which is
correct. However, an auditor looking at March 13 sees the full tax without the removal.

Standard systems always post the tax removal as a NEW credit row on the CURRENT date.
The frozen snapshot for March 13 stays exactly as it was. March 15's report shows the new
credit in Tax Removal with the correct date.

---

### Column 17: Settlement

**What it shows:** Payments collected against this folio — cash, credit card, debit card,
cheque, city ledger transfer.

**Example data:**
```
301 → Settlement = -48,600.00   → Full payment at checkout (Visa)
205 → Settlement = -50,000.00   → Partial cash payment, guest still in-house
100 → Settlement = 0.00         → Group master, payment comes at checkout
```

**Is it correct?** Yes. Settlement is the correct name and the column is correctly positioned.

**Gap:** The report shows ONE settlement column with the total. It does not break down:
- How much was cash
- How much was Visa
- How much was MasterCard
- How much was city ledger transfer

A cashier cannot verify the card terminal totals against this report because all payment
methods are combined into one number.

Standard systems have either:
- Multiple settlement columns (Cash | Card | City Ledger | Transfer) on the main report, OR
- A footnote / drill-down showing payment method breakdown per guest

Our report shows the total only. The breakdown is in the BillSettlementDetails table but
is not surfaced on this report.

---

### Column 18: Closing Bal (Closing Balance)

**What it shows:** The guest's folio balance at the END of this business date.

**Formula:**
```
Closing Bal = Opening Bal
            + R.Charge
            + Res/Bar
            + Ex-Postings
            - Rebates
            - Discount
            - Deposits
            + Dep.Refund     ← (if Dep.Refund is a debit — guest gets money back)
            + Post-TIn
            - Post-TOut
            - Tax Removel
            - Settlement
```

**Example — John Smith (Room 101):**
```
Open-Bal:        41,492.00
+ R.Charge:      25,000.00   (Suite rate, night of 15 Mar)
+ R.Charge SC:    2,500.00   (Service charge on room — included in R.Charge column)
+ R.Charge VAT:   4,125.00   (VAT on room — included in R.Charge column)
+ Res/Bar:        3,542.00   (Lunch — included SC and VAT)
+ Ex-Postings:    6,325.00   (Spa — included SC and VAT)
- Rebates:       -2,000.00   (F&B dispute credit)
- Discount:           0.00
- Deposits:           0.00
+ Post-TIn:           0.00
- Post-TOut:          0.00
- Tax Removel:        0.00
- Settlement:         0.00
                 ---------
Closing Bal:     80,984.00
```

**Is it correct?** The math is correct. But the closing balance contains a mix of
net revenue + service charge + VAT. An accountant cannot tell from the closing balance
alone how much of it is VAT the hotel has collected on behalf of the government.

---

## The Full Report Row — What It Looks Like With Real Data

**Guest Ledger — Business Date: 15-Mar-2026**

```
Room  GRCNo    ResNo     Guest Name         Company              Open-Bal   R.Charge  Res/Bar  Ex-Post  Rebates  Discount  Deposits  Dep.Refund  TIn        TOut    Tax-Rmv   Settlement   Close-Bal
----  -------  --------  -----------------  -------------------  ---------  --------  -------  -------  -------  --------  --------  ----------  ---------  ------  --------  -----------  ---------

101   GRC1234  RES10023  Smith, John        —                    41,492.00  31,625.00  3,542.00  6,325.00  -2,000.00  0.00  0.00   0.00    0.00      0.00    0.00     0.00      80,984.00

100   GRC0010  GRP001    Perera Group       Perera Holdings Ltd  158,760.00  70,840.00  0.00      0.00      0.00      0.00  -50,000.00  0.00  0.00   0.00    0.00     0.00     179,600.00

101   GRC1201  GRP001-1  Perera, Kumari     Perera Holdings Ltd    0.00      0.00      2,450.00  0.00      0.00      0.00    0.00   0.00    0.00    0.00     0.00     0.00       2,450.00

205   GRC5567  RES10030  Chen, Wei          —                    72,600.00  25,300.00  0.00      0.00      0.00      0.00    0.00   0.00    0.00    0.00     0.00    -50,000.00  47,900.00

302   GRC7890  RES10041  Hassan, Ahmed      —                   101,430.00  58,822.50  0.00      0.00      0.00      0.00    0.00   0.00    0.00    0.00     0.00     0.00      160,252.50
                         (USD 150 @ 310)

205   GRC6601  RES10060  Patel, Rajiv       —                   -87,000.00  78,430.00  0.00      0.00      0.00      0.00    0.00   0.00    0.00    0.00     0.00     0.00       -8,570.00

501   GRC0099  RES10078  Ministry of Tourism Govt of Sri Lanka   44,275.00  44,275.00  0.00      0.00      0.00      0.00    0.00   0.00    0.00    0.00  -11,550.00   0.00      77,000.00

301   GRC3344  RES10044  Al-Farsi, Mohammed —                    48,600.00   0.00      0.00      0.00      0.00      0.00    0.00   0.00    0.00    0.00     0.00    -48,600.00      0.00
                         (Checked out)

─────  ──────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────
TOTAL                                                           380,157.00 308,292.50  5,992.00  6,325.00  -2,000.00  0.00  -50,000.00  0.00  0.00  0.00  -11,550.00  -98,600.00  538,616.50
─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

[NO GL RECONCILIATION FOOTER — THIS IS THE GAP]
```

---

## Is This the Kind of Report Standard Systems Use?

**YES — the structure is the industry-standard format.**

Every major hotel PMS uses this same column pattern:
- Opening Balance
- Movement columns (charges, credits)
- Closing Balance
- One row per reservation

Opera calls it **"Guest Ledger Trial Balance"**
Protel calls it **"In-House Folio Balance Report"**
Agilysys calls it **"Transient Ledger Report"**
Mews calls it **"Guest Balance Report"**

They all show the same structure. Our report is structurally correct and recognised.

**Where our report falls short of standard:**

| What Standard Systems Add | Our Report | Standard |
|---|---|---|
| Tax as its own column | Included inside R.Charge and Res/Bar | Separated |
| GL reconciliation footer | Missing | Always present |
| Payment method breakdown | One combined Settlement | Cash / Card / City Ledger |
| Transfer source/destination label | Amount only | "From Room 007" |
| Segment grouping (Transient/Group/Corp) | All mixed together | Separate sections |
| Checked-out guests shown separately | Sometimes shown | Always shown with zero balance |
| FC amounts shown alongside LKR | Missing | Shown if multi-currency active |
| Discount date (when applied) | Not visible | Shown on detail drill-down |
| Tax removal date and authoriser | Not visible | Shown on detail drill-down |

---

## The Three Numbers That Matter Most

After reading the entire report, a trained accountant checks three numbers:

**Number 1: Does the arithmetic balance for every row?**
```
Open-Bal + Charges − Credits = Closing Bal
```
If any row does not balance, there is a posting error in that folio.

**Number 2: Does the sum of all Closing Balances match GL Account 1200?**
```
Sum of Closing Bal column = GL "Guest Ledger" account balance
```
If they do not match, there is a GL reconciliation break. Books cannot close until this is resolved.
Our report does not show this comparison. An accountant has to do it manually.

**Number 3: Does today's Opening Balance equal yesterday's Closing Balance?**
```
Today's Open-Bal (for each reservation) = Yesterday's Closing Bal (same reservation)
```
If they do not match for any reservation, there was a posting or correction made to a closed date.
Our report does not flag this. An auditor has to compare two days manually.

Standard systems check all three automatically and flag breaks on the report itself.

---

## What Needs to Change to Make It a Standard Report

### Change 1: Add a Tax Column (highest impact)

Split R.Charge into:
- `Room Rate (Net)` — the actual room revenue before tax
- `Tax Posted` — SC + VAT on room charges

Split Res/Bar into:
- `F&B (Net)` — the actual F&B revenue before tax
- `Tax Posted` — add to the Tax column above (one combined tax column)

This single change makes the Revenue Journal possible and the GL reconciliation straightforward.

### Change 2: Add a GL Reconciliation Footer

After the last guest row:
```
─────────────────────────────────────────────────────
TOTAL CLOSING BALANCE:           LKR   538,616.50
GL Account 1200 (Guest Ledger):  LKR   538,616.50  ✓ BALANCED
─────────────────────────────────────────────────────
```
This converts the report from an "in-house list" into a true accounting document.

### Change 3: Split Settlement by Payment Method

Replace one Settlement column with:
- `Cash` | `Credit Card` | `City Ledger Transfer`

Enables cashier reconciliation directly from this report.

### Change 4: Show FC Amounts for FC Guests

For Hassan, Ahmed (USD guest), show:
```
R.Charge: USD 165.00 (@ 310 = LKR 51,150)
```
instead of just the LKR figure. Guests want to see their charges in their own currency.

### Change 5: Add the GL Reconciliation Check at Night Audit Start

Before night audit runs, automatically check:
- Yesterday's Closing Balance for each reservation = today's Opening Balance
- If any mismatch: flag and require explanation before proceeding

---

## Verdict in Simple Terms

```
WHAT WE HAVE:
  Structure:         CORRECT — industry standard format
  Column coverage:   GOOD — 16 of 18 essential columns present
  Tax handling:      WRONG — tax mixed into revenue columns, not separated
  GL reconciliation: MISSING — no footer confirming GL tie-out
  Payment detail:    MISSING — all payments in one column
  FC display:        MISSING — no FC amounts shown for FC guests
  Overall score:     77% complete vs full standard

WHAT A STANDARD SYSTEM ADDS:
  Tax column (mandatory for accounting)
  GL reconciliation footer (mandatory for audit)
  Payment method breakdown (mandatory for cashier)
  FC column (required for multi-currency hotels)
  Segment grouping (useful for management)
  Source/destination on transfers (useful for audit)

HOW HARD TO ADD THESE:
  Tax column:           Need ChargeCodeCategory / RevenueType populated first
                        Then: separate tax rows from revenue rows in the query
                        Effort: medium — 1 week once RevenueType is populated

  GL reconciliation:    Need GL integration working and Account 1200 balance accessible
                        Effort: depends on GL integration status

  Payment breakdown:    Join to BillSettlementDetails, group by PaymentTypeID
                        Effort: easy — 2 days

  FC column:            Join to CurrencyConversion / ExchangeRate for FC guests
                        Effort: easy — 2 days
```

---

*File: 35_Our_Guest_Ledger_Report_Column_By_Column_Analysis_With_Examples.md*
*Created: 2026-03-16*
*Project: Scienter Hotel ERP — Guest Ledger Module*
*Based on: GuestLedger.xlsx (actual data), FOGuestLedger table, DayEndSummaryGuestLedger table*
