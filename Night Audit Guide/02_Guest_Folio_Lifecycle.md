# Guest Folio Lifecycle
## From Reservation to Check-Out to General Ledger

---

## What Is a Folio?

A **Folio** is the running bill for a guest stay. Every charge posted to a room
accumulates in the folio. At checkout, the folio is settled (paid) and closed.

Key tables:
- `FolioHeader` — one record per folio number per reservation
- `FolioChargers` — every individual charge line (room, F&B, laundry, etc.)
- `SettledFolios` — record created when a folio is paid and closed

---

## Lifecycle Diagram

```mermaid
flowchart TD
    A([Guest Makes Reservation]) --> B[ReservationHeaders record created]
    B --> C([Guest Arrives - Check In])
    C --> D[FolioHeader created\nFolio No assigned to reservation]

    D --> E{During Stay}

    E --> F[Room Charge\nPosted every night by Day-End\nDayEnd_CompleteDayEnd SP]
    E --> G[Extra Postings\nF&B, Laundry, Minibar, Spa\nPosting_InHouse_T_Save SP]
    E --> H[Advance Payment\nCash deposit collected\nAdvanceRequest tables]
    E --> I[Discount Applied\nOn specific line items\nFolioChargers_T_Save_Discount SP]
    E --> J[Rebate Posted\nCredit entry DRCR=C\nDirectRebate SP]
    E --> K[Tax Removal\nFor exempt guests\nSave_TaxRemoval SP]
    E --> L[Room Transfer\nCharges moved to another room\nFolio_T_RoomToRoomTransfer SP]
    E --> M[Folio Split\nSeparate folios by charge type\nFolioSplit_T_Update SP]

    F --> N[FolioChargers table\nAll charges accumulate here]
    G --> N
    H --> N
    I --> N
    J --> N
    K --> N
    L --> N
    M --> N

    N --> O([Guest Checks Out])
    O --> P[CalculateFolioChargersToBill SP\nComputes total balance]
    P --> Q{Folio Balance}

    Q -->|Balance > 0| R[Settlement Collected\nCash / Card / Company\nSave_Folio SP]
    Q -->|Advance covers balance| S[Apply Advance\nNet off against deposit]
    Q -->|Refund needed| T[Issue Refund\nCredit/Debit Note created]

    R --> U[SettledFolios record created\nFolioHeader marked settled]
    S --> U
    T --> U

    U --> V([Night Audit Runs])
    V --> W[DayEnd_SummaryGuestLedger_M_Save\nAggregates all daily postings]
    W --> X[GL_POSTING_COMMON_SP\nPosts to General Ledger]
    X --> Y([GL Entries Created\nRevenue / Liability / Cash accounts updated])
```

---

## Folio States

| State | Description | Table / Flag |
|-------|-------------|-------------|
| Open | Guest is in-house, charges accumulating | `FolioHeader` active |
| Split | Multiple folios for one reservation | Multiple `FolioHeader` records, same `ReservationHeaderId` |
| Settled | Folio paid and closed | `SettledFolios` record exists |
| Voided | Settled folio reversed | `VoidSettledFolios_T_Update` SP called |
| Transferred | Charges moved to another room | `FolioChargers.TransferRefFolioDetailID` set |

---

## Multiple Folios Per Reservation

A single reservation can have **multiple folios**. Common scenarios:

```
Reservation #1001 — Room 201
  ├── Folio 1 : Room charges       → Company pays
  ├── Folio 2 : Food & Beverage    → Guest pays personally
  └── Folio 3 : Laundry / Misc     → Guest pays personally
```

Managed by:
- `FolioSplit_T_Update` — auto-split by posting category
- `FolioNoExchange_T_Update` — manually reassign folio numbers
- `ChangeFolioNumber_T_Update` — move specific line items between folios

---

## Key Balance Calculation

The folio balance shown to the cashier comes from:

```
SP: CalculateFolioChargersToBill(@FolioNo, @ReservationHeaderId, @PropertyId)

Balance = SUM(FolioChargers.ChargeAmount WHERE DRCR='D')   -- all debits (charges)
        - SUM(FolioChargers.ChargeAmount WHERE DRCR='C')   -- all credits (rebates, discounts)
        - SUM(SettledFolios payments)                       -- any partial payments already made
```

---

## Group Folio (Multi-Room)

For group reservations, folios can be merged and settled as one:

```
Room 201 (Folio 1) ─┐
Room 202 (Folio 2) ─┤─── Merge_MultipleFolio SP ───► Master Folio
Room 203 (Folio 3) ─┘                                     │
                                                           ▼
                                              Save_Merged_MultipleFolio SP
                                              (Single payment for all rooms)
```
