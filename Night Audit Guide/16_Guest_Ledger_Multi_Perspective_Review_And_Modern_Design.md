# 16 — Guest Ledger: Multi-Perspective Review & Modern Design

> Wearing five hats: General Manager, Financial Controller, Receptionist, Night Auditor, System Developer.
> Is our design correct? What is the modern way? What should we show to users?

---

## The Five People Who Use This System — And What Each One Needs

```
┌──────────────────────────────────────────────────────────────────────────────┐
│                     WHO USES THE GUEST LEDGER SYSTEM?                         │
│                                                                                │
│  ┌──────────────┐  ┌──────────────┐  ┌──────────────┐  ┌──────────────┐     │
│  │  GENERAL     │  │  FINANCIAL   │  │  FRONT DESK  │  │   NIGHT      │     │
│  │  MANAGER     │  │  CONTROLLER  │  │  RECEPTIONIST│  │   AUDITOR    │     │
│  │              │  │              │  │              │  │              │     │
│  │ Wants:       │  │ Wants:       │  │ Wants:       │  │ Wants:       │     │
│  │ Summary      │  │ Reconciled   │  │ Quick list   │  │ Balance      │     │
│  │ dashboard    │  │ GL report    │  │ + one guest  │  │ proof + roll │     │
│  │ High balance │  │ Category     │  │ folio        │  │ date safely  │     │
│  │ alerts       │  │ breakdown    │  │ High balance │  │              │     │
│  │              │  │ Tax split    │  │ alert        │  │              │     │
│  └──────────────┘  └──────────────┘  └──────────────┘  └──────────────┘     │
│                                                                                │
│  ┌──────────────┐                                                              │
│  │   SYSTEM     │                                                              │
│  │   DEVELOPER  │                                                              │
│  │              │                                                              │
│  │ Wants:       │                                                              │
│  │ Fast queries │                                                              │
│  │ No recalc    │                                                              │
│  │ every time   │                                                              │
│  └──────────────┘                                                              │
└──────────────────────────────────────────────────────────────────────────────┘
```

---

## Hat 1 — General Manager Perspective

### What the GM Asks Every Morning:

```
1. How many guests are in-house right now?
2. How much did we collect yesterday?
3. Is anyone's bill dangerously high?
4. Did the night audit run cleanly?
5. What is our total outstanding receivable?
```

### What the GM Does NOT Do:
The GM does not open a date-based ledger report and read rows of numbers. The GM looks at a **management dashboard**.

### What the Dashboard Should Show:

```
╔══════════════════════════════════════════════════════════════════════════════╗
║  MANAGEMENT DASHBOARD — 13-Mar-2026 — Grand Ocean Hotel                      ║
╠══════════════════════════════════════════════════════════════════════════════╣
║                                                                               ║
║  OCCUPANCY                     LAST NIGHT (12-Mar)                           ║
║  ─────────────────────────     ──────────────────────────────────────        ║
║  In-House:        42 rooms     Room Revenue:         LKR  186,000            ║
║  Arrivals Today:   8 rooms     F&B Revenue:          LKR   52,400            ║
║  Departures Today: 5 rooms     Total Charges:        LKR  238,400            ║
║  Occupancy %:        68.8%     Cash Collected:       LKR   95,000            ║
║                                Card Collected:       LKR  112,000            ║
║                                Total Collected:      LKR  207,000            ║
║                                                                               ║
║  GUEST LEDGER POSITION                                                        ║
║  ─────────────────────────────────────────────────────────────────           ║
║  In-House Outstanding:   LKR  423,700   (42 guests owe us)                  ║
║  Advance Deposits Held:  LKR  -95,000   (future guests — our liability)      ║
║  City Ledger Balance:    LKR   48,200   (checked-out, not yet paid)          ║
║  ─────────────────────────────────────────────────────────────────           ║
║  NET RECEIVABLE:         LKR  376,900   ✓ Matches GL                         ║
║                                                                               ║
║  ⚠ HIGH BALANCE ALERTS (3 guests exceed LKR 50,000 limit)                   ║
║  Room 501 — Rajiv Kumar    Balance: LKR 87,500   [View Folio]                ║
║  Room 302 — FCC Colombo    Balance: LKR 72,000   [View Folio]                ║
║  Room 118 — Meena Diaz     Balance: LKR 65,200   [View Folio]                ║
║                                                                               ║
║  NIGHT AUDIT STATUS: ✓ COMPLETE — 12-Mar-2026 closed at 00:14               ║
╚══════════════════════════════════════════════════════════════════════════════╝
```

**This is what the GM screen should look like.** Not raw ledger rows.

---

## Hat 2 — Financial Controller / Accountant Perspective

### What Is Correct in Our Current Design:

```
✓ Three-bucket concept (Transient / Advance Deposits / City Ledger)
✓ Opening → Movements → Closing format
✓ Reconciliation line to GL account
✓ Transfer self-balancing (DR/CR in FolioChargers)
✓ Night audit saves one summary row per day
```

### What Is WRONG or MISSING:

#### Problem 1: Charges Column Is Too Lumped

In file 15, the report shows:

```
Room  Guest       Charges   Payments   Closing
101   Arjun       8,500     10,000     -1,500
```

An accountant cannot accept this. "Charges" must be split by **revenue category**:

```
Room  Guest    Rm Rev   F&B    Tax    Laundry   Other   Payments   Closing
101   Arjun    8,500      0    765       0          0    10,000     -1,500
                          ↑     ↑
                    Room rev   Tax is a LIABILITY — not revenue
                    separately tracked
```

**Why tax matters separately:** Room revenue is your income. Tax collected is not your income — it is a liability you owe to the government. If the accountant cannot separate them, the tax filing is wrong.

#### Problem 2: Credit Balance Guest Needs a Flag

Room 101 shows a closing balance of **-1,500** (hotel owes the guest).

This is fine — the guest paid an advance and not all charges have accrued yet. But the accountant needs to see this as a **credit position** separately:

```
RECONCILIATION SECTION:
  Debit balances (guests owe hotel):     LKR  25,200
  Credit balances (hotel owes guests):   LKR  -1,500
  ─────────────────────────────────────────────────
  NET IN-HOUSE:                          LKR  23,700   ← this goes to GL
```

The GL "A/R In-House Guests" account holds the NET — positive and negative together.

#### Problem 3: Tax Must Flow to a Separate GL Account

```
Every room charge of 8,500 might be:
  Room Revenue (income):   7,080   → GL: Room Revenue Account (CREDIT)
  Service Tax (liability):   425   → GL: Tax Payable Account (CREDIT)
  VAT (liability):           995   → GL: VAT Payable Account (CREDIT)
  ─────────────────────────────────
  Total charged to guest:  8,500   → GL: A/R In-House (DEBIT)
```

If the design lumps all 8,500 as "Room Revenue" in the GL, the tax filing is wrong.

---

## Hat 3 — Front Desk Receptionist Perspective

### What the Receptionist Actually Uses During the Day:

The receptionist does NOT use the Guest Ledger report. They use these screens:

```
┌─────────────────────────────────────────────────────────────────────────────┐
│  SCREEN 1: IN-HOUSE LIST (House List)                                         │
│  ──────────────────────────────────────────────────────────────────────────  │
│  This is NOT the Guest Ledger. This is an OPERATIONAL list.                  │
│                                                                                │
│  Room  Guest               Check-In    Nights  Current Balance   Status       │
│  101   Arjun Mendis       11-Mar-26     3      LKR   -1,500 CR  ⚠ CREDIT    │
│  201   Anoma Wickrama     12-Mar-26     1      LKR   11,700      Normal       │
│  302   FCC Colombo Ltd    10-Mar-26     5      LKR   72,000      ⚠ HIGH BAL  │
│  305   Kamal Perera       08-Mar-26     6      LKR   13,500      Normal       │
│  501   Rajiv Kumar        09-Mar-26     5      LKR   87,500      ⚠ HIGH BAL  │
│  ...                                                                           │
│                                                                                │
│  [Sort by: Room | Balance ▼ | Name | Check-In]      [Print]  [High Bal Only] │
└─────────────────────────────────────────────────────────────────────────────┘
```

**Key differences from the Guest Ledger report:**
- Shows CURRENT balance (not opening/closing for a past date)
- Shows status flags (Credit, High Balance, VIP)
- Receptionist clicks a row → opens the guest's Folio screen
- Used 100 times a day — must be FAST (pre-calculated balance, not computed live)

---

```
┌─────────────────────────────────────────────────────────────────────────────┐
│  SCREEN 2: GUEST FOLIO (Per Reservation)                                      │
│  ──────────────────────────────────────────────────────────────────────────  │
│  Arjun Mendis — Room 101 — RES-1001 — Check-In: 11-Mar | Check-Out: 14-Mar  │
│                                                                                │
│  Date        Description               DR (Charges)   CR (Payments)  Balance  │
│  11-Mar-26   Advance Payment                          10,000.00    -10,000.00 │
│  12-Mar-26   Room Charge — Night 1      8,500.00                    -1,500.00 │
│  12-Mar-26   Dinner — Main Restaurant   3,200.00                     1,700.00 │
│  12-Mar-26   Transfer OUT → Room 201                 3,200.00       -1,500.00 │
│              [→ Anoma Wickrama, Dinner charge transferred]                     │
│  ──────────────────────────────────────────────────────────────────────────  │
│  CURRENT BALANCE:                                                   -1,500.00 │
│  ⚠ Guest is in CREDIT — hotel owes guest LKR 1,500                           │
│                                                                                │
│  [Post Charge]  [Post Payment]  [Transfer]  [Void]  [Print Folio]            │
└─────────────────────────────────────────────────────────────────────────────┘
```

**This is the folio. This is what the guest sees when they ask "what is my bill?"**

---

```
┌─────────────────────────────────────────────────────────────────────────────┐
│  SCREEN 3: HIGH BALANCE REPORT (Cashier's Alert)                              │
│  ──────────────────────────────────────────────────────────────────────────  │
│  Threshold: LKR 50,000          As of: 13-Mar-2026 08:00                     │
│                                                                                │
│  Room  Guest               Balance      Expected Checkout   Action            │
│  501   Rajiv Kumar         87,500.00    14-Mar-26           [Collect Now]     │
│  302   FCC Colombo Ltd     72,000.00    16-Mar-26           [City Ledger]     │
│  118   Meena Diaz          65,200.00    13-Mar-26 TODAY     ⚠ DEPARTING      │
│                                                                                │
│  Room 118 is departing TODAY with LKR 65,200 outstanding — collect before    │
│  checkout!                                                                     │
└─────────────────────────────────────────────────────────────────────────────┘
```

**This report does not exist in the current design — but it must be built.**
A receptionist must be alerted when a departing guest has a high unpaid balance.

---

## Hat 4 — Night Auditor Perspective

### What the Night Audit Checklist Looks Like:

```
╔══════════════════════════════════════════════════════════════════════════════╗
║  NIGHT AUDIT CHECKLIST — 12-Mar-2026                                          ║
╠══════════════════════════════════════════════════════════════════════════════╣
║                                                                               ║
║  STEP 1: Front Office Check                                    [✓ COMPLETE]  ║
║     - No pending walk-ins without folio                                       ║
║     - All arrivals processed (or marked as no-show)                          ║
║     - All departures checked out                                              ║
║                                                                               ║
║  STEP 2: POS Sign-Off                                          [✓ COMPLETE]  ║
║     - Restaurant terminal 01: Signed off 23:45                               ║
║     - Bar terminal 02:        Signed off 23:52                               ║
║                                                                               ║
║  STEP 3: Post Room Charges                                     [✓ COMPLETE]  ║
║     - 42 rooms charged                                                        ║
║     - Total room revenue posted: LKR 186,000                                 ║
║                                                                               ║
║  STEP 4: Post Package Charges / Taxes                          [✓ COMPLETE]  ║
║     - Tax calculated and posted for all folios                               ║
║                                                                               ║
║  STEP 5: Guest Ledger Balance Check                            [✓ BALANCED]  ║
║     ─────────────────────────────────────────────────────────────────────   ║
║     Guest Ledger Report total (In-House):  LKR 423,700                       ║
║     GL Account "A/R In-House Guests":      LKR 423,700  ✓ MATCH             ║
║                                                                               ║
║     Advance Deposits total:                LKR -95,000                       ║
║     GL Account "Advance Deposits":         LKR -95,000  ✓ MATCH             ║
║     ─────────────────────────────────────────────────────────────────────   ║
║     STATUS: ✓ BALANCED — Safe to roll date                                   ║
║                                                                               ║
║  STEP 6: Roll Hotel Date                                       [ PENDING ]   ║
║     Current date: 12-Mar-2026                                                ║
║     New date:     13-Mar-2026                                                ║
║     [ROLL DATE NOW]                                                           ║
║                                                                               ║
║  ⚠ WARNING: 2 guests in CREDIT balance — review before rolling               ║
║    Room 101 — Arjun Mendis — Credit: LKR 1,500                              ║
║    Room 215 — Priya Nair   — Credit: LKR 3,200                              ║
╚══════════════════════════════════════════════════════════════════════════════╝
```

**Critical rule:** The system must BLOCK rolling the date if Step 5 does not show ✓ BALANCED.
If the ledger doesn't balance, the night auditor must find the discrepancy before proceeding.

---

### What the Night Audit Prints — The Actual Guest Ledger Balance Report:

```
══════════════════════════════════════════════════════════════════════════
  GUEST LEDGER BALANCE REPORT — NIGHT AUDIT
  Property: Grand Ocean Hotel
  Business Date: 12-Mar-2026
  Printed: 13-Mar-2026 00:28 | Auditor: K. Bandara
══════════════════════════════════════════════════════════════════════════

  SECTION 1 — IN-HOUSE GUESTS (Transient Ledger)

  Room  Reservation  Guest               Rm Rev   F&B    Tax    Other   Payments   BALANCE
  ────  ───────────  ──────────────────  ──────   ────   ────   ─────   ────────   ───────
  101   RES-1001     Arjun Mendis         8,500      0    765       0    10,000     -1,500 CR
  201   RES-1002     Anoma Wickrama       8,500  3,200    765       0         0     11,700
                                                  ↑ Transfer IN from Room 101
  305   RES-1003     Kamal Perera         8,500      0    765       0         0     13,500
                                                                          ↑ Opening 5,000
                                                                           brought forward
  ...   (39 more rooms)
  ────  ───────────  ──────────────────  ──────   ────   ────   ─────   ────────   ───────
  IN-HOUSE TOTAL                       186,000 52,400 16,740   4,560   35,000    423,700

  Guests in Credit Position: 2         Credit Total: LKR -4,700
  Guests in Debit Position:  40        Debit Total:  LKR 428,400
  NET IN-HOUSE:                                      LKR 423,700

──────────────────────────────────────────────────────────────────────────

  SECTION 2 — ADVANCE DEPOSITS (Reserved, Not Yet Arrived)

  Room  Reservation  Guest          Arrival     Advance Received   BALANCE
  ────  ───────────  ─────────────  ──────────  ────────────────   ───────
  401   RES-2001     Nimal Silva    14-Mar-26         25,000        -25,000
  502   RES-2002     Lanka Tours    15-Mar-26         40,000        -40,000
  610   RES-2003     Kamala Raj     16-Mar-26         30,000        -30,000
  ────  ───────────  ─────────────  ──────────  ────────────────   ───────
  ADVANCE DEPOSIT TOTAL                               95,000        -95,000

──────────────────────────────────────────────────────────────────────────

  SECTION 3 — CITY LEDGER (Checked Out, Not Yet Paid)

  Company             Reservation  Guest          Checkout    BALANCE
  ──────────────────  ───────────  ─────────────  ──────────  ───────
  Nestle Lanka Ltd    RES-0901     John Fernando  10-Mar-26   28,000
  HNB Bank Group      RES-0902     Shehan Dias    11-Mar-26   20,200
  ──────────────────  ───────────  ─────────────  ──────────  ───────
  CITY LEDGER TOTAL                                           48,200

══════════════════════════════════════════════════════════════════════════
  RECONCILIATION TO GENERAL LEDGER
  ──────────────────────────────────────────────────────────────────────
  Report — In-House (Net):             LKR   423,700
  GL — "A/R In-House Guests" (DR):     LKR   423,700   ✓ BALANCED

  Report — Advance Deposits:           LKR   -95,000
  GL — "Advance Deposits" (CR):        LKR   -95,000   ✓ BALANCED

  Report — City Ledger:                LKR    48,200
  GL — "A/R City Ledger" (DR):         LKR    48,200   ✓ BALANCED
  ──────────────────────────────────────────────────────────────────────
  AUDIT STATUS: ✓ NIGHT AUDIT BALANCED — 12-Mar-2026 CLOSED
══════════════════════════════════════════════════════════════════════════
```

---

## Hat 5 — System Developer Perspective

### What Is Wrong With the SQL in File 15:

The query computes Opening Balance by scanning ALL FolioChargers rows before the date:

```sql
-- THIS IS SLOW:
SUM(CASE WHEN fc.ChargeDate < @BusinessDate AND fc.PostingDirection = 'D'
         THEN fc.ChargeAmount ELSE 0 END)
```

**Problem:** For a guest who checked in 30 days ago with 5 charges/day = 150 rows.
For 100 guests = 15,000 rows scanned just for Opening Balance.
For a 200-room hotel over 3 years = millions of rows per query.

### The Modern Solution — Two Tables Working Together:

```
┌──────────────────────────────────────────────────────────────────────────────┐
│                                                                                │
│  TABLE 1: FolioChargers (Detail)                                              │
│  ─────────────────────────────────────────────────────────────────────────   │
│  Every single charge, payment, transfer — one row per transaction             │
│  Used for: Folio screen (one guest's history)                                 │
│  NOT used for: Computing current balances on the In-House List                │
│                                                                                │
│  TABLE 2: FolioBalance (Pre-Calculated Summary)                               │
│  ─────────────────────────────────────────────────────────────────────────   │
│  One row per folio — stores the current balance                               │
│  Updated EVERY TIME a charge or payment is posted (trigger or service layer)  │
│  Used for: In-House List, High Balance Report, Dashboard                      │
│  Speed: Single row lookup per folio — extremely fast                          │
│                                                                                │
│  TABLE 3: FolioNightlyBalance (Snapshot)                                      │
│  ─────────────────────────────────────────────────────────────────────────   │
│  One row per folio per business date — the closing balance each night         │
│  Written by Night Audit                                                        │
│  Used for: Guest Ledger report by date (Opening = yesterday's snapshot)       │
│  Speed: One lookup = one row — no recalculation needed                        │
│                                                                                │
└──────────────────────────────────────────────────────────────────────────────┘
```

### The Three Tables:

```sql
-- TABLE 1: Already exists (FolioChargers) — keep as-is for detail

-- TABLE 2: Current balance per folio (for In-House List)
CREATE TABLE FolioBalance (
    FolioHeaderId     INT PRIMARY KEY,
    PropertyId        INT NOT NULL,
    ReservationId     INT NOT NULL,
    RoomId            INT NOT NULL,
    CurrentBalance    DECIMAL(18,2) NOT NULL DEFAULT 0,
    LastPostedOn      DATETIME NOT NULL DEFAULT GETDATE(),
    CONSTRAINT FK_FB_FolioHeader FOREIGN KEY (FolioHeaderId)
        REFERENCES FolioHeaders(Id)
);
-- Updated by service layer on EVERY posting:
-- After posting a DR charge: CurrentBalance += ChargeAmount
-- After posting a CR payment: CurrentBalance -= ChargeAmount

-- TABLE 3: Nightly balance snapshot per folio (for Guest Ledger by date)
CREATE TABLE FolioNightlyBalance (
    Id                INT IDENTITY PRIMARY KEY,
    FolioHeaderId     INT NOT NULL,
    PropertyId        INT NOT NULL,
    BusinessDate      DATE NOT NULL,
    OpeningBalance    DECIMAL(18,2) NOT NULL DEFAULT 0,
    TodayChargesRoom  DECIMAL(18,2) NOT NULL DEFAULT 0,
    TodayChargesFB    DECIMAL(18,2) NOT NULL DEFAULT 0,
    TodayChargesTax   DECIMAL(18,2) NOT NULL DEFAULT 0,
    TodayChargesOther DECIMAL(18,2) NOT NULL DEFAULT 0,
    TodayPayments     DECIMAL(18,2) NOT NULL DEFAULT 0,
    ClosingBalance    DECIMAL(18,2) NOT NULL DEFAULT 0,
    CreatedOn         DATETIME NOT NULL DEFAULT GETDATE(),
    CONSTRAINT UQ_FNB_FolioDate UNIQUE (FolioHeaderId, BusinessDate)
);
-- Written ONCE per night per folio by Night Audit SP
-- Next day: OpeningBalance = yesterday's ClosingBalance (single lookup)
```

---

### How These Tables Connect:

```
DURING THE DAY (receptionist posts a charge):

  Service Layer:
    1. INSERT INTO FolioChargers  (detail row, PostingDirection = 'D')
    2. UPDATE FolioBalance SET CurrentBalance += ChargeAmount  (one UPDATE)

  In-House List screen loads instantly:
    SELECT rm.RoomCode, r.GuestName, fb.CurrentBalance
    FROM FolioBalance fb
    JOIN FolioHeaders fh ON fh.Id = fb.FolioHeaderId
    JOIN Reservations r  ON r.Id = fh.ReservationId
    JOIN Rooms rm        ON rm.Id = r.RoomId
    WHERE r.PropertyId = 1
      AND r.ReservationStatusId IN (SELECT Id FROM ReservationStatus WHERE IsInHouse = 1)
    ORDER BY fb.CurrentBalance DESC
    -- Fast: reads FolioBalance (one row per folio), not FolioChargers

AT NIGHT AUDIT (midnight):

  Night Audit SP:
    1. POST room charges → FolioChargers + FolioBalance updated
    2. For each active folio:
       INSERT INTO FolioNightlyBalance:
         OpeningBalance = (SELECT ClosingBalance FROM FolioNightlyBalance
                           WHERE FolioHeaderId = @FolioHeaderId
                             AND BusinessDate = DATEADD(d,-1,@BusinessDate))
         TodayChargesRoom = SUM of DR Room charges for today only (small set)
         TodayChargesFB   = SUM of DR F&B charges for today only
         TodayChargesTax  = SUM of DR Tax charges for today only
         TodayPayments    = SUM of CR payments for today only
         ClosingBalance   = OpeningBalance + all today's DRs - all today's CRs
    3. Verify: SUM(ClosingBalance) across all active folios = GL A/R In-House
    4. If balanced → mark IsBalanced = 1 → roll date

NEXT MORNING (accountant opens Guest Ledger by date):

  Guest Ledger Report query:
    SELECT rm.RoomCode, r.ReservationNo, r.GuestName,
           fnb.OpeningBalance,
           fnb.TodayChargesRoom,
           fnb.TodayChargesFB,
           fnb.TodayChargesTax,
           fnb.TodayPayments,
           fnb.ClosingBalance
    FROM FolioNightlyBalance fnb
    JOIN FolioHeaders fh ON fh.Id = fnb.FolioHeaderId
    JOIN Reservations r  ON r.Id = fh.ReservationId
    JOIN Rooms rm        ON rm.Id = r.RoomId
    WHERE fnb.BusinessDate = @BusinessDate
      AND fnb.PropertyId = @PropertyId
    ORDER BY rm.RoomCode

    -- Fast: one row per folio in FolioNightlyBalance
    -- No scanning all of FolioChargers history
    -- Opening balance is a stored number, not recalculated
```

---

## What Was Correct in Files 14 & 15 — Confirmed

```
✓ Three-bucket concept (Transient / Advance Deposits / City Ledger) — CORRECT
✓ Opening → Movements → Closing format — CORRECT
✓ Reconciliation line to GL account — CORRECT
✓ DR/CR self-balancing for room transfers — CORRECT
✓ Folio vs In-House List vs Guest Ledger are three different things — CORRECT
✓ DayEnd_SummaryGuestLedger_M_Save is the foundation — CORRECT
✓ Night audit saves one summary row per day — CORRECT
```

## What Was Missing or Needs Improvement

```
✗ Charges column was lumped — must split: Room | F&B | Tax | Other
✗ Opening Balance SQL re-sums all history — need FolioNightlyBalance snapshot table
✗ Credit balance guests need a separate flag and subtotal
✗ High Balance Report not designed — must be built
✗ GM Dashboard not designed — must be built
✗ Night Audit blocked if ledger doesn't balance — not enforced in current design
✗ Tax separated from revenue in GL posting — not visible in current design
✗ City Ledger designed as concept but no screen or tables defined yet
```

---

## Summary: The Four Screens to Build

```
┌─────────────────────────────────────────────────────────────────────────────┐
│  SCREEN             │  WHO USES IT    │  TABLE BEHIND IT    │  WHEN         │
│  ───────────────────┼─────────────────┼─────────────────────┼─────────────  │
│  Management         │  GM             │  Dashboard query     │  Always       │
│  Dashboard          │                 │  (summary + alerts)  │  live         │
│  ───────────────────┼─────────────────┼─────────────────────┼─────────────  │
│  In-House List      │  Receptionist   │  FolioBalance        │  Always       │
│  (House List)       │  Cashier        │  (pre-calculated)    │  live         │
│  ───────────────────┼─────────────────┼─────────────────────┼─────────────  │
│  Guest Folio        │  Receptionist   │  FolioChargers       │  Per guest    │
│                     │  Guest          │  (all detail rows)   │  on demand    │
│  ───────────────────┼─────────────────┼─────────────────────┼─────────────  │
│  Guest Ledger       │  Night Auditor  │  FolioNightlyBalance │  After night  │
│  Balance Report     │  Accountant     │  (nightly snapshot)  │  audit only   │
└─────────────────────────────────────────────────────────────────────────────┘
```

**The rule:**
- Receptionist → uses In-House List (real-time FolioBalance)
- Accountant → uses Guest Ledger Balance Report (historical FolioNightlyBalance)
- Guest → sees their Folio (FolioChargers detail)
- GM → sees Dashboard (aggregate summary)

These are four different screens, four different data sources, four different purposes.

---

## The Simple Test: Is Your Design Correct?

Ask these three questions:

```
1. If I add up ALL guest closing balances from this report,
   does it equal the GL "A/R In-House Guests" account?
   → YES = Guest Ledger is correct
   → NO  = Something is wrong with your posting logic

2. If a receptionist wants to know "what does Room 305 currently owe?",
   can they find it in under 2 seconds without running a report?
   → YES = In-House List is correctly built (FolioBalance pre-calculated)
   → NO  = You are computing live — too slow for a busy front desk

3. If I look at yesterday's Guest Ledger report TODAY,
   does it show the SAME numbers as it showed yesterday?
   → YES = FolioNightlyBalance is capturing snapshots correctly
   → NO  = You are re-computing from FolioChargers live — backdated entries can change history
```

The last point is critical: **snapshot tables freeze history**. If you re-compute from FolioChargers every time, a backdate entry posted today can change what yesterday's report shows. That is an audit nightmare.

---

*File: 16_Guest_Ledger_Multi_Perspective_Review_And_Modern_Design.md*
*Created: 2026-03-13*
*Project: Scienter Hotel ERP — Guest Ledger Module*
