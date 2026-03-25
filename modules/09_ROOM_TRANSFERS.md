# Module 09 — Room Transfers
**Revenue Type:** Room Transfers (Folio Charge Reallocation)
**Source Tables:** Folio_TransferLog, FolioHeader, FolioWisePostingBreakUp, ReservationHeaders
**Rules:** RULE-FT-001, RULE-RR-006
**Helper Functions:** GetLatestReservationHeaderIdBYRoomId, GetLatestRoomIdByReservationHeaderId
**Status:** Rules Defined | PRD Written | Dev: Pending

---

## 1. WHAT IS A ROOM TRANSFER?

A room transfer occurs when a guest **changes from one room to another** during their stay.
This is not a new reservation — it is the same guest, same booking, different room.

When a guest moves rooms, all future charges must be attributed to the new room.
All existing charges (before the transfer date) stay on the original room's folio.

This is critical for:
- Correct revenue attribution per room (for room-level reporting)
- Correct folio assignment (charges must follow the guest)
- Night audit — new room's rate applies from transfer night onward

---

## 2. CURRENT SYSTEM PROCESS (How It Works Today)

```
Step 1 — Room Transfer Executed
  Front desk changes the room:
  New ReservationHeaders record created for new room
    OR existing ReservationHeaders.RoomId updated
  Folio_TransferLog record written:
    FromRoomId    → original room
    ToRoomId      → new room
    TransferDate  → date of move
    FolioHeaderId → which folio was involved
    UserId        → who processed the transfer

Step 2 — New Room Rate Applied
  From TransferDate onward:
  Night audit uses new room's rate (from new RateCodeHeaderId or updated rate)
  FolioWisePostingBreakUp rows from TransferDate+ should use new room's RoomId

Step 3 — Issues with Current Process
  !! BreakUp rows after transfer may still reference old RoomId (ISSUE-008)
  !! Folio_TransferLog may not be written in all transfer scenarios (RULE-FT-001)
  !! Advance deposits applied before transfer not re-attributed to new folio (ADV-006)
  !! Double counting risk: old room and new room both get charged for transfer night
```

---

## 3. IDENTIFIED ISSUES (Current System)

| Issue ID | Severity | Description |
|----------|----------|-------------|
| ISSUE-008 | MEDIUM | Room change may leave old room rate in BreakUp after transfer |
| ADV-006 | MEDIUM | Advance applied to original folio not re-attributed after room change |
| RULE-FT-001 | MEDIUM | Folio_TransferLog may not be written for all transfers |

Full details: [ISSUES_ANALYSIS.md](../ISSUES_ANALYSIS.md)

---

## 4. CORRECT PROCESS (What the New System Will Do)

### 4.1 Detecting Room Transfers

```
For each reservation being processed:

1. Query Folio_TransferLog WHERE ReservationHeaderId = @Id
   → Get all transfers: FromRoomId, ToRoomId, TransferDate

2. Use helper functions to get current room/reservation:
   → GetLatestReservationHeaderIdBYRoomId(@RoomId)
     Returns: the current active reservation for a room
   → GetLatestRoomIdByReservationHeaderId(@ReservationHeaderId)
     Returns: the current room for a reservation (after transfers)

3. For each night in the stay:
   Determine: which room should be credited for this night?
   IF PostingDate < TransferDate → original room
   IF PostingDate >= TransferDate → new room
```

### 4.2 Validation Rules Applied

```
RULE-FT-001: Room transfer must have Folio_TransferLog entry
  → If ReservationHeaders history shows room change (RoomId changed)
     but no matching Folio_TransferLog record exists:
  → FLAG TransferLogMissing, Severity=MEDIUM
  → Cannot auto-correct (need human to confirm which room change was intended)

RULE-RR-006: BreakUp rows after transfer must reference new room
  → For each FolioWisePostingBreakUp row where PostingDate >= TransferDate:
     Check: Does the BreakUp row use the new room's rate?
     If still has old RoomId / old rate: AUTO-CORRECT RoomChangeReallocation
     Use GetLatestRoomIdByReservationHeaderId to get correct room
     Recalculate revenue at new room rate if different

Double-Count Check:
  → If both old reservation and new reservation have BreakUp rows
     for the SAME PostingDate (transfer night):
  → Sum them: should equal one night's charge total, not two
  → If doubled: FLAG with description "Transfer night charged on both folios"
```

### 4.3 Transfer Night Handling

```
Transfer night (day of room move) — convention:
  New room's rate applies from the transfer night (check-in to new room)
  Original room's charges stop on the night before transfer

So for TransferDate = 2026-03-10:
  BreakUp for 2026-03-09 → original room rate
  BreakUp for 2026-03-10 → new room rate

Validate: No BreakUp row for original room on 2026-03-10
          BreakUp row for new room exists on 2026-03-10
```

### 4.4 Writing Room Transfer to Guest Ledger

```
Room transfer itself does not create a new GL_Entry revenue line.
Instead:
  - Room Revenue GL_Entries for pre-transfer nights → attribute to original room
  - Room Revenue GL_Entries for post-transfer nights → attribute to new room

Both sets of entries are linked to the same ReservationHeaderId.
RoomId is recorded in GL_Entry for room-level revenue reporting.

If transfer was auto-corrected (RULE-RR-006 fired):
  GL_CorrectionLog: RoomChangeReallocation
    ValueBefore = original RoomId + original rate
    ValueAfter  = new RoomId + new rate
```

---

## 5. ACCEPTANCE CRITERIA

### E-FT-01: Detect all room transfers for reservation
- Query Folio_TransferLog for each reservation being processed
- Build timeline: which room applies on which night

### E-FT-02: Flag missing transfer log
- If room changed (detected from ReservationHeaders history) but no TransferLog
- GL_IssueLog: TransferLogMissing

### E-FT-03: Auto-correct BreakUp after transfer
- BreakUp rows post-transfer date using old room → apply new room rate
- GL_CorrectionLog: RoomChangeReallocation

### E-FT-04: Detect transfer night double-count
- Check both old and new room BreakUp for same date
- If both exist: FLAG

### E-FT-05: Attribute GL_Entries to correct room per night
- Pre-transfer → original RoomId on GL_Entry
- Post-transfer → new RoomId on GL_Entry

---

## 6. OPEN QUESTIONS

| # | Question | Owner |
|---|----------|-------|
| OQ-FT-01 | Does Folio_TransferLog always get written for every room change, or only for some transfer types? | Dev investigation |
| OQ-FT-02 | When room changes, is a new ReservationHeaders record always created or is the existing one updated? | Dev investigation |
| OQ-FT-03 | What is the convention for the transfer night — old room rate or new room rate? | Business confirmation |
| OQ-FT-04 | After room transfer, are advances re-applied manually or is there an automated re-attribution? | Dev investigation |

---

## 7. RELATED FILES

| File | Purpose |
|------|---------|
| [ISSUES_ANALYSIS.md](../ISSUES_ANALYSIS.md) | ISSUE-008, ADV-006 |
| [PROCESSING_RULES.md](../rules/PROCESSING_RULES.md) | RULE-FT-001, RULE-RR-006 |
| [01_ADVANCE_DEPOSITS.md](01_ADVANCE_DEPOSITS.md) | ADV-006: advance not re-attributed after room change |
| [02_ROOM_REVENUE.md](02_ROOM_REVENUE.md) | RULE-RR-006: room change reallocation |
