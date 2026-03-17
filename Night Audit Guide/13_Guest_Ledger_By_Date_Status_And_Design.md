# 13 — Guest Ledger: Date View, All Statuses, DR/CR Design & New Table

> Continuation from File 12.
> Covers: Room 306 post-transfer state · DR/CR handling in this codebase · Guest Ledger by selected date · Reservation-level (not checked-in) guests · Cancelled reservations · ReservationStatus levels · New table design · Complex full example

---

## Part 1 — Room 306 Guest Ledger AFTER Dinner Transfer

### Recap: Where We Left Off (File 11 Scenario)

Mr. Arjun Mendis checked in to **Room 306** for 2 nights.

| # | Date | Transaction | DR | CR |
|---|------|-------------|-----|-----|
| 1 | Day 0 | Advance Payment received | — | 10,000 |
| 2 | Day 1 | Room Charge Night 1 | 8,500 | — |
| 3 | Day 1 | Dinner at restaurant (posted to room) | 3,200 | — |
| 4 | Day 2 | Room Charge Night 2 | 8,500 | — |
| 5 | Day 2 | Laundry charge | 800 | — |
| 6 | Day 2 | **Dinner TRANSFERRED to Room 201** (Ms. Wijesinghe) | — | 3,200 ← transfer out |
| 7 | Day 2 | Final Settlement — cash | — | 17,600 |

### Room 306 Folio AFTER Transfer

```
═══════════════════════════════════════════════════════════════════
  GUEST FOLIO — Mr. Arjun Mendis                  Room: 306
  Reservation: RES-2024-00891          Check-In:  12-Mar-2026
  Check-Out: 14-Mar-2026               Folio No:  F-00341
═══════════════════════════════════════════════════════════════════

  Date         Description                         Debit    Credit
  ─────────────────────────────────────────────────────────────────
  12-Mar-2026  Advance Payment (RCP-00211)                10,000.00
  12-Mar-2026  Room Charge (Night 1)             8,500.00
  12-Mar-2026  Dinner — Main Restaurant          3,200.00
  13-Mar-2026  Room Charge (Night 2)             8,500.00
  13-Mar-2026  Laundry Service                     800.00
  13-Mar-2026  TRANSFER OUT → Rm 201 (Dinner)            3,200.00
               [Ref: FolioDetailID #4421 → #4502]
  14-Mar-2026  Final Settlement — Cash                   17,600.00
  ─────────────────────────────────────────────────────────────────
  TOTAL DEBITS                                   21,000.00
  TOTAL CREDITS                                           30,800.00
                                            Wait — let's recalculate
```

> **Correction — Let me show this properly:**

```
  TOTAL DEBITS:
    Room Charge ×2 nights:   17,000.00
    Dinner:                   3,200.00
    Laundry:                    800.00
    ─────────────────────────────────
    Gross Debits:            21,000.00

  TOTAL CREDITS:
    Advance:                 10,000.00
    Transfer Out (dinner):    3,200.00
    Final Settlement:         7,800.00  ← only needed to cover the rest
    ─────────────────────────────────
    Gross Credits:           21,000.00

  BALANCE:                       0.00  ✓ ZERO BALANCE — checked out clean
```

> **What happened:** The dinner 3,200 was posted to Room 306 (DR), then transferred OUT to Room 201 (CR on 306). The advance of 10,000 was applied first. The remaining 7,800 was paid at checkout. Room 306 balance = 0.

### How Room 201 (Ms. Wijesinghe) Sees This

```
  13-Mar-2026  TRANSFER IN ← Rm 306 (Dinner)     3,200.00
               [Ref: TransferRefFolioDetailID #4421]
```

Room 201 now OWES 3,200 extra. She must pay it at her own checkout.

### The TransferRefFolioDetailID Link (from Folio.cs)

```csharp
// Folio.cs line 56
public int TransferRefFolioDetailID { get; set; }
// This creates the audit trail:
// FolioChargers[4502].TransferRefFolioDetailID = 4421  (incoming on 201 refs original on 306)
// FolioChargers[4421].TransfredFolioDetailId  = 4502  (outgoing on 306 refs new on 201)
```

---

## Part 2 — DR/CR Handling in Your System

### Current Reality (What We Found in the Code)

**`Posting.cs` line 51:**
```csharp
public char DRCR { get; set; }  // ← EXISTS in the domain model
```

**`PostingEntry.cs` — Regular Posting to SP:**
```csharp
// DRCR is NEVER passed to Posting_InHouse_T_Save SP
// The stored procedure infers direction from @BillTypeId or @PostingCategoryId
```

**`DebitAndCreditNotesEntry.cs` line 187:**
```csharp
sqlParameters.Add(new SqlParameters { DataType = DataType.String,
    Name = "@CRDR",           // ← note: reversed to CRDR!
    Value = debitAndCreditNotes.DRCR });
// Only credit/debit notes explicitly send DRCR to a SP
```

**`FolioEntry.cs` — Room Transfer / Split:**
```csharp
// No DRCR parameter anywhere in RoomToRoomTransfer()
// The SP creates both sides implicitly based on transfer direction
```

### What This Means

Your system determines DR/CR **implicitly** through the transaction type:

| Transaction Type | Direction | How SP Knows |
|-----------------|-----------|--------------|
| Room Charge (night audit) | DR | PostingTypeId = ROOM_CHARGE |
| Extra Posting (F&B/Laundry) | DR | ExtraPostingType |
| Advance Payment | CR | Advance_Payment_T_Save SP |
| Settlement / Payment | CR | BillPaymentView submitted |
| Rebate | CR | IsRebate = true |
| Transfer OUT | CR | RoomToRoomTransfer SP (source side) |
| Transfer IN | DR | RoomToRoomTransfer SP (destination side) |
| Cancellation Charge | DR | CancelReservation SP |

### The Problem

Without explicit DR/CR in FolioChargers:
1. You **cannot** sum a running balance directly from the table
2. Every query must JOIN to PostingType to know the sign
3. Guest Ledger reports are complex multi-JOIN queries
4. Transfer lines can be misinterpreted

### Recommended Fix — Add Explicit DR/CR

```sql
-- Add to FolioChargers table:
ALTER TABLE FolioChargers
ADD DRCR CHAR(1) NOT NULL DEFAULT 'D'  -- 'D' = Debit, 'C' = Credit
    CHECK (DRCR IN ('D', 'C'));

-- Running balance becomes trivial:
SELECT
    SUM(CASE WHEN DRCR = 'D' THEN ChargeAmount ELSE 0 END) -
    SUM(CASE WHEN DRCR = 'C' THEN ChargeAmount ELSE 0 END) AS Balance
FROM FolioChargers
WHERE FolioHeaderID = @FolioId;
```

---

## Part 3 — Guest Ledger When You Select a Date

### What "Guest Ledger by Date" Means

When a manager selects **12-Mar-2026** as the business date, the Guest Ledger should show **every active financial obligation** as of that date — regardless of reservation status.

### What Modern PMS Systems Show

```
════════════════════════════════════════════════════════════════════
  GUEST LEDGER REPORT — Business Date: 12-Mar-2026
  Property: Grand Ocean Hotel
════════════════════════════════════════════════════════════════════

  SECTION A: IN-HOUSE GUESTS (Checked In, Not Yet Departed)
  ──────────────────────────────────────────────────────────
  Room  Reservation  Guest Name         Charges   Payments   Balance
  101   RES-00891    Arjun Mendis       21,000     10,000     11,000  ← will pay at CO
  205   RES-00892    Priya Fernando      8,500      8,500          0
  306   RES-00893    Kamal Perera       17,000          0     17,000  ← no advance
  ──────────────────────────────────────────────────────────
  SECTION A TOTAL                       46,500     18,500     28,000

  SECTION B: ADVANCE DEPOSITS (Reserved, Not Yet Checked In)
  ──────────────────────────────────────────────────────────
  Room  Reservation  Guest Name         Advance   For Dates   Balance
  401   RES-00950    Nimal Silva        15,000    14-18 Mar   -15,000 ← CREDIT (liability)
  502   RES-00951    Dilhan Jayasekara  10,000    15-17 Mar   -10,000
  ──────────────────────────────────────────────────────────
  SECTION B TOTAL (Hotel Owes These Guests)               -25,000

  SECTION C: CANCELLATIONS WITH OUTSTANDING ADVANCE
  ──────────────────────────────────────────────────
  Reservation  Guest Name         Status      Advance  Refunded  Owed Back
  RES-00880    Anoma Wickrama      CANCELLED    5,000     3,000     2,000 ← still owes
  ──────────────────────────────────────────────────────────
  SECTION C TOTAL (Hotel Owes Refunds)                    -2,000

  SECTION D: NO-SHOWS WITH ADVANCE (Charge Applied)
  ──────────────────────────────────────────────────
  Reservation  Guest Name         Advance  NS Charge  Net Owed
  RES-00875    Saman Kumara        8,000     2,000      6,000 ← refund balance
  ──────────────────────────────────────────────────────────
  SECTION D TOTAL                                         6,000

════════════════════════════════════════════════════════════════════
  GRAND TOTAL NET BALANCE OF HOTEL:
  In-House Balances (A):            +28,000  (guests owe hotel)
  Advance Deposits (B):             -25,000  (hotel owes guests)
  Cancelled Refunds Due (C):         -2,000  (hotel owes guests)
  No-Show Net Positions (D):         +6,000  (advance partially kept)
  ───────────────────────────────────────────
  NET GUEST LEDGER POSITION:         +7,000
════════════════════════════════════════════════════════════════════
```

---

## Part 4 — Reservation Status Levels & Guest Ledger Treatment

### Your System's ReservationStatus Table

```csharp
// ReservationStatus.cs — domain model
public class ReservationStatus : BaseModel
{
    public int Id { get; set; }
    public string Name { get; set; }          // e.g., "RESERVED", "IN-HOUSE"
    public string Colour { get; set; }        // UI color code
    public bool IsAllocationRequired { get; set; }   // needs a room assigned
    public bool IsApplicableToOccupancy { get; set; } // counts toward occupancy %
    public bool IsActive { get; set; }
    public int SequenceId { get; set; }
    public bool IsAllowInMakeReservation { get; set; }
}
```

The IDs are database-driven (found ID 1015 = RESERVED in reporting code). Typical setup:

### All Status Levels and Guest Ledger Handling

```
┌─────────────────────────────────────────────────────────────────────────────────┐
│  STATUS           │ On Ledger? │ Section    │ Shows What                        │
├─────────────────────────────────────────────────────────────────────────────────┤
│ TENTATIVE         │ NO         │ —          │ No financial commitment yet        │
│                   │            │            │ (unless advance received)          │
├─────────────────────────────────────────────────────────────────────────────────┤
│ RESERVED          │ YES*       │ Advance    │ ONLY if advance payment exists     │
│ (Confirmed,       │            │ Deposits   │ Shows as CREDIT (hotel owes guest) │
│  not yet arrived) │            │            │ * No advance = not on ledger       │
├─────────────────────────────────────────────────────────────────────────────────┤
│ DUE-IN            │ YES*       │ Advance    │ Same as RESERVED                   │
│ (Arrives today)   │            │ Deposits   │ Advance visible, room being prep'd │
├─────────────────────────────────────────────────────────────────────────────────┤
│ IN-HOUSE          │ YES        │ In-House   │ ALL charges + advances + payments  │
│ (Checked In)      │            │ Guests     │ Running balance shown              │
├─────────────────────────────────────────────────────────────────────────────────┤
│ DUE-OUT           │ YES        │ In-House   │ Same as IN-HOUSE                   │
│ (Departs today)   │            │ Guests     │ Highlighted — action needed today  │
├─────────────────────────────────────────────────────────────────────────────────┤
│ CHECKED-OUT       │ YES*       │ Departed   │ ONLY if balance ≠ 0                │
│                   │            │ (City Ldgr)│ Zero balance → OFF the guest ledger│
│                   │            │            │ Outstanding → moves to City Ledger  │
├─────────────────────────────────────────────────────────────────────────────────┤
│ CANCELLED         │ YES*       │ Advance    │ ONLY if advance not fully refunded │
│                   │            │ Deposits   │ Cancellation charge → shows as DR  │
│                   │            │            │ Net refund owed → shows as CR      │
├─────────────────────────────────────────────────────────────────────────────────┤
│ NO-SHOW           │ YES*       │ Advance    │ Advance received vs NS charge      │
│                   │            │ Deposits   │ Remainder owed back = CR balance   │
├─────────────────────────────────────────────────────────────────────────────────┤
│ EARLY DEPARTURE   │ YES        │ In-House   │ Early departure charge applied     │
│ (special CO)      │            │ → Departed │ Then moves to Checked-Out rules    │
└─────────────────────────────────────────────────────────────────────────────────┘

* = conditional on whether a financial balance exists
```

### Decision Logic (SQL Pattern)

```sql
-- Which reservations appear on the Guest Ledger for a given business date?
SELECT r.ReservationId, r.GuestName, r.RoomNo, rs.Name AS Status
FROM Reservations r
JOIN ReservationStatus rs ON rs.Id = r.ReservationStatusId
WHERE r.PropertyId = @PropertyId
  AND (
    -- IN-HOUSE: always show
    rs.IsApplicableToOccupancy = 1  -- IN-HOUSE / DUE-OUT = count for occupancy

    -- RESERVED/DUE-IN: only show if advance exists
    OR (r.ReservationStatusId IN (SELECT Id FROM ReservationStatus WHERE Name IN ('RESERVED','DUE-IN','TENTATIVE'))
        AND EXISTS (SELECT 1 FROM AdvancePayments ap
                    WHERE ap.ReservationId = r.ReservationId AND ap.IsActive = 1))

    -- CANCELLED/NO-SHOW: only show if net advance balance != 0
    OR (r.ReservationStatusId IN (SELECT Id FROM ReservationStatus WHERE Name IN ('CANCELLED','NO-SHOW'))
        AND (SELECT ISNULL(SUM(ap.Amount),0) - ISNULL(SUM(apr.Amount),0)
             FROM AdvancePayments ap
             LEFT JOIN AdvanceRefunds apr ON apr.AdvancePaymentId = ap.Id
             WHERE ap.ReservationId = r.ReservationId) <> 0)

    -- CHECKED-OUT: only show if folio balance != 0 (went to city ledger)
    OR (rs.Name = 'CHECKED-OUT'
        AND (SELECT ISNULL(SUM(CASE WHEN DRCR='D' THEN ChargeAmount ELSE -ChargeAmount END),0)
             FROM FolioChargers fc
             JOIN FolioHeaders fh ON fh.Id = fc.FolioHeaderId
             WHERE fh.ReservationId = r.ReservationId) <> 0)
  );
```

---

## Part 5 — New Table Design for Guest Ledger

### Current Problem

Your current system has no single "Guest Ledger" table. To show the ledger you must:
1. JOIN FolioChargers + FolioHeaders (for room charges, extras)
2. JOIN AdvancePayments (for advance credits)
3. JOIN ExtraPostings + ExtraPostingDetails (for POS items)
4. JOIN SettledFolios (for final payments)
5. Derive DR/CR from PostingTypeId
6. Handle transfers via TransferRefFolioDetailID
7. Calculate balance at the application layer

This is fragile and slow.

### Proposed New Table: `GuestLedgerEntry`

```sql
CREATE TABLE GuestLedgerEntry (
    -- Primary Key
    Id                      BIGINT IDENTITY(1,1) PRIMARY KEY,

    -- Property & Multi-Tenant
    PropertyId              INT NOT NULL,

    -- Reservation & Folio Context
    ReservationId           INT NOT NULL,
    FolioHeaderId           INT NULL,           -- NULL for advance-only entries
    FolioDetailId           INT NULL,           -- links to FolioChargers.Id

    -- Date Information
    BusinessDate            DATE NOT NULL,      -- the audit date (night audit date)
    TransactionDateTime     DATETIME NOT NULL,  -- actual clock time of posting

    -- Transaction Details
    Description             NVARCHAR(200) NOT NULL,
    ChargeCodeId            INT NULL,           -- FK to ChargeCodes
    PostingTypeId           INT NULL,           -- FK to PostingTypes

    -- THE KEY CHANGE: Explicit DR/CR
    DRCR                    CHAR(1) NOT NULL CHECK (DRCR IN ('D','C')),
    Amount                  DECIMAL(18,2) NOT NULL CHECK (Amount >= 0),

    -- Convenience: denormalized running balance per folio
    RunningBalance          DECIMAL(18,2) NOT NULL,  -- calculated at insert

    -- Transaction Classification
    TransactionType         VARCHAR(30) NOT NULL,
    -- Values: ROOM_CHARGE | EXTRA_POSTING | ADVANCE | ADVANCE_REFUND |
    --         PAYMENT | REBATE | DISCOUNT | TRANSFER_IN | TRANSFER_OUT |
    --         CANCELLATION_CHARGE | NO_SHOW_CHARGE | EARLY_DEPARTURE_CHARGE

    -- Ledger Section (for report grouping)
    LedgerSection           VARCHAR(20) NOT NULL,
    -- Values: IN_HOUSE | ADVANCE_DEPOSITS | CITY_LEDGER | CANCELLED

    -- Reservation Status at Time of Transaction
    ReservationStatusId     INT NOT NULL,       -- FK to ReservationStatus
    ReservationStatusName   VARCHAR(50) NOT NULL,  -- denormalized for speed

    -- Transfer Audit Trail
    TransferRefEntryId      BIGINT NULL,        -- FK to GuestLedgerEntry.Id (self-ref)
    SourceReservationId     INT NULL,           -- for TRANSFER_IN: who sent it
    TargetReservationId     INT NULL,           -- for TRANSFER_OUT: who received it

    -- Void / Reversal
    IsVoided                BIT NOT NULL DEFAULT 0,
    VoidedBy                INT NULL,           -- FK to Users
    VoidedOn                DATETIME NULL,
    VoidRefEntryId          BIGINT NULL,        -- the void entry that reverses this

    -- Audit
    CreatedBy               INT NOT NULL,
    CreatedOn               DATETIME NOT NULL DEFAULT GETDATE(),

    -- Constraints
    CONSTRAINT FK_GLE_Reservation  FOREIGN KEY (ReservationId)  REFERENCES Reservations(Id),
    CONSTRAINT FK_GLE_FolioHeader  FOREIGN KEY (FolioHeaderId)  REFERENCES FolioHeaders(Id),
    CONSTRAINT FK_GLE_Status       FOREIGN KEY (ReservationStatusId) REFERENCES ReservationStatus(Id)
);

-- Indexes for performance
CREATE NONCLUSTERED INDEX IX_GLE_BusinessDate_Property
    ON GuestLedgerEntry (BusinessDate, PropertyId) INCLUDE (LedgerSection, Amount, DRCR);

CREATE NONCLUSTERED INDEX IX_GLE_Reservation
    ON GuestLedgerEntry (ReservationId, BusinessDate);

CREATE NONCLUSTERED INDEX IX_GLE_FolioHeader
    ON GuestLedgerEntry (FolioHeaderId, BusinessDate);
```

### Companion View for Easy Reporting

```sql
CREATE VIEW vw_GuestLedger AS
SELECT
    gle.Id,
    gle.PropertyId,
    gle.BusinessDate,
    r.ReservationNo,
    r.GuestName,
    rm.RoomCode,
    gle.Description,
    gle.TransactionType,
    gle.LedgerSection,
    CASE WHEN gle.DRCR = 'D' THEN gle.Amount ELSE 0 END AS Debit,
    CASE WHEN gle.DRCR = 'C' THEN gle.Amount ELSE 0 END AS Credit,
    gle.RunningBalance,
    gle.ReservationStatusName,
    gle.IsVoided
FROM GuestLedgerEntry gle
JOIN Reservations r ON r.Id = gle.ReservationId
LEFT JOIN Rooms rm ON rm.Id = r.RoomId
WHERE gle.IsVoided = 0;
```

### Stored Procedure Pattern: Balance Retrieval

```sql
CREATE PROCEDURE GuestLedger_Balance_By_Date
    @PropertyId     INT,
    @BusinessDate   DATE
AS
BEGIN
    -- Section A: In-House
    SELECT
        'IN_HOUSE' AS Section,
        r.ReservationNo,
        r.GuestName,
        rm.RoomCode,
        SUM(CASE WHEN DRCR='D' THEN Amount ELSE 0 END) AS TotalDebits,
        SUM(CASE WHEN DRCR='C' THEN Amount ELSE 0 END) AS TotalCredits,
        SUM(CASE WHEN DRCR='D' THEN Amount ELSE -Amount END) AS Balance
    FROM GuestLedgerEntry gle
    JOIN Reservations r ON r.Id = gle.ReservationId
    JOIN Rooms rm ON rm.Id = r.RoomId
    WHERE gle.PropertyId = @PropertyId
      AND gle.BusinessDate <= @BusinessDate
      AND gle.LedgerSection = 'IN_HOUSE'
      AND gle.IsVoided = 0
    GROUP BY r.ReservationNo, r.GuestName, rm.RoomCode
    HAVING SUM(CASE WHEN DRCR='D' THEN Amount ELSE -Amount END) <> 0

    UNION ALL

    -- Section B: Advance Deposits
    SELECT
        'ADVANCE_DEPOSITS' AS Section,
        r.ReservationNo,
        r.GuestName,
        NULL AS RoomCode,
        SUM(CASE WHEN DRCR='D' THEN Amount ELSE 0 END),
        SUM(CASE WHEN DRCR='C' THEN Amount ELSE 0 END),
        SUM(CASE WHEN DRCR='D' THEN Amount ELSE -Amount END)
    FROM GuestLedgerEntry gle
    JOIN Reservations r ON r.Id = gle.ReservationId
    WHERE gle.PropertyId = @PropertyId
      AND gle.BusinessDate <= @BusinessDate
      AND gle.LedgerSection = 'ADVANCE_DEPOSITS'
      AND gle.IsVoided = 0
    GROUP BY r.ReservationNo, r.GuestName
    HAVING SUM(CASE WHEN DRCR='D' THEN Amount ELSE -Amount END) <> 0;
END
```

---

## Part 6 — Complex Full Example with New Table

### Scenario: 3 Guests, All Statuses, One Business Date

**Business Date: 12-Mar-2026**
**Property: Grand Ocean Hotel**

#### Setup:
- **RES-1001**: Mr. Arjun Mendis — IN-HOUSE, Room 306 (transferred dinner to Room 201)
- **RES-1002**: Ms. Nimal Silva — RESERVED (not arrived yet), advance paid
- **RES-1003**: Mr. Kamal Perera — CANCELLED, advance partially refunded
- **RES-1004**: Ms. Anoma Wickrama — IN-HOUSE, Room 201 (received Arjun's dinner)

### GuestLedgerEntry Table Data

```
Id | PropId | ResId | FolioHdrId | BusinessDate | Description                    | DRCR | Amount   | RunBal    | TxnType          | Section          | StatusName
───┼────────┼───────┼────────────┼──────────────┼────────────────────────────────┼──────┼──────────┼───────────┼──────────────────┼──────────────────┼───────────
 1 |      1 |  1001 |        341 | 11-Mar-2026  | Advance Payment                | C    | 10,000   | -10,000   | ADVANCE          | IN_HOUSE         | RESERVED
 2 |      1 |  1001 |        341 | 12-Mar-2026  | Room Charge Night 1 (Rm 306)   | D    |  8,500   |  -1,500   | ROOM_CHARGE      | IN_HOUSE         | IN-HOUSE
 3 |      1 |  1001 |        341 | 12-Mar-2026  | Dinner — Main Restaurant       | D    |  3,200   |   1,700   | EXTRA_POSTING    | IN_HOUSE         | IN-HOUSE
 4 |      1 |  1001 |        341 | 12-Mar-2026  | Transfer OUT → RES-1004 (Din.) | C    |  3,200   |  -1,500   | TRANSFER_OUT     | IN_HOUSE         | IN-HOUSE
 5 |      1 |  1001 |        341 | 13-Mar-2026  | Room Charge Night 2 (Rm 306)   | D    |  8,500   |   7,000   | ROOM_CHARGE      | IN_HOUSE         | IN-HOUSE
 6 |      1 |  1001 |        341 | 13-Mar-2026  | Laundry Service                | D    |    800   |   7,800   | EXTRA_POSTING    | IN_HOUSE         | IN-HOUSE
 7 |      1 |  1001 |        341 | 14-Mar-2026  | Final Settlement — Cash        | C    |  7,800   |       0   | PAYMENT          | IN_HOUSE         | CHECKED-OUT

─ RES-1001 Balance at checkout: 0.00 ✓ (moves OFF ledger)

 8 |      1 |  1002 |       NULL | 10-Mar-2026  | Advance Deposit (pre-arrival)  | C    | 15,000   | -15,000   | ADVANCE          | ADVANCE_DEPOSITS | RESERVED
   (Ms. Nimal Silva hasn't arrived yet — in RESERVED status, only advance shows)

 9 |      1 |  1003 |       NULL | 05-Mar-2026  | Advance Deposit (now cancelled)| C    |  5,000   |  -5,000   | ADVANCE          | CANCELLED        | RESERVED
10 |      1 |  1003 |       NULL | 08-Mar-2026  | Cancellation Charge (policy)   | D    |  2,000   |  -3,000   | CANCELLATION_CHG | CANCELLED        | CANCELLED
11 |      1 |  1003 |       NULL | 10-Mar-2026  | Partial Refund issued          | D    |  3,000   |       0   | ADVANCE_REFUND   | CANCELLED        | CANCELLED
   (Net = 0: 5,000 advance - 2,000 cancel charge - 3,000 refunded = 0 → OFF ledger)

   Wait — the refund is a payment OUT to guest, so it should be DR on hotel side:

   Advance received    = CR 5,000 (hotel received money)
   Cancellation charge = DR 2,000 (hotel earns this)
   Refund issued       = DR 3,000 (hotel pays back 3,000)
   NET = -5,000 + 2,000 + 3,000 = 0 ✓ ZERO — no longer on ledger

12 |      1 |  1004 |        342 | 12-Mar-2026  | Room Charge Night 1 (Rm 201)   | D    |  8,500   |   8,500   | ROOM_CHARGE      | IN_HOUSE         | IN-HOUSE
13 |      1 |  1004 |        342 | 12-Mar-2026  | Transfer IN ← RES-1001 (Din.)  | D    |  3,200   |  11,700   | TRANSFER_IN      | IN_HOUSE         | IN-HOUSE
```

### How the Guest Ledger Report Looks for 12-Mar-2026

```
════════════════════════════════════════════════════════════════════════
  GUEST LEDGER — Business Date: 12-Mar-2026    Property: Grand Ocean
════════════════════════════════════════════════════════════════════════

  SECTION A: IN-HOUSE GUESTS
  ──────────────────────────────────────────────────────────────────
  Room  Reservation  Guest                 Debit    Credit   Balance
  306   RES-1001     Mr. Arjun Mendis     21,000   21,000     0.00   ← checked out clean
  201   RES-1004     Ms. Anoma Wickrama   11,700        0    11,700  ← still in-house

  Note: RES-1001 shows on THIS day's ledger because the checkout happened
        on 14-Mar-2026, not 12-Mar. On 12-Mar his RUNNING balance is:
        -10,000 (advance) + 8,500 (night 1) + 3,200 (dinner) - 3,200 (transfer out) = -1,500
        He is still in credit territory — advance covers more than night 1 cost.

  IN-HOUSE TOTAL                                                10,200

  SECTION B: ADVANCE DEPOSITS (RESERVED — NOT YET ARRIVED)
  ──────────────────────────────────────────────────────────────────
  Arrival  Reservation  Guest              Advance    Status
  14-Mar   RES-1002     Ms. Nimal Silva    15,000    RESERVED

  ADVANCE DEPOSITS TOTAL                  15,000 (hotel owes this)

  SECTION C: CANCELLATIONS WITH BALANCE
  ──────────────────────────────────────────────────────────────────
  [NONE — RES-1003 was fully resolved to zero balance]

════════════════════════════════════════════════════════════════════════
  SUMMARY
  In-House Balance:             +10,200  (guests owe hotel)
  Advance Deposits:             -15,000  (hotel owes arriving guests)
  Outstanding Cancellations:          0
  ─────────────────────────────────────
  NET GUEST LEDGER:              -4,800  (hotel is net liability position)
════════════════════════════════════════════════════════════════════════
```

---

## Part 7 — How to Populate GuestLedgerEntry (Integration Points)

### Where to Insert Records

```
┌──────────────────────────────────────────────────────────────────────────┐
│  Event                    │ SP to Modify           │ Entry Created        │
├──────────────────────────────────────────────────────────────────────────┤
│ Advance Payment saved     │ Advance_Payment_T_Save  │ ADVANCE / CR        │
│ Advance Refunded          │ Advance_Payment_        │ ADVANCE_REFUND / DR │
│                           │ Cancellation_T_Save     │                      │
│ Night Audit Room Charge   │ Night audit Step 2 SP   │ ROOM_CHARGE / DR    │
│ Extra Posting (F&B etc)   │ Posting_InHouse_T_Save  │ EXTRA_POSTING / DR  │
│ Rebate Posted             │ Posting_InHouse_T_Save  │ REBATE / CR         │
│ Discount Applied          │ FolioDiscount SP        │ DISCOUNT / CR       │
│ Room Transfer OUT         │ RoomToRoomTransfer SP   │ TRANSFER_OUT / CR   │
│ Room Transfer IN          │ RoomToRoomTransfer SP   │ TRANSFER_IN / DR    │
│ Bill Settlement           │ SaveBill SP             │ PAYMENT / CR        │
│ Cancellation              │ CancelReservation_M_    │ CANCELLATION_CHG /  │
│                           │ Save                    │ DR (if charge)      │
│ No-Show Processing        │ Night audit No-Show SP  │ NO_SHOW_CHARGE / DR │
│ Early Departure           │ EarlyDeparture SP       │ EARLY_DEPARTURE / DR│
└──────────────────────────────────────────────────────────────────────────┘
```

### Running Balance Calculation at Insert

```sql
-- In each SP that inserts a GuestLedgerEntry:
DECLARE @PrevBalance DECIMAL(18,2);
SELECT @PrevBalance = ISNULL(
    (SELECT TOP 1 RunningBalance
     FROM GuestLedgerEntry
     WHERE FolioHeaderId = @FolioHeaderId
       AND IsVoided = 0
     ORDER BY Id DESC),
    0
);

DECLARE @NewBalance DECIMAL(18,2) =
    CASE WHEN @DRCR = 'D' THEN @PrevBalance + @Amount
         ELSE @PrevBalance - @Amount
    END;

INSERT INTO GuestLedgerEntry (..., DRCR, Amount, RunningBalance, ...)
VALUES (..., @DRCR, @Amount, @NewBalance, ...);
```

---

## Part 8 — Handling RESERVED Guests (Not Yet Checked In)

### Current System Behavior

Currently, RESERVED guests with advances are stored in:
- `AdvancePayments` table (advance deposit)
- The advance is linked to `ReservationId` but NOT to any `FolioHeaderId`

No folio exists until check-in. So in the current system, you **cannot** see pre-arrival advances in the guest ledger without a specific advance payments report.

### What Should Happen (Best Practice)

```
Reservation Created → No financial entry
    ↓
Advance Received → GuestLedgerEntry (ADVANCE / CR / LedgerSection=ADVANCE_DEPOSITS)
    ↓
Guest Checks In → Entry updated: LedgerSection changes ADVANCE_DEPOSITS → IN_HOUSE
                  FolioHeaderId populated (folio created at check-in)
    ↓
Stay Proceeds → All charges added as IN_HOUSE entries
    ↓
At Checkout → Advance applied (DR to consume the CR), payment clears balance
```

### SQL: Move Advance from ADVANCE_DEPOSITS to IN_HOUSE at Check-In

```sql
-- Called by CheckIn SP after folio header created
UPDATE GuestLedgerEntry
SET LedgerSection = 'IN_HOUSE',
    FolioHeaderId = @NewFolioHeaderId,
    ReservationStatusId = @InHouseStatusId,
    ReservationStatusName = 'IN-HOUSE'
WHERE ReservationId = @ReservationId
  AND LedgerSection = 'ADVANCE_DEPOSITS'
  AND TransactionType IN ('ADVANCE');
```

---

## Part 9 — Cancelled Reservations on Guest Ledger

### Three Cases

```
CASE 1: Cancelled with FULL refund
  Advance CR  5,000  →  Refund DR  5,000  =  Balance 0
  Result: NOT on guest ledger (zero balance)

CASE 2: Cancelled with PARTIAL refund + cancellation charge
  Advance CR  5,000
  Cancel Chg DR  2,000  (hotel keeps this as revenue)
  Refund DR   3,000  (hotel pays back this)
  Balance = -5,000 + 2,000 + 3,000 = 0
  Result: NOT on guest ledger (zero balance — hotel kept 2,000 as revenue)

CASE 3: Cancelled with advance NOT refunded yet (still outstanding)
  Advance CR  5,000
  Cancel Chg DR  2,000
  Refund: NONE yet
  Balance = -5,000 + 2,000 = -3,000  ← hotel OWES 3,000 back
  Result: ON guest ledger as CANCELLED section with -3,000 credit balance
```

### Important: Cancellation Revenue is NOT on Guest Ledger

The cancellation charge (DR 2,000 in Case 2/3) is REVENUE — it goes to the **General Ledger** (P&L), not the Guest Ledger. The Guest Ledger only tracks the advance deposit liability.

---

## Part 10 — Mermaid: Full Status Flow and Ledger Impact

```mermaid
stateDiagram-v2
    [*] --> TENTATIVE : Make Reservation
    TENTATIVE --> RESERVED : Confirm Booking
    RESERVED --> DUE_IN : Arrival Date = Today
    DUE_IN --> IN_HOUSE : Check-In Performed
    IN_HOUSE --> DUE_OUT : Departure Date = Today
    DUE_OUT --> CHECKED_OUT : Check-Out Performed
    CHECKED_OUT --> [*] : Balance = 0

    RESERVED --> CANCELLED : Guest Cancels
    DUE_IN --> CANCELLED : Guest Cancels (late)
    DUE_IN --> NO_SHOW : Guest Doesn't Arrive
    IN_HOUSE --> CHECKED_OUT : Early Departure

    TENTATIVE --> CANCELLED : Cancelled before confirm
    NO_SHOW --> [*] : NS charge processed
    CANCELLED --> [*] : Advance fully resolved

    note right of RESERVED
        Ledger: ADVANCE_DEPOSITS section
        Only if advance payment exists
    end note

    note right of IN_HOUSE
        Ledger: IN_HOUSE section
        All charges + payments visible
    end note

    note right of CHECKED_OUT
        Ledger: OFF if balance = 0
        City Ledger if balance != 0
    end note

    note right of CANCELLED
        Ledger: CANCELLED section
        Only if refund still pending
    end note
```

---

## Part 11 — Summary: What to Build

### Phase 1 (Minimum Viable)
1. Create `GuestLedgerEntry` table (schema above)
2. Add `DRCR CHAR(1)` to FolioChargers table
3. Populate via existing SPs (insert into GuestLedgerEntry at same time as FolioChargers)
4. Build `GuestLedger_Balance_By_Date` SP
5. Build UI: date picker → call SP → show 4 sections (In-House, Advances, Cancelled, Departed)

### Phase 2 (Full Implementation)
6. RunningBalance updated in real-time
7. Void/reversal support
8. Transfer audit trail via `TransferRefEntryId`
9. Multi-property ledger (filter by PropertyId)
10. Night audit verification: `SUM(ALL DR) = SUM(ALL CR)` per business date

### Phase 3 (Advanced)
11. Ageing report: how long have city ledger balances been outstanding
12. Advance deposit aging: who hasn't arrived but paid advance long ago
13. Automatic reconciliation vs. GL posting amounts

---

## Quick Reference: DR/CR Rules

```
INCREASES guest balance (what guest OWES):     → DEBIT  (D)
  Room charges, F&B, laundry, transfers IN, late checkout, cancellation charge

DECREASES guest balance (what hotel OWES):     → CREDIT (C)
  Advance payments, cash payments, credit card settlements,
  rebates, discounts, complimentary, transfers OUT, advance refunds

At CHECKOUT: Balance must = 0
  Total DEBITS = Total CREDITS
```

---

*File: 13_Guest_Ledger_By_Date_Status_And_Design.md*
*Created: 2026-03-12*
*Project: Scienter Hotel ERP — Front Office Guest Ledger Module*
