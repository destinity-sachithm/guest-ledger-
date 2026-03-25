# FolioDetails — Complete Impact Analysis
**Version:** 1.0 | Date: 2026-03-23
**Author:** BA Agent
**Purpose:** FolioDetails is the BASE of room revenue. This document lists EVERY process that can change it and how it affects revenue.

---

## ALL PROCESSES THAT CHANGE FOLIODETAILS

| # | Process | Operation | When | What Changes | Revenue Impact | Risk |
|---|---------|-----------|------|-------------|---------------|------|
| 1 | **Night Audit Room Posting** | INSERT | Nightly | Room charge (DR), ChargeCodeID=room code, IsDirectRoomPosting=1 | **Adds** room revenue | CRITICAL |
| 2 | **Night Audit Tax Posting** | INSERT (FoliowiseTaxDetails) | Nightly | Tax on room charge | **Adds** tax to revenue | HIGH |
| 3 | **Extra Posting (F&B, Laundry, Spa)** | INSERT | During stay | Extra charge (DR), ChargeCodeID varies | **Adds** extra revenue | HIGH |
| 4 | **Advance Deposit Application** | INSERT | Check-in / first night | Credit (CR), ChargeCodeID=advance code | **Reduces** balance | HIGH |
| 5 | **Advance Refund** | INSERT | On demand | Debit (DR), reverses advance | **Increases** balance | HIGH |
| 6 | **Void Posting** | **DELETE** (hard) | Manager approval | Row physically removed | **Removes** revenue (no trail) | CRITICAL |
| 7 | **Discount** | INSERT | Manager approval | Credit (CR), ChargeCodeID=discount code | **Reduces** revenue | HIGH |
| 8 | **Rebate** | INSERT | Complaint resolution | Credit (CR), IsRebate=1 | **Reduces** revenue | HIGH |
| 9 | **Refund** | INSERT | Cancellation | Credit (CR), IsRefund=1 | **Reduces** collected revenue | HIGH |
| 10 | **Tax Removal** | INSERT (TaxRemovedFoliowiseTaxDetailItems) | Exemption cert | Tax credit | **Reduces** tax revenue | HIGH |
| 11 | **Room Transfer** | UPDATE | Guest moves room | FolioHeaderID, RoomID, OriginalRoomId, FolioText updated | **Reallocates** revenue | MEDIUM |
| 12 | **Settlement/Checkout** | INSERT (BillSettlementDetails) | Checkout | Payment received | **Settles** balance (no revenue change) | CRITICAL |
| 13 | **Group Settlement** | INSERT | Group checkout | Master folio payment | **Settles** all folios | CRITICAL |
| 14 | **Unconfirmed Cleanup** | **DELETE** (hard) | Night audit | Cancelled reservation charges removed | **Removes** invalid charges | HIGH |
| 15 | **Folio Split** | N/A (at posting time) | Charge posting | ChargeCodeID.DefaultFolioNo determines which folio | **Allocates** to specific folio | MEDIUM |

---

## HOW EACH PROCESS AFFECTS REVENUE CALCULATION

### 1. Night Audit Room Posting (the primary INSERT)
```
FolioDetails INSERT:
  FolioHeaderID = folio for this reservation
  RefDocNo = ReservationNo
  ChargeCodeID = room charge code (RevenueType='R')
  ChargeAmount = nightly room rate
  DRCR = 'D' (guest owes)
  IsDirectRoomPosting = 1
  ChargeDate = @HotelDate

FoliowiseTaxDetails INSERT:
  FolioDetailID = FK to above
  TaxID, Percentage, Amount = calculated tax
```
**Revenue = SUM(ChargeAmount) WHERE IsDirectRoomPosting=1 AND ChargeCodeID IN (room codes)**
**Tax = SUM(FoliowiseTaxDetails.Amount) for those FolioDetailIDs**

### 2. Room Transfer (changes attribution, not amount)
```
FolioDetails UPDATE:
  FolioHeaderID → new folio header
  RoomID → new room
  OriginalRoomId = old room (SET ONLY IF NULL — preserves first room)
  FolioText += ' >> OldReservationNo (OldRoomCode)'
  Remarks += ' >> OldReservationNo (OldRoomCode)'

ExtraPostingDetails UPDATE:
  ReservationHeaderId → new reservation
  RoomId → new room
  OriginalRoomId = old room
  OriginalReservationHeaderId = old reservation
```
**Revenue amount unchanged. Attribution moves to new room/reservation.**
**Risk: BreakUp may still reference old room after transfer.**

### 3. Void (DESTROYS data)
```
FolioDetails DELETE WHERE FolioDetailID = @VoidedId
ExtraPostingDetails DELETE WHERE Id = @VoidedId
```
**Revenue REMOVED. No audit trail. Cannot reconcile.**

### 4. Discount (reduces revenue)
```
ExtraPostingDetails INSERT:
  ChargeCodeID = discount code (RevenueType='D')
  ChargeAmount = negative or DRCR='C'
  IsBillToRoom = 1
```
**Guest ledger: Discount column = SUM of discount code charges**

### 5. Settlement (does NOT change revenue)
```
BillSettlementDetails INSERT:
  ReservationHeaderID, PaidAmount, PaymentTypeId, ChargeDate
  ConRateGainOrLoss (for FC settlements)
```
**Revenue unchanged. Balance reduced by payment.**

---

## THE 4 SOURCES TO COMPARE

For each reservation for a selected date:

| Source | Table | What it represents |
|--------|-------|-------------------|
| **FO Folio** | FolioDetails + FoliowiseTaxDetails | What was actually posted (the BASE) |
| **GL BreakUp** | FolioWisePostingBreakUp + BreakUpWiseTax | What GL calculated |
| **Original Summary** | DayEndSummaryGuestLedger | What the system reported |
| **AI Summary** | DayEndSummaryGuestLedger_AiAgents | What our new system calculated |

### Comparison Logic:
```
FOR each reservation on selected date:
  FO_RoomRev = SUM(FolioDetails.ChargeAmount WHERE IsDirectRoomPosting=1 AND ChargeCodeID IN room codes)
  FO_RoomTax = SUM(FoliowiseTaxDetails.Amount for those FolioDetailIDs)
  FO_Total = FO_RoomRev + FO_RoomTax

  GL_RoomRev = SUM(FolioWisePostingBreakUp.Amount WHERE ChargeCodeId IN room codes)
  GL_RoomTax = SUM(FolioWisePostingBreakUpWiseTax.Amount WHERE ChargeCodeId IN room codes)
  GL_Total = GL_RoomRev + GL_RoomTax

  Summary_RoomRev = DayEndSummaryGuestLedger.RoomRev
  AI_RoomRev = DayEndSummaryGuestLedger_AiAgents.RoomRev

  IF FO_Total != GL_Total → FLAG: "BreakUp vs Folio mismatch"
  IF FO_Total != Summary_RoomRev → FLAG: "Summary vs Folio mismatch"
  IF FO_Total != AI_RoomRev → FLAG: "AI vs Folio mismatch"
  IF GL_Total != Summary_RoomRev → FLAG: "Summary vs BreakUp mismatch"
```

---

## WHAT TO CHECK FOR EACH MISMATCH

| Mismatch Type | Possible Cause | How to Detect |
|--------------|----------------|---------------|
| FO > GL | Void happened after BreakUp calculated | Check if FolioDetail was deleted after night audit |
| FO < GL | Duplicate BreakUp rows | COUNT BreakUp rows for same (Reservation, Date) |
| FO != Summary | Summary SP bug (hardcoded ReservationNo filter: 16292) | Check if ReservationHeaderId = 16292 excluded |
| Transfer mismatch | Revenue attributed to old room | Check Folio_TransferLog + OriginalRoomId |
| Tax mismatch | Tax removal not reflected | Check TaxRemovedFoliowiseTaxDetailItems |
| Early departure | Charges after departure date | Check FolioDetails.ChargeDate > CheckedOutReservationHeaders.Departure |
