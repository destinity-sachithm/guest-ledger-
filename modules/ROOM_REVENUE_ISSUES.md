# Room Revenue — Issues Analysis & Validation Points
**Version:** 1.0 | Date: 2026-03-23
**Author:** BA Agent + Architecture Agent
**Related PRD:** FR-02 (Room Revenue Validation)

---

## HOW ROOM REVENUE FLOWS

```
1. Rate Verification → DayEnd_T_VerifiedRoomRate (staging)
2. Night Audit runs → DayEnd_CompleteDayEnd SP
3. Calls → Reservation_T_FolioWisePostingBreakUp_Save
   → Calculates nightly room revenue per reservation
   → Inserts into FolioWisePostingBreakUp (AUTHORITATIVE source)
4. Posts room charges → FolioDetails (ChargeCodeID = room charge code, IsDirectRoomPosting=1)
5. Posts tax → FoliowiseTaxDetails (linked to FolioDetailID)
6. Summarizes → DayEnd_SummaryGuestLedger_M_Save
   → Inserts into DayEndSummaryGuestLedger (daily summary per reservation)
```

**Two sides to compare:**
- **GL Side (BreakUp):** FolioWisePostingBreakUp + FolioWisePostingBreakUpWiseTax = what GL thinks
- **FO Side (Folio):** FolioDetails + FoliowiseTaxDetails = what Front Office posted

If they don't match → ISSUE.

---

## TABLES INVOLVED

| Table | Role in Room Revenue | Key Columns |
|-------|---------------------|-------------|
| `FolioWisePostingBreakUp` | **GL source** — nightly calculated | ReservationHeaderId, Date, Amount, ChargeCodeId |
| `FolioWisePostingBreakUpWiseTax` | GL tax on breakup | ReservationHeaderId, ChargeDate, Amount, ChargeCodeId |
| `FolioDetails` + `FolioDetailsHistory` | **FO source** — actual posted charges | FolioHeaderID, RefDocNo, ChargeAmount, ChargeCodeID, IsDirectRoomPosting, DRCR |
| `FoliowiseTaxDetails` + `FoliowiseTaxDetailsHistory` | FO tax on folio charges | FolioDetailID, Amount, TaxID |
| `DayEndSummaryGuestLedger` | Daily summary (what system reports) | RoomRev, FnB, ExtraRev, ClosingBalance |
| `InhouseReservationHeaders` / `CheckedOutReservationHeaders` | Reservation master | Id, ReservationNo, Arrival, Departure, RoomId |
| `InHouseReservationDetails` / `CheckedOutReservationDetails` | Per-night reservation detail | ReservationHeaderId, RoomId, ReservationDate |
| `ChargeCodes` | Charge classification | Id, RevenueType (R=Room, F=FnB, E=Extra, D=Discount, A=Advance) |
| `Folio_TransferLog` | Room/folio transfer history | ReservationHeaderId, TransferFromRoomId, TransferToRoomId, TransferTotal |
| `RoomDetails` | Room info | Id, RoomCode, ConciderForOccupancy |

---

## KNOWN ISSUES — ROOM REVENUE

### CRITICAL (P0)

| # | Issue | Where | Impact |
|---|-------|-------|--------|
| RR-001 | **DayEnd recalculates ENTIRE stay nightly** (missing @IsAtDayend=1) | DayEnd_CompleteDayEnd | Slow night audit; mid-stay rate changes corrupt old nights |
| RR-002 | **Duplicate reservations in BreakUp loop** | DayEnd_CompleteDayEnd, lines 183-210 | Same reservation processed twice → room revenue DOUBLED |

### HIGH (P1)

| # | Issue | Where | Impact |
|---|-------|-------|--------|
| RR-003 | **GetLatestRoomIdByReservationHeaderId no TOP(1)** | UDF | After room transfer, wrong room returned — non-deterministic |
| RR-004 | **GetLatestReservationHeaderIdBYRoomId no TOP(1)** | UDF | Room transfer finds wrong reservation |
| RR-005 | **Room transfer missing PropertyId filter** | Folio_T_RoomToRoomTransfer | Multi-property: wrong room found |
| RR-006 | **Folio_U_CreateFolioHeaderIfNotExists always inserts** | SP | Duplicate folio headers created |
| RR-007 | **ChargeCodes.RevenueType not populated** | ChargeCodes table | Can't classify revenue; hardcoded ID lists required |
| RR-008 | **FolioDetails has no PK constraint** | Table schema | Duplicate rows possible; FK impossible |
| RR-009 | **Room transfer doesn't update future rates** | Folio_T_RoomToRoomTransfer | Nights after transfer post at old room's rate |

### MEDIUM (P2)

| # | Issue | Where | Impact |
|---|-------|-------|--------|
| RR-010 | **Discount modifies original charge row** (not separate row) | FolioChargers_T_Save_Discount | Can't track discount date; GL attribution wrong |
| RR-011 | **Tax removal is a flag, not a transaction** | Save_TaxRemoval | No date, no user, invisible in movements |
| RR-012 | **Void is hard DELETE** (no soft delete) | ExtraPostings_T_Void | No audit trail; reconciliation impossible |
| RR-013 | **Early departure with charges after departure date** | BreakUp calculation | System extends departure to cover late charges |

---

## VALIDATION RULES FOR ROOM REVENUE

| Rule | Check | Action |
|------|-------|--------|
| **VAL-RR-01** | BreakUp row exists for every in-house night | FLAG if missing |
| **VAL-RR-02** | No duplicate BreakUp rows for same (Reservation, Date) | FLAG + show both values |
| **VAL-RR-03** | BreakUp Amount matches FolioDetails room charge amount | FLAG if diff > ±0.50 |
| **VAL-RR-04** | Tax on BreakUp matches tax on FolioDetails | FLAG if diff > ±0.50 |
| **VAL-RR-05** | BreakUp Total (Amount + Tax) = DayEndSummaryGuestLedger.RoomRev | FLAG if diff > ±0.50 |
| **VAL-RR-06** | After room transfer, BreakUp uses new RoomId | FLAG if old RoomId found after transfer date |
| **VAL-RR-07** | Room rate matches contracted rate in ReservationHeaders | FLAG if diff > ±0.01 |
| **VAL-RR-08** | No reservation processed twice in DayEndSummary | FLAG if duplicate rows found |
| **VAL-RR-09** | Closing balance yesterday = Opening balance today | FLAG if diff > ±0.50 |

---

## SPs THAT AFFECT ROOM REVENUE

| SP | What it does | Risk |
|----|-------------|------|
| `DayEnd_CompleteDayEnd` | Master night audit — orchestrates everything | Duplicate processing (RR-002) |
| `Reservation_T_FolioWisePostingBreakUp_Save` | Calculates nightly breakup | Recalculates entire stay (RR-001) |
| `Folio_U_CreateFolioHeaderIfNotExists` | Creates folio at first posting | Always inserts (RR-006) |
| `Folio_T_RoomToRoomTransfer` | Moves folio between rooms | Missing PropertyId (RR-005), no rate update (RR-009) |
| `GetLatestRoomIdByReservationHeaderId` | Resolves current room | No TOP(1) (RR-003) |
| `GetLatestReservationHeaderIdBYRoomId` | Resolves current reservation | No TOP(1) (RR-004) |
| `DayEnd_SummaryGuestLedger_M_Save` | Summarizes daily ledger | Inherits issues from all above |
| `FolioChargers_T_Save_Discount` | Applies discount | Modifies original row (RR-010) |
| `Save_TaxRemoval` | Removes tax | Flag, not transaction (RR-011) |

---

## WHAT TO IMPLEMENT (FR-02 — Room Revenue Validation)

### Phase 1: Compare & Detect (what we do NOW)
For each reservation for a selected date:
1. Get **BreakUp values** (GL side): FolioWisePostingBreakUp + Tax
2. Get **Folio values** (FO side): FolioDetails (IsDirectRoomPosting=1, ChargeCodeID in room codes) + FoliowiseTaxDetails
3. Get **Summary values**: DayEndSummaryGuestLedger.RoomRev
4. Get **AI values**: DayEndSummaryGuestLedger_AiAgents.RoomRev
5. Compare all 4 → if any differ by > ±0.50 → FLAG with details

### Phase 2: Identify Root Cause (next step)
For each flagged reservation:
- Check if duplicate BreakUp rows exist
- Check if room transfer occurred (Folio_TransferLog)
- Check if OriginalRoomId differs from current RoomId
- Check if early departure with charges after departure
- Log the specific issue type

### Phase 3: Auto-Correct (future)
- Remove duplicate BreakUp rows (keep latest)
- Reallocate revenue after room transfer
- Recalculate tax where missing
