# Module 06 — Rebates
**Revenue Type:** Rebates
**Source Table:** FolioDetails (rebate credit lines), ExtraPostingDetails
**Rules:** RULE-RB-001 through RULE-RB-003
**Status:** Rules Defined | PRD Written | Dev: Pending

---

## 1. WHAT IS A REBATE?

A rebate is a **post-charge credit** given to a guest after a specific charge was already posted.
It is typically issued when:
- A wrong item was charged (room service item not received)
- A service failure occurred (noise complaint, room maintenance issue)
- An overbilling was discovered (wrong rate posted)
- A loyalty/promotional credit is applied after stay

**Rebates differ from discounts:**
- Discount = pre-agreed rate reduction, no specific incident required
- Rebate = specific credit for a specific charge, usually with a reason code

Rebates are posted as **credit lines** (DRCR='C') referencing a specific reason code.
They must be traceable back to the original charge they are offsetting.

---

## 2. CURRENT SYSTEM PROCESS (How It Works Today)

```
Step 1 — Rebate Issued
  Manager or supervisor posts a rebate:
  FolioDetails row OR ExtraPostingDetails row:
    DRCR         = 'C'
    ChargeCodeId = rebate charge code (should be RevenueType='RB')
    ChargeAmount = rebate amount
    Remarks      = reason (often free text, not structured)
    UserId       = who approved it

Step 2 — Issues with Current Process
  !! No structured reason code field — Remarks is free text
  !! No mandatory RefDocNo linking rebate to original charge
  !! No limit check — rebate can exceed original charge
  !! RevenueType on rebate codes often NULL (ISSUE-006)
```

---

## 3. IDENTIFIED ISSUES (Current System)

| Issue ID | Severity | Description |
|----------|----------|-------------|
| ISSUE-006 | HIGH | RevenueType not populated — rebate codes unclassified |
| RULE-RB-001 risk | MEDIUM | No structured reason code field on rebate posting |
| RULE-RB-002 risk | HIGH | No mandatory link from rebate to original charge |
| RULE-RB-003 risk | HIGH | Rebate can exceed the original charge amount |

---

## 4. CORRECT PROCESS (What the New System Will Do)

### 4.1 Identifying Rebates

```
Rebates identified by:
  ChargeCodes.RevenueType = 'RB'
  AND (FolioDetails.DRCR = 'C' OR ExtraPostingDetails.DRCR = 'C')

OR heuristic:
  Charge code name contains 'REBATE', 'CREDIT', 'ADJUSTMENT'
  → FLAG UnclassifiedChargeCode additionally

Loading:
  SELECT fd.*
  FROM FolioDetails fd
  JOIN ChargeCodes cc ON fd.ChargeCodeId = cc.Id
  WHERE cc.RevenueType = 'RB'
  AND fd.DRCR = 'C'
  AND fd.PostingDate BETWEEN @FromDate AND @ToDate
  AND fd.FolioHeaderId IN (folios for reservation)
```

### 4.2 Validation Rules Applied

```
RULE-RB-001: Rebate must have a reason code
  → Check: Remarks is not null AND not empty
           OR a structured ReasonCodeId field is populated
  → If no reason found: FLAG RebateWithNoReason, Severity=MEDIUM
  → Note: After schema fix, add ReasonCodeId column to FolioDetails

RULE-RB-002: Rebate must reference an original posting
  → Check: Does a corresponding charge exist?
           FolioDetails/ExtraPostingDetails WHERE DRCR='D'
           AND ChargeCodeId = related revenue charge code
           AND FolioHeaderId = same folio
           AND ChargeDate <= rebate PostingDate
  → If no original charge found: FLAG RebateWithNoOriginalPosting, Severity=HIGH

RULE-RB-003: Rebate must not exceed original posting
  → Sum all credits (DRCR='C') for this rebate category on this folio
  → Sum all debits (DRCR='D') for the related charge category on this folio
  → If SUM(rebates) > SUM(original charges): FLAG RebateExceedsOriginalPosting
```

### 4.3 Writing Rebates to Guest Ledger

```
GL_Entry per rebate:
  RevenueType  = 'RB'
  DRCR         = 'C'
  CreditAmount = rebate amount
  DebitAmount  = 0
  SourceTable  = 'FolioDetails' or 'ExtraPostingDetails'
  SourceRowId  = row ID
  PostingDate  = rebate date
```

---

## 5. ACCEPTANCE CRITERIA

### E-RB-01: Identify all rebate lines for reservation
- Filter by ChargeCodes.RevenueType = 'RB' and DRCR='C'

### E-RB-02: Flag rebate with no reason code
- If Remarks null or empty (and no ReasonCodeId) → GL_IssueLog: RebateWithNoReason

### E-RB-03: Flag rebate with no original posting
- If no DRCR='D' charge found to offset → GL_IssueLog: RebateWithNoOriginalPosting

### E-RB-04: Flag rebate exceeding original
- Sum check → GL_IssueLog: RebateExceedsOriginalPosting

### E-RB-05: Write GL_Entry per valid rebate
- RevenueType='RB', DRCR='C', correct amount

---

## 6. OPEN QUESTIONS

| # | Question | Owner |
|---|----------|-------|
| OQ-RB-01 | What charge code IDs are used for rebates? Is there a separate code per department or one global rebate code? | Business |
| OQ-RB-02 | Is there an approval flow for rebates above a threshold amount? | Business |
| OQ-RB-03 | Should rebates appear as negative revenue or as separate line in guest ledger report? | Business |

---

## 7. RELATED FILES

| File | Purpose |
|------|---------|
| [PROCESSING_RULES.md](../rules/PROCESSING_RULES.md) | RULE-RB-001 to 003 |
| [05_DISCOUNTS.md](05_DISCOUNTS.md) | Comparison: discount vs rebate |
| [07_REFUNDS.md](07_REFUNDS.md) | Comparison: rebate vs refund |
