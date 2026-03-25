# Module 12 — Group Settlements
**Revenue Type:** Group Settlements
**Source Tables:** FolioDetails (group settlement lines), FolioHeader (master folio), ReservationHeaders (group bookings)
**Rules:** RULE-GS-001 through RULE-GS-003
**Status:** Rules Defined | PRD Written | Dev: Pending

---

## 1. WHAT IS A GROUP SETTLEMENT?

A group settlement is when a **single payment covers multiple reservations** (a group booking).
Examples:
- Travel agency pays for all 20 rooms in a group tour
- Corporate company settles all executive rooms in one invoice
- Wedding group: master folio paid by host, individual extras by each guest

Group structure:
- **Master Folio** — the folio where the group payment is posted
- **Sub Folios** — individual folios per room/reservation in the group
- Settlement on master folio must equal the sum of all sub-folio balances

---

## 2. CURRENT SYSTEM PROCESS (How It Works Today)

```
Step 1 — Group Booking Created
  Multiple ReservationHeaders created with same GroupId (or same company booking ref)
  One is designated as the master folio holder

Step 2 — Master Folio Settlement
  At group checkout, a single payment is posted to the master folio:
  FolioDetails row on master folio:
    DRCR          = 'C'    (credit — settles the balance)
    ChargeCodeId  = group settlement code
    ChargeAmount  = total group amount
    Remarks       = "Group settlement ref: [GroupId]"

Step 3 — Sub-Folio Balances
  Each sub-folio may or may not be individually settled.
  In some cases: sub-folio charges are transferred TO master folio before settlement.
  In other cases: sub-folio keeps its own charges, master pays for all.

Step 4 — Issues with Current Process
  !! No GroupId or MasterFolioId link in FolioDetails settlement rows (RULE-GS-003)
  !! No automatic check that group settlement = sum of all sub-folio balances (RULE-GS-001)
  !! Individual sub-folios may remain with non-zero balance after group checkout (RULE-GS-002)
  !! If sub-folio charges transferred to master: double-count risk
```

---

## 3. IDENTIFIED ISSUES (Current System)

| Issue ID | Severity | Description |
|----------|----------|-------------|
| RULE-GS-001 risk | CRITICAL | Group settlement amount not validated against sum of all folios |
| RULE-GS-002 risk | HIGH | Sub-folios may have non-zero balance after group settlement |
| RULE-GS-003 risk | MEDIUM | No MasterFolioId reference on group settlement lines |

---

## 4. CORRECT PROCESS (What the New System Will Do)

### 4.1 Identifying Group Reservations

```
A group is identified by:
  ReservationHeaders.GroupId IS NOT NULL
  OR multiple ReservationHeaders with same CompanyId + overlapping dates
  OR FolioHeader.MasterFolioId IS NOT NULL (sub-folio points to master)

For each group:
1. Find master folio (FolioHeader WHERE IsMasterFolio = 1 OR MasterFolioId IS NULL)
2. Find all sub-folios (FolioHeader WHERE MasterFolioId = master folio ID)
3. Calculate: ExpectedTotal = SUM of all sub-folio outstanding balances
4. Find: group settlement amount on master folio
```

### 4.2 Validation Rules Applied

```
RULE-GS-001: Group settlement must match sum of all folio balances
  → ExpectedTotal = SUM(GL_Balance.ClosingBalance for all sub-folios just before settlement)
  → ActualSettlement = group settlement amount on master folio
  → If |ActualSettlement - ExpectedTotal| > 0.01: FLAG GroupSettlementAmountMismatch
  → Severity: CRITICAL (can mean either over-collection or under-collection)

RULE-GS-002: All sub-folios must have zero balance after group settlement
  → After settlement is applied to master folio:
     Check each sub-folio GL_Balance.ClosingBalance
  → If any sub-folio ClosingBalance ≠ 0: FLAG GroupFolioNotFullySettled, Severity=HIGH
  → List the specific folios still outstanding

RULE-GS-003: Group settlement must have master folio reference
  → FolioDetails settlement line must have GroupId or MasterFolioId populated
  → If FolioDetails.GroupId is NULL AND ChargeCode is group settlement type:
     FLAG GroupSettlementNoMasterFolio, Severity=MEDIUM
```

### 4.3 Charge Transfer to Master Folio

```
When sub-folio charges are transferred TO master folio before settlement:

Folio_TransferLog records:
  FromFolioId = sub-folio
  ToFolioId   = master folio
  Amount      = transferred charges

For GL purposes:
  → Remove charges from sub-folio (credit on sub-folio)
  → Add charges to master folio (debit on master folio)
  → Net effect: master folio has full group balance, sub-folios = 0

Validation:
  → SUM(transferred from sub-folios) = additional charges on master folio
  → If mismatch: FLAG with charge transfer discrepancy
```

### 4.4 Writing Group Settlements to Guest Ledger

```
GL_Entry per group settlement on master folio:
  ReservationHeaderId = master reservation
  FolioHeaderId       = master folio
  RevenueType         = 'GS'
  DRCR                = 'C'
  CreditAmount        = settlement amount
  SourceTable         = 'FolioDetails'
  SourceRowId         = FolioDetailId

Balance calculation:
  Master folio: balance becomes 0 after settlement
  Sub-folios: balance 0 (either directly settled or charges transferred to master)

API response for group:
  GET /api/ledger/group/{groupId} → shows all reservations + master folio summary
```

---

## 5. ACCEPTANCE CRITERIA

### E-GS-01: Detect group reservations
- Identifies GroupId from ReservationHeaders or FolioHeader.MasterFolioId
- Lists all sub-folios for the group

### E-GS-02: Validate group settlement total
- SUM(sub-folio balances) = master folio settlement amount
- GL_IssueLog: GroupSettlementAmountMismatch if mismatch

### E-GS-03: Validate all sub-folios settled to zero
- After settlement: all sub-folio balances = 0
- GL_IssueLog: GroupFolioNotFullySettled per unsettled folio

### E-GS-04: Detect missing master folio reference
- Group settlement line without GroupId → GL_IssueLog: GroupSettlementNoMasterFolio

### E-GS-05: Handle charge transfer from sub to master folio
- Detect Folio_TransferLog group charge transfers
- Net effect: sub = 0, master = full group amount

### E-GS-06: Write GL_Entry per group settlement
- RevenueType='GS', DRCR='C', on master folio

---

## 6. OPEN QUESTIONS

| # | Question | Owner |
|---|----------|-------|
| OQ-GS-01 | Is there a GroupId column on ReservationHeaders? What is it called? | Dev investigation |
| OQ-GS-02 | Is there a MasterFolioId or IsMasterFolio column on FolioHeader? | Dev investigation |
| OQ-GS-03 | Are group charges always transferred to master folio before settlement, or can master folio pay sub-folio balances directly? | Business |
| OQ-GS-04 | What charge code ID is used for group settlement in FolioDetails? | Dev investigation |

---

## 7. RELATED FILES

| File | Purpose |
|------|---------|
| [PROCESSING_RULES.md](../rules/PROCESSING_RULES.md) | RULE-GS-001 to 003 |
| [04_SETTLEMENTS.md](04_SETTLEMENTS.md) | Individual settlement handling |
| [10_FOLIO_SPLITS.md](10_FOLIO_SPLITS.md) | Multi-folio structure |
| [09_ROOM_TRANSFERS.md](09_ROOM_TRANSFERS.md) | Charge transfer via Folio_TransferLog |
