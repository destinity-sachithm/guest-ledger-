# 14 — What the Guest Ledger Actually Is in Modern Systems

> The previous file (13) described a "pick a date, see all transactions."
> That is WRONG for a Guest Ledger. This file explains what it actually is.

---

## The Core Mistake — What We Got Wrong

In File 13, I showed this kind of view when you "select a date":

```
Date: 12-Mar-2026
Room 306 — Arjun Mendis — Advance: 10,000 — Room: 8,500 — Dinner: 3,200 ...
Room 201 — Anoma Wickrama — Room: 8,500 — Transfer: 3,200 ...
```

**That is a FOLIO view. That is NOT a Guest Ledger.**

---

## What the Guest Ledger IS in Modern Systems

The Guest Ledger is a **financial accounting statement**.
It is the hotel's **Accounts Receivable ledger** for guests.

It answers ONE question:

> **"As of the close of business today, how much does the hotel hold / is owed — across all guest accounts combined?"**

It is a **T-account** — one number for the whole hotel, reconciled every night.

---

## The Three Buckets (How Modern Systems Split It)

```
┌───────────────────────────────────────────────────────────────────────────────┐
│                         GUEST LEDGER — 12-Mar-2026                            │
│                                                                                │
│  ┌─────────────────────────┐  ┌─────────────────────────┐                    │
│  │   TRANSIENT LEDGER      │  │   ADVANCE DEPOSIT LEDGER│                    │
│  │   (In-House Guests)     │  │   (Future Arrivals)     │                    │
│  │                         │  │                         │                    │
│  │  Hotel is OWED money    │  │  Hotel HOLDS money      │                    │
│  │  (Guest owes hotel)     │  │  (Liability to guest)   │                    │
│  │                         │  │                         │                    │
│  │  Balance: +28,000  DR   │  │  Balance: -15,000  CR   │                    │
│  └─────────────────────────┘  └─────────────────────────┘                    │
│                                                                                │
│  ┌─────────────────────────┐                                                  │
│  │   CITY LEDGER           │                                                  │
│  │   (Checked-Out, Unpaid) │                                                  │
│  │                         │                                                  │
│  │  Hotel is OWED money    │                                                  │
│  │  (Corporate/billing)    │                                                  │
│  │                         │                                                  │
│  │  Balance: +5,000   DR   │                                                  │
│  └─────────────────────────┘                                                  │
│                                                                                │
│  NET GUEST LEDGER POSITION:   +28,000 - 15,000 + 5,000  =  +18,000           │
│                                                                                │
└───────────────────────────────────────────────────────────────────────────────┘
```

**That number (+18,000) maps directly to the GL account "Accounts Receivable — Guests".**

The auditor, the GM, the accountant — they look at this ONE number per day.

---

## The Daily Movement Structure

This is the real structure of a Guest Ledger in Opera, Mews, Protel, Apaleo:

```
═══════════════════════════════════════════════════════════════════════════════
  GUEST LEDGER RECONCILIATION — 12-Mar-2026
  Property: Grand Ocean Hotel
═══════════════════════════════════════════════════════════════════════════════

                          TRANSIENT    ADVANCE DEP   CITY LEDGER   TOTAL
                          ─────────    ───────────   ───────────   ─────
  OPENING BALANCE         25,000        -12,000         3,000       16,000
  (End of 11-Mar)

  TODAY'S MOVEMENTS:
  + Room Revenue          17,000              0             0       17,000
  + F&B / Extras           4,200              0             0        4,200
  + Other Charges            800              0             0          800
  - Payments Received    -19,000              0        -1,000      -20,000
  + Advances Received          0         -5,000             0       -5,000
  + Advance Consumed       2,000         -2,000             0            0
  + Check-Outs to City         0              0         3,000       3,000*
  - Check-Outs Settled    -2,000              0             0       -2,000
                          ─────────    ───────────   ───────────   ─────
  CLOSING BALANCE         28,000        -19,000         5,000       14,000
  (End of 12-Mar)

  * Guests who checked out without paying — balance moved to City Ledger

═══════════════════════════════════════════════════════════════════════════════
  VERIFICATION: GL Account "A/R Guests" closing balance = 14,000 ✓
═══════════════════════════════════════════════════════════════════════════════
```

---

## FOLIO vs GUEST LEDGER — The Critical Difference

```
┌─────────────────────────────────────────────────────────────────────────────┐
│                                                                               │
│  FOLIO = One guest's transaction receipt                                      │
│  ─────────────────────────────────────────────────────────────────────────   │
│  Who sees it:   Receptionist, guest at checkout                               │
│  What it shows: Every charge, payment, rebate for THIS guest                 │
│  Purpose:       Prove to the guest what they owe                             │
│  Level:         ONE reservation                                               │
│                                                                               │
│  Example:                                                                     │
│    12-Mar  Room Charge        8,500                                           │
│    12-Mar  Dinner             3,200                                           │
│    13-Mar  Room Charge        8,500                                           │
│    13-Mar  Laundry              800                                           │
│    13-Mar  Transfer Out      -3,200                                           │
│    14-Mar  Cash Payment     -17,800                                           │
│            ─────────────────────────                                          │
│            BALANCE               0  ← guest pays this at checkout            │
│                                                                               │
├─────────────────────────────────────────────────────────────────────────────┤
│                                                                               │
│  GUEST LEDGER = Hotel's financial balance across ALL guests                  │
│  ─────────────────────────────────────────────────────────────────────────   │
│  Who sees it:   Night auditor, accountant, GM, financial controller          │
│  What it shows: Total outstanding balances per category                      │
│  Purpose:       Prove the hotel's receivable position reconciles to GL       │
│  Level:         WHOLE HOTEL for one business date                            │
│                                                                               │
│  Example:                                                                     │
│    Transient (In-House):     28,000  ← all in-house guests combined         │
│    Advance Deposits:        -19,000  ← all future arrivals combined         │
│    City Ledger:               5,000  ← all unpaid checkouts combined        │
│    ──────────────────────────────────                                        │
│    NET:                      14,000  ← this is ONE GL account balance        │
│                                                                               │
└─────────────────────────────────────────────────────────────────────────────┘
```

---

## How Modern Systems Build This — The Data Flow

```
Every transaction (charge, payment, advance) posted anywhere
          │
          ▼
  FolioChargers / PostingTable  ← individual transaction rows
  (detail level — per guest, per charge)
          │
          │  Night Audit runs at midnight
          ▼
  GuestLedgerSummary table      ← one row per category per business date
  (aggregate level — per hotel, per bucket)
          │
          │  Accountant opens system next morning
          ▼
  Guest Ledger Report           ← shows Opening → Movement → Closing
  (reconciliation view)
          │
          │  Must equal
          ▼
  GL Account "A/R Guests"       ← General Ledger balance
  (accounting system)
```

---

## What the GuestLedgerSummary Table Looks Like

```sql
-- This is what modern systems actually store for the Guest Ledger
CREATE TABLE GuestLedgerSummary (
    Id              INT IDENTITY PRIMARY KEY,
    PropertyId      INT NOT NULL,
    BusinessDate    DATE NOT NULL,

    -- Opening Balances (carried from previous day)
    OpenTransient       DECIMAL(18,2) NOT NULL,  -- in-house opening
    OpenAdvanceDeposit  DECIMAL(18,2) NOT NULL,  -- advance deposit opening
    OpenCityLedger      DECIMAL(18,2) NOT NULL,  -- city ledger opening

    -- Today's Movements — Transient (In-House)
    RoomRevenue         DECIMAL(18,2) NOT NULL DEFAULT 0,
    FBRevenue           DECIMAL(18,2) NOT NULL DEFAULT 0,
    MiscRevenue         DECIMAL(18,2) NOT NULL DEFAULT 0,
    TaxPosted           DECIMAL(18,2) NOT NULL DEFAULT 0,
    CashCollected       DECIMAL(18,2) NOT NULL DEFAULT 0,
    CardCollected       DECIMAL(18,2) NOT NULL DEFAULT 0,
    AdvanceApplied      DECIMAL(18,2) NOT NULL DEFAULT 0,  -- advance consumed at checkin/checkout
    RebatesPosted       DECIMAL(18,2) NOT NULL DEFAULT 0,
    DiscountsPosted     DECIMAL(18,2) NOT NULL DEFAULT 0,
    TransferToCity      DECIMAL(18,2) NOT NULL DEFAULT 0,  -- checkout without full payment

    -- Today's Movements — Advance Deposit
    AdvanceReceived     DECIMAL(18,2) NOT NULL DEFAULT 0,  -- new advance deposits
    AdvanceRefunded     DECIMAL(18,2) NOT NULL DEFAULT 0,  -- refunds given
    AdvanceConsumed     DECIMAL(18,2) NOT NULL DEFAULT 0,  -- applied at check-in/out
    CancelCharges       DECIMAL(18,2) NOT NULL DEFAULT 0,  -- cancellation revenue kept

    -- Today's Movements — City Ledger
    CityLedgerReceived  DECIMAL(18,2) NOT NULL DEFAULT 0,  -- corporate payments in
    CityLedgerNew       DECIMAL(18,2) NOT NULL DEFAULT 0,  -- new city ledger transfers

    -- Closing Balances (calculated by night audit)
    CloseTransient      DECIMAL(18,2) NOT NULL,
    CloseAdvanceDeposit DECIMAL(18,2) NOT NULL,
    CloseCityLedger     DECIMAL(18,2) NOT NULL,

    -- Verification
    IsBalanced          BIT NOT NULL DEFAULT 0,  -- 1 = night audit verified
    VerifiedBy          INT NULL,
    VerifiedOn          DATETIME NULL,

    CreatedOn           DATETIME NOT NULL DEFAULT GETDATE(),

    CONSTRAINT UQ_GLS_PropertyDate UNIQUE (PropertyId, BusinessDate)
);
```

---

## How the Night Audit Fills This Table

```sql
-- Night Audit Step: Calculate and save Guest Ledger Summary
-- (This runs AFTER all room charges are posted for the night)

INSERT INTO GuestLedgerSummary (
    PropertyId, BusinessDate,

    -- Opening = yesterday's closing
    OpenTransient,
    OpenAdvanceDeposit,
    OpenCityLedger,

    -- Today's Transient movements
    RoomRevenue,
    FBRevenue,
    MiscRevenue,
    TaxPosted,
    CashCollected,
    CardCollected,
    AdvanceApplied,
    RebatesPosted,

    -- Today's Advance Deposit movements
    AdvanceReceived,
    AdvanceRefunded,
    AdvanceConsumed,
    CancelCharges,

    -- Closing = Opening + Movements
    CloseTransient,
    CloseAdvanceDeposit,
    CloseCityLedger
)
SELECT
    @PropertyId,
    @BusinessDate,

    -- Opening from previous day
    (SELECT CloseTransient      FROM GuestLedgerSummary WHERE BusinessDate = DATEADD(d,-1,@BusinessDate) AND PropertyId = @PropertyId),
    (SELECT CloseAdvanceDeposit FROM GuestLedgerSummary WHERE BusinessDate = DATEADD(d,-1,@BusinessDate) AND PropertyId = @PropertyId),
    (SELECT CloseCityLedger     FROM GuestLedgerSummary WHERE BusinessDate = DATEADD(d,-1,@BusinessDate) AND PropertyId = @PropertyId),

    -- Room Revenue today (from FolioChargers WHERE PostingType = ROOM)
    (SELECT ISNULL(SUM(ChargeAmount),0) FROM FolioChargers fc
     JOIN PostingTypes pt ON pt.Id = fc.PostingTypeId
     WHERE pt.IsRoomRevenue = 1 AND fc.ChargeDate = @BusinessDate AND fc.PropertyId = @PropertyId),

    -- F&B Revenue today (ExtraPostings)
    (SELECT ISNULL(SUM(ep.TotalAmount),0) FROM ExtraPostings ep
     WHERE ep.BusinessDate = @BusinessDate AND ep.PropertyId = @PropertyId),

    -- ... (other revenue lines) ...

    -- Closing = Opening + charges - payments
    (OpenTransient + RoomRevenue + FBRevenue + MiscRevenue + TaxPosted
        - CashCollected - CardCollected - AdvanceApplied - RebatesPosted),

    (OpenAdvanceDeposit - AdvanceReceived + AdvanceRefunded + AdvanceConsumed - CancelCharges),

    (OpenCityLedger + TransferToCity - CityLedgerReceived)
;
```

---

## The Complete Night Audit Guest Ledger Flow

```mermaid
sequenceDiagram
    participant NA as Night Auditor
    participant SYS as System
    participant FC as FolioChargers
    participant GLS as GuestLedgerSummary
    participant GL as GeneralLedger

    NA->>SYS: Run Night Audit
    SYS->>FC: Post room charges for all in-house guests
    SYS->>FC: Post night audit taxes, packages
    SYS->>GLS: Read yesterday's closing balance (OpenTransient, OpenAdvDeposit, OpenCity)
    SYS->>FC: Aggregate today's charges by category (Room, F&B, Misc, Tax)
    SYS->>FC: Aggregate today's payments (Cash, Card, Advance Applied)
    SYS->>GLS: Calculate and INSERT today's GuestLedgerSummary row
    SYS->>GL: Post journal entries (Revenue accounts DR, A/R Guests CR... etc)
    SYS->>GLS: Mark IsBalanced = 1 when GLS closing = GL A/R balance
    SYS-->>NA: Night Audit Complete
    NA->>SYS: Print Guest Ledger Report
    SYS-->>NA: Shows Opening → Movement → Closing reconciliation
```

---

## What the Receptionist / Manager Actually Uses

When a manager opens the system and wants to see guests, they use:

```
NOT:  "Guest Ledger" screen
USE:  "In-House List" / "Occupancy Report" / "Guest Folio" screens
```

| Screen | Purpose | Level |
|--------|---------|-------|
| **Guest Folio** | One guest's charges and payments | Per reservation |
| **In-House List** | All checked-in guests right now, with their current balances | Per room |
| **Arrivals / Departures** | Who is arriving / departing today | Per reservation |
| **Advance Deposit Report** | Future reservations with advance paid | Per reservation |
| **Guest Ledger Report** | Hotel financial position, reconciles to GL | Whole hotel, one number per bucket |
| **City Ledger Aging** | Unpaid bills by corporate company, how old | Per company |

The **Guest Ledger Report is for the accountant and night auditor** — not for front desk operations.

---

## So What Should Your System Have?

```
┌─────────────────────────────────────────────────────────────────────────────┐
│  WHAT YOU ARE BUILDING (correctly):                                          │
│                                                                              │
│  1. FOLIO SCREEN (per reservation)                                           │
│     → shows all transactions for one guest                                   │
│     → DR/CR breakdown, running balance                                       │
│     → Already partially implemented via FolioChargers                        │
│                                                                              │
│  2. IN-HOUSE LIST SCREEN (all in-house guests)                               │
│     → shows current balance per room                                         │
│     → drill-down opens the guest folio                                       │
│     → NOT the "guest ledger"                                                 │
│                                                                              │
│  3. ADVANCE DEPOSIT REPORT (reserved, not yet arrived)                       │
│     → shows future guests with advance paid                                  │
│     → separate from in-house                                                 │
│                                                                              │
│  4. GUEST LEDGER RECONCILIATION (night audit output)                         │
│     → ONE row per property per business date                                 │
│     → Opening → Movements → Closing                                          │
│     → Must = General Ledger A/R account                                      │
│     → THIS is the "Guest Ledger"                                             │
│                                                                              │
└─────────────────────────────────────────────────────────────────────────────┘
```

---

## Your Existing DayEnd Code Already Does Part of This

In `DayEndEntry.cs`:
```csharp
// This SP already aggregates transactions per day — it is building the Guest Ledger
public void CompleteDay_EndDayEndSummaryGuestLedger()
{
    // Calls: DayEnd_SummaryGuestLedger_M_Save
    // This saves the daily summary into DayEndSummaryGuestLedger table
    // That IS the Guest Ledger row for this business date
}
```

The `DayEnd_SummaryGuestLedger_M_Save` stored procedure is your Guest Ledger implementation. The result of that SP is the Guest Ledger balance for that day.

What is missing is:
1. The **breakdown** into Transient / Advance Deposits / City Ledger buckets
2. The **opening → movement → closing** reconciliation format
3. The **balance verification** against GL accounts

---

## Minimum New Tables Needed

```sql
-- Table 1: The actual Guest Ledger (one row per day per property)
-- Rename/extend your existing DayEndSummaryGuestLedger table to include:
ALTER TABLE DayEndSummaryGuestLedger ADD
    OpenTransient        DECIMAL(18,2) NULL,
    OpenAdvanceDeposit   DECIMAL(18,2) NULL,
    OpenCityLedger       DECIMAL(18,2) NULL,
    RoomRevenue          DECIMAL(18,2) NULL,
    FBRevenue            DECIMAL(18,2) NULL,
    AdvanceReceived      DECIMAL(18,2) NULL,
    AdvanceConsumed      DECIMAL(18,2) NULL,
    AdvanceRefunded      DECIMAL(18,2) NULL,
    CloseTransient       DECIMAL(18,2) NULL,
    CloseAdvanceDeposit  DECIMAL(18,2) NULL,
    CloseCityLedger      DECIMAL(18,2) NULL,
    IsBalanced           BIT NULL DEFAULT 0;

-- Table 2: Per-folio running balance (for the In-House List screen)
-- This is what the front desk sees — NOT the Guest Ledger
CREATE TABLE FolioBalance (
    FolioHeaderId    INT PRIMARY KEY,
    PropertyId       INT NOT NULL,
    ReservationId    INT NOT NULL,
    CurrentBalance   DECIMAL(18,2) NOT NULL DEFAULT 0,
    LastUpdated      DATETIME NOT NULL DEFAULT GETDATE()
);
-- Updated every time a charge or payment is posted to this folio
-- Fast query: SELECT * FROM FolioBalance WHERE PropertyId = 1 ORDER BY CurrentBalance DESC
```

---

## Summary in Simple Terms

```
When a guest asks "what do I owe?" → show them the FOLIO

When the front desk asks "who has high balances?" → show the IN-HOUSE LIST
(query FolioBalance table, ordered by CurrentBalance)

When the night auditor asks "did everything balance tonight?" → show the GUEST LEDGER
(one row from DayEndSummaryGuestLedger: opening + movements + closing)

When the accountant asks "what is our A/R position?" → show the GUEST LEDGER
(closing balance = balance on GL account "A/R Guests")

These are THREE different things using DIFFERENT tables and DIFFERENT screens.
```

---

## The Simple Rule

> **Folio = what one guest owes**
>
> **In-House List = what all current guests owe (for operations)**
>
> **Guest Ledger = the hotel's financial position (for accounting)**

Modern systems never mix these three.

---

*File: 14_What_Guest_Ledger_Actually_Is.md*
*Created: 2026-03-12*
*Project: Scienter Hotel ERP — Guest Ledger Module*
