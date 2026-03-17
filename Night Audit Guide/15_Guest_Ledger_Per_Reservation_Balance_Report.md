# 15 — Guest Ledger: Per-Reservation Balance Report (The Real Thing)

> This answers: "Select a date → show each reservation's balance → total must = GL In-House amount"
> And: "If room transfer happened, how does it show?"

---

## The Concept: Subsidiary Ledger → Control Account

In accounting, the Guest Ledger works in TWO levels:

```
LEVEL 1 — DETAIL (Subsidiary Ledger)
  Each reservation has its own running balance.
  You can drill into any reservation and see every charge/payment.

LEVEL 2 — SUMMARY (Control Account / GL)
  ALL reservation balances added together = ONE number in the General Ledger.
  This is the "A/R — In-House Guests" account in your GL.

The RULE:
  SUM of all individual reservation balances = GL Control Account balance
  If they don't match → something was posted wrong → night audit fails
```

---

## What the Report Looks Like — Selected Date: 12-Mar-2026

```
╔══════════════════════════════════════════════════════════════════════════════════════════╗
║  IN-HOUSE GUEST LEDGER — Business Date: 12-Mar-2026       Property: Grand Ocean Hotel  ║
╠══════════════════════════════════════════════════════════════════════════════════════════╣
║                                                                                          ║
║  Room  Reservation  Guest              Opening   Charges   Payments  Closing   Status   ║
║  ────  ───────────  ─────────────────  ────────  ────────  ────────  ────────  ───────  ║
║  101   RES-1001     Arjun Mendis          0.00   8,500.00  10,000.00  -1,500.00  IN-HSE ║
║                                                  ↑ Room    ↑ Advance  ↑ CREDIT          ║
║                                                  charge    paid       (hotel             ║
║                                                            before     owes him)          ║
║                                                            arrival                       ║
║  ────  ───────────  ─────────────────  ────────  ────────  ────────  ────────  ───────  ║
║  201   RES-1002     Anoma Wickrama        0.00  11,700.00      0.00  11,700.00  IN-HSE  ║
║                                                  ↑ Room                                  ║
║                                                  8,500 +                                 ║
║                                                  Transfer                                ║
║                                                  IN 3,200                                ║
║  ────  ───────────  ─────────────────  ────────  ────────  ────────  ────────  ───────  ║
║  305   RES-1003     Kamal Perera       5,000.00  8,500.00      0.00  13,500.00  IN-HSE  ║
║                                        ↑ carried                                        ║
║                                          from                                            ║
║                                          yesterday                                       ║
║  ────  ───────────  ─────────────────  ────────  ────────  ────────  ────────  ───────  ║
║  ────  ───────────  ─────────────────  ────────  ────────  ────────  ────────  ───────  ║
║                                                                                          ║
║  TOTAL IN-HOUSE                       5,000.00  28,700.00  10,000.00  23,700.00         ║
║                                                                                          ║
╠══════════════════════════════════════════════════════════════════════════════════════════╣
║  GL ACCOUNT "A/R In-House Guests" as of 12-Mar-2026  =   23,700.00  ✓ BALANCED         ║
╚══════════════════════════════════════════════════════════════════════════════════════════╝
```

> **Each row is one reservation. The TOTAL of all rows = the GL balance.**
> This is the reconciliation. Night audit only passes when these match.

---

## How Room 101 Shows as CREDIT (-1,500)

```
Arjun Mendis — Room 101

Opening (start of 12-Mar):        0.00
+ Room Charge posted today:   +8,500.00
─────────────────────────────────────
Sub-total (what he owes):     8,500.00

- Advance paid before arrival: -10,000.00  ← this is a CREDIT on his account
─────────────────────────────────────
CLOSING BALANCE:              -1,500.00  ← negative = hotel owes HIM 1,500
                                           (he is "in credit")
```

**This -1,500 is still IN the in-house total.**
Why? Because he is still CHECKED IN. The hotel holds his advance and will apply it at checkout.
At checkout, when he pays the remaining balance, his closing = 0 and he drops off the report.

---

## Room Transfer — How It Shows on This Report

### Scenario:
Room 101 (Arjun) had dinner posted to his room: **3,200**
Then that dinner was **transferred to Room 201** (Anoma)

### What Each Row Shows:

```
╔══════════════════════════════════════════════════════════════════════════════╗
║  Room  Guest          Opening  Charges          Payments  Closing           ║
╠══════════════════════════════════════════════════════════════════════════════╣
║  101   Arjun Mendis     0.00   8,500            10,000    -1,500            ║
║                                ↑                ↑                           ║
║                                Room 8,500        Advance 10,000             ║
║                                + Dinner 3,200                               ║
║                                - Transfer 3,200                             ║
║                                ────────────                                  ║
║                                NET = 8,500  ← dinner cancels itself out     ║
╠══════════════════════════════════════════════════════════════════════════════╣
║  201   Anoma Wickrama   0.00   11,700            0.00     11,700            ║
║                                ↑                                            ║
║                                Room 8,500                                   ║
║                                + Transfer IN 3,200                          ║
║                                ────────────                                  ║
║                                NET = 11,700                                  ║
╚══════════════════════════════════════════════════════════════════════════════╝
```

### The Transfer Rule — NET ZERO EFFECT on Hotel Total

```
Before transfer:
  Room 101 charges total:  8,500 + 3,200 = 11,700
  Room 201 charges total:  8,500
  HOTEL TOTAL:             20,200

After transfer (dinner moved from 101 → 201):
  Room 101 charges total:  8,500 + 3,200 - 3,200 = 8,500   (dinner went away)
  Room 201 charges total:  8,500 + 3,200          = 11,700  (dinner arrived)
  HOTEL TOTAL:             8,500 + 11,700 = 20,200  ← SAME. Transfer doesn't change total.

Transfer = money moves between rooms, NOT in or out of the hotel.
Total guest ledger balance is unchanged.
```

---

## The Drill-Down: When You Click One Row

When the manager clicks Room 201 (Anoma), they see her individual folio:

```
  FOLIO DETAIL — Anoma Wickrama — Room 201 — 12-Mar-2026
  ──────────────────────────────────────────────────────
  Date         Description                     DR        CR     Balance
  12-Mar-2026  Room Charge (Night 1)        8,500.00           8,500.00
  12-Mar-2026  Transfer IN ← Room 101      3,200.00          11,700.00
               [Dinner — Main Restaurant]
               [Source: RES-1001, Ref: FC#4421]
  ──────────────────────────────────────────────────────
  CURRENT BALANCE:                                          11,700.00
```

> The transfer IN shows clearly — where it came from (Room 101), what it was (Dinner),
> and the original transaction reference (FC#4421).

Room 101 (Arjun) folio shows the other side:

```
  FOLIO DETAIL — Arjun Mendis — Room 101 — 12-Mar-2026
  ──────────────────────────────────────────────────────
  Date         Description                     DR        CR     Balance
  11-Mar-2026  Advance Payment                        10,000.00  -10,000.00
  12-Mar-2026  Room Charge (Night 1)        8,500.00             -1,500.00
  12-Mar-2026  Dinner — Main Restaurant     3,200.00              1,700.00
  12-Mar-2026  Transfer OUT → Room 201                3,200.00    -1,500.00
               [Dinner — Main Restaurant]
               [Target: RES-1002, Ref: FC#4502]
  ──────────────────────────────────────────────────────
  CURRENT BALANCE:                                             -1,500.00
```

> The transfer OUT is a CREDIT on Arjun's folio — it cancels the dinner charge.
> His balance goes back to -1,500 (credit position from advance).

---

## The Full Report Structure with Reconciliation

```
╔═══════════════════════════════════════════════════════════════════════════════╗
║  GUEST LEDGER BALANCE REPORT — 12-Mar-2026                                   ║
╠═══════════════════════════════════════════════════════════════════════════════╣
║                                                                               ║
║  SECTION 1 — IN-HOUSE (Checked-In Guests)                                    ║
║  Room  Reservation  Guest          Opening   Charges  Payments   Closing     ║
║  101   RES-1001     Arjun Mendis     0        8,500    10,000    -1,500      ║
║  201   RES-1002     Anoma Wickrama   0       11,700         0    11,700      ║
║  305   RES-1003     Kamal Perera  5,000       8,500         0    13,500      ║
║  ─────────────────────────────────────────────────────────────────────────   ║
║  IN-HOUSE TOTAL                  5,000      28,700    10,000    23,700       ║
║                                                                               ║
║  SECTION 2 — ADVANCE DEPOSITS (Reserved, Not Yet Arrived)                    ║
║  Room  Reservation  Guest          Arrival   Advance Received   Balance      ║
║  401   RES-2001     Nimal Silva   14-Mar       15,000           -15,000      ║
║  ─────────────────────────────────────────────────────────────────────────   ║
║  ADVANCE DEPOSITS TOTAL                       15,000            -15,000      ║
║                                                                               ║
╠═══════════════════════════════════════════════════════════════════════════════╣
║  RECONCILIATION TO GENERAL LEDGER                                             ║
║  ─────────────────────────────────────────────────────────────────────────   ║
║  GL: A/R In-House Guests         =   23,700   (debit balance)                ║
║  GL: Advance Deposits Liability  =  -15,000   (credit balance)               ║
║  ─────────────────────────────────────────────────────────────────────────   ║
║  Report In-House Total           =   23,700   ✓ MATCH                        ║
║  Report Advance Total            =  -15,000   ✓ MATCH                        ║
║                                                                               ║
║  STATUS: BALANCED ✓                                                           ║
╚═══════════════════════════════════════════════════════════════════════════════╝
```

---

## Can This Report Be Called "Guest Ledger"?

**YES — with the right name:**

| Name | Correct? | Why |
|------|----------|-----|
| "Guest Ledger Balance Report" | ✓ YES | Shows each reservation contributing to the ledger |
| "In-House Guest Ledger" | ✓ YES | Standard hotel industry term for this view |
| "Guest Ledger Subsidiary Detail" | ✓ YES | Accounting term — the detail behind the GL control account |
| "Guest Folio List" | ✗ NO | Folio = one guest's transactions, not the balance summary |
| "Guest Transaction Report" | ✗ NO | That's a different report (all transactions listed) |

**The key that makes it a "Guest Ledger" report:**
The TOTAL at the bottom must reconcile to the GL.
If it doesn't have that reconciliation line → it is just an in-house list, not a ledger.

---

## The SQL Query That Produces This Report

```sql
CREATE PROCEDURE GuestLedger_ByDate_InHouse
    @PropertyId  INT,
    @BusinessDate DATE
AS
BEGIN

    -- Section 1: In-House Guests
    -- Opening = sum of all charges/payments BEFORE this date
    -- Charges  = sum of charges ON this date
    -- Payments = sum of payments ON this date
    -- Closing  = Opening + Charges - Payments

    SELECT
        rm.RoomCode,
        r.ReservationNo,
        r.GuestName,
        rs.Name                                         AS ReservationStatus,

        -- Opening Balance (everything BEFORE today)
        ISNULL(SUM(CASE
            WHEN fc.ChargeDate < @BusinessDate
             AND fc.PostingDirection = 'D'       -- Debit = charge
            THEN fc.ChargeAmount ELSE 0
        END), 0)
        -
        ISNULL(SUM(CASE
            WHEN fc.ChargeDate < @BusinessDate
             AND fc.PostingDirection = 'C'       -- Credit = payment/advance
            THEN fc.ChargeAmount ELSE 0
        END), 0)                                        AS OpeningBalance,

        -- Today's Charges (DR posted today)
        ISNULL(SUM(CASE
            WHEN fc.ChargeDate = @BusinessDate
             AND fc.PostingDirection = 'D'
            THEN fc.ChargeAmount ELSE 0
        END), 0)                                        AS TodayCharges,

        -- Today's Payments/Credits (CR posted today)
        ISNULL(SUM(CASE
            WHEN fc.ChargeDate = @BusinessDate
             AND fc.PostingDirection = 'C'
            THEN fc.ChargeAmount ELSE 0
        END), 0)                                        AS TodayPayments,

        -- Closing Balance
        ISNULL(SUM(CASE
            WHEN fc.PostingDirection = 'D'
             AND fc.ChargeDate <= @BusinessDate
            THEN fc.ChargeAmount ELSE 0
        END), 0)
        -
        ISNULL(SUM(CASE
            WHEN fc.PostingDirection = 'C'
             AND fc.ChargeDate <= @BusinessDate
            THEN fc.ChargeAmount ELSE 0
        END), 0)                                        AS ClosingBalance

    FROM Reservations r
    JOIN ReservationStatus rs ON rs.Id = r.ReservationStatusId
    JOIN Rooms rm ON rm.Id = r.RoomId
    JOIN FolioHeaders fh ON fh.ReservationId = r.Id
    JOIN FolioChargers fc ON fc.FolioHeaderId = fh.Id
    WHERE r.PropertyId = @PropertyId
      AND rs.IsApplicableToOccupancy = 1           -- IN-HOUSE only
      AND fc.ChargeDate <= @BusinessDate           -- all up to and including today
    GROUP BY rm.RoomCode, r.ReservationNo, r.GuestName, rs.Name

    -- The SUM of ClosingBalance across all rows = GL "A/R In-House Guests"
    -- Night audit verifies this automatically

END
```

---

## Transfer Handling in This Query

Room transfers automatically balance in this query because:

```
Room 101 — Arjun:
  FolioChargers has:
    Dinner      DR 3,200   (posted when ordered)
    Transfer OUT CR 3,200  (posted when transferred)
  Net from dinner in query: 3,200 - 3,200 = 0 ← cancels out

Room 201 — Anoma:
  FolioChargers has:
    Transfer IN DR 3,200   (posted as new charge on her folio)
  Net from transfer in query: +3,200 ← she now owes it

Hotel total: 0 + 3,200 = 3,200 — unchanged from before transfer
(The dinner revenue of 3,200 is now on Anoma's bill instead of Arjun's)
```

**No special transfer handling needed in the query.**
If FolioChargers has explicit DR/CR (`PostingDirection`), transfers self-balance automatically.

---

## What This Means for Your System

**You need:**

1. `PostingDirection CHAR(1)` column on `FolioChargers` (or use existing `DRCR` if added)
   - `'D'` for all charges (room, F&B, laundry, transfer IN)
   - `'C'` for all credits (payment, advance, rebate, transfer OUT)

2. `ChargeDate DATE` on `FolioChargers` — already exists ✓

3. The SP above — queries FolioChargers directly, groups by reservation

4. The reconciliation check at the bottom — compare report total to GL account balance

**You do NOT need:**
- A separate GuestLedgerEntry table
- Pre-calculated running balances
- Complex status filtering for the main in-house report

The query is the report. The total is the ledger balance. It reconciles to GL.

---

*File: 15_Guest_Ledger_Per_Reservation_Balance_Report.md*
*Created: 2026-03-12*
