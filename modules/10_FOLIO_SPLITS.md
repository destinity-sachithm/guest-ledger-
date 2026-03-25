# Module 10 — Folio Splits
**Revenue Type:** Folio Splits (Multi-Folio Reservations)
**Source Tables:** FolioHeader, FolioDetails, FolioWisePostingBreakUp
**Rules:** RULE-FT-002
**Status:** Rules Defined | PRD Written | Dev: Pending

---

## 1. WHAT IS A FOLIO SPLIT?

A folio split occurs when a reservation's charges are divided across **multiple folios**.
This happens when:
- Corporate guest wants room charges on one folio (company pays) and extras on another (guest pays personally)
- Group reservation where each member has individual folio plus a master folio
- Advance deposit on one folio, room charges on another

Each `FolioHeader` row is one folio. A reservation can have multiple folios:
- Folio A — Room charges (billed to company)
- Folio B — Extras (billed to guest personally)
- Folio C — Advance deposit folio

For the guest ledger, all folios of a reservation must be considered together to get the true balance.

---

## 2. CURRENT SYSTEM PROCESS (How It Works Today)

```
Step 1 — Multiple Folios Created
  FolioHeader records created for same ReservationHeaderId:
    FolioHeaderId = 1001, FolioNo = 'A', ReservationHeaderId = 500
    FolioHeaderId = 1002, FolioNo = 'B', ReservationHeaderId = 500

Step 2 — Charges Assigned to Specific Folio
  At posting time, ChargeCodeId determines which folio the charge goes to:
  ExtraPostingDetails.FolioHeaderId = 1001 (room charges to folio A)
  ExtraPostingDetails.FolioHeaderId = 1002 (extras to folio B)

Step 3 — FolioWisePostingBreakUp per Folio
  Separate BreakUp rows per folio:
  (ReservationHeaderId=500, FolioHeaderId=1001, PostingDate=...)
  (ReservationHeaderId=500, FolioHeaderId=1002, PostingDate=...)

Step 4 — Issues with Current Process
  !! If advance applied to wrong folio, other folio balance is unaffected (ADV-004 / ADV-006)
  !! Folio split amounts may not sum correctly (RULE-FT-002)
  !! Some charge codes have a DefaultFolioNo that is wrong/outdated — charge goes to wrong folio
```

---

## 3. IDENTIFIED ISSUES (Current System)

| Issue ID | Severity | Description |
|----------|----------|-------------|
| RULE-FT-002 | HIGH | Split folio amounts may not sum to expected total |
| ADV-006 | MEDIUM | Advance on one folio; charges on another — balance per folio wrong |

---

## 4. CORRECT PROCESS (What the New System Will Do)

### 4.1 Loading Multi-Folio Reservations

```
For each reservation:

1. Load all FolioHeader WHERE ReservationHeaderId = @Id
   → May return 1 folio (simple) or 2+ folios (split)

2. For each folio:
   Load FolioWisePostingBreakUp for that folio in date range
   Load FolioDetails for that folio in date range
   Load ExtraPostingDetails for that folio in date range

3. Aggregate across all folios for running balance:
   Total reservation balance = SUM of all folio balances
```

### 4.2 Validation Rules Applied

```
RULE-FT-002: Sum of split folios must equal total reservation charges
  → This applies when:
     Original single folio was split into multiple folios (FolioHeader has ParentFolioId)
  → Check: SUM(all split folios charges) = original pre-split folio total
  → If mismatch: FLAG FolioSplitAmountMismatch, Severity=HIGH

Cross-Folio Consistency:
  → Advance posted to Folio A should reduce balance of Folio A only
  → Unless the advance is a master deposit (applied across all folios)
  → If advance on Folio A but all charges are on Folio B:
     → FLAG: AdvanceOnWrongFolio (extend RULE-AD-002)

Folio Settlement Check:
  → Each folio must be individually settled or transferred
  → A folio marked IsSettled=1 must have balance = 0
  → If IsSettled=1 but balance ≠ 0: FLAG FolioMarkedSettledWithBalance
```

### 4.3 Writing Folio Splits to Guest Ledger

```
GL_Entries are written per folio (not merged):
  Each GL_Entry has:
    ReservationHeaderId → links all entries to the reservation
    FolioHeaderId       → identifies which specific folio

Balance is calculated:
  Per folio: each folio has its own closing balance
  Per reservation: SUM of all folio balances = total guest balance

Both views available via API:
  GET /api/ledger/{reservationId}         → all entries, total balance
  GET /api/ledger/{reservationId}/folios  → breakdown per folio
```

---

## 5. ACCEPTANCE CRITERIA

### E-FS-01: Load all folios for a reservation
- Returns all FolioHeader rows for the reservation
- Handles 1-folio and multi-folio cases

### E-FS-02: Detect folio split amount mismatch
- Sum all split folio charges = original folio total (if ParentFolioId exists)
- GL_IssueLog: FolioSplitAmountMismatch

### E-FS-03: Detect advance on wrong folio
- Advance credit on Folio A but all charges on Folio B
- GL_IssueLog: flag mismatch for review

### E-FS-04: Detect settled folio with non-zero balance
- FolioHeader.IsSettled=1 but balance ≠ 0
- GL_IssueLog: FolioMarkedSettledWithBalance

### E-FS-05: Write GL_Entries per folio, aggregate per reservation
- Individual folio balances correct
- Total reservation balance = sum of folios

---

## 6. OPEN QUESTIONS

| # | Question | Owner |
|---|----------|-------|
| OQ-FS-01 | Does FolioHeader have a ParentFolioId to identify split-from-original scenarios? | Dev investigation |
| OQ-FS-02 | How is a folio marked as settled — FolioHeader.IsSettled column? What triggers it? | Dev investigation |
| OQ-FS-03 | For corporate reservations: which folio always gets room charges vs extras? Is this stored in ChargeCodes.DefaultFolioNo? | Dev investigation |

---

## 7. RELATED FILES

| File | Purpose |
|------|---------|
| [PROCESSING_RULES.md](../rules/PROCESSING_RULES.md) | RULE-FT-002 |
| [01_ADVANCE_DEPOSITS.md](01_ADVANCE_DEPOSITS.md) | ADV-004, ADV-006 — advance on wrong folio |
| [04_SETTLEMENTS.md](04_SETTLEMENTS.md) | Per-folio settlement handling |
