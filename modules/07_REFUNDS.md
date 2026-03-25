# Module 07 — Refunds
**Revenue Type:** Refunds
**Source Table:** FolioDetails (refund credit lines), AdvanceRequestHeaders (advance refunds)
**Rules:** RULE-RF-001 through RULE-RF-003
**Status:** Rules Defined | PRD Written | Dev: Pending

---

## 1. WHAT IS A REFUND?

A refund is a **cash or payment return** to the guest for:
- Overpayment at checkout (guest paid too much)
- Cancelled service that was already billed (e.g., cancelled tour)
- Advance deposit refund on cancellation

**Refunds differ from rebates:**
- Rebate = credit on the folio that reduces the balance (guest does not receive cash back)
- Refund = actual money returned to the guest (cash, card reversal, bank transfer)

A refund reduces the amount the hotel collected, not just the folio balance.

**Types of refunds handled:**
1. **Folio refund** — refund of an overpayment or cancelled charge (FolioDetails)
2. **Advance refund** — refund of an advance deposit on cancellation (handled via `Advance_Payment_Cancellation_T_Save` — covered in Module 01 for currency rules)

---

## 2. CURRENT SYSTEM PROCESS (How It Works Today)

```
Step 1 — Folio Refund
  When a charge is to be refunded:
  FolioDetails row created:
    DRCR          = 'C'  (credit — reduces what guest owes)
    ChargeCodeId  = refund charge code
    ChargeAmount  = refund amount
    RefDocNo      = reference to original charge (often NOT populated)
    UserId        = who approved

Step 2 — Advance Refund
  Handled via Advance_Payment_Cancellation_T_Save:
  → Reverses the advance credit on the folio
  → Posts a payment-out entry
  → No partial refund support (ADV-003 — covered in Module 01)

Step 3 — Issues with Current Process
  !! RefDocNo often not populated — refund cannot be traced to original charge
  !! No validation that refund ≤ original charge
  !! No authorization check — any user can post a refund
  !! Refund and rebate use similar/same charge codes — hard to distinguish
```

---

## 3. IDENTIFIED ISSUES (Current System)

| Issue ID | Severity | Description |
|----------|----------|-------------|
| RULE-RF-001 risk | HIGH | Refunds often posted without RefDocNo link to original |
| RULE-RF-002 risk | HIGH | No validation that refund amount ≤ original charge |
| RULE-RF-003 risk | HIGH | Refunds can be posted without authorization |
| ADV-003 | HIGH | Advance refund can exceed original advance paid (Module 01) |

---

## 4. CORRECT PROCESS (What the New System Will Do)

### 4.1 Identifying Refunds

```
Refunds identified by:
  ChargeCodes.RevenueType = 'RF'
  AND FolioDetails.DRCR = 'C'

OR heuristic:
  Charge code name contains 'REFUND', 'RETURN', 'REVERSAL'

NOTE: Must distinguish from:
  - Rebates (RevenueType='RB') — folio credit, no cash out
  - Advance refunds — processed via AdvanceRequestHeaders cancellation
  - Settlement reversal — recorded differently

Loading:
  SELECT fd.*
  FROM FolioDetails fd
  JOIN ChargeCodes cc ON fd.ChargeCodeId = cc.Id
  WHERE cc.RevenueType = 'RF'
  AND fd.DRCR = 'C'
  AND fd.PostingDate BETWEEN @FromDate AND @ToDate
```

### 4.2 Validation Rules Applied

```
RULE-RF-001: Refund must reference original charge
  → Check: fd.RefDocNo is not null
           AND a corresponding original charge exists with that reference
           WHERE DRCR='D' AND ChargeDate <= refund date
  → If RefDocNo null or original not found: FLAG RefundWithNoOriginalCharge, Severity=HIGH
  → Cannot auto-correct — human must link the refund to its source

RULE-RF-002: Refund must not exceed original charge
  → Look up original charge amount via RefDocNo
  → Sum all refunds referencing the same original
  → If SUM(refunds) > original charge amount: FLAG RefundExceedsOriginalCharge, Severity=HIGH

RULE-RF-003: Refund must be authorized
  → Check: UserId is populated
           AND (Remarks not empty OR a structured ApprovalId exists)
  → If unauthorized: FLAG RefundUnauthorized, Severity=HIGH
```

### 4.3 Writing Refunds to Guest Ledger

```
GL_Entry per refund:
  RevenueType  = 'RF'
  DRCR         = 'C'    (Credit — reduces what guest owes OR what hotel collected)
  CreditAmount = refund amount
  DebitAmount  = 0
  SourceTable  = 'FolioDetails'
  SourceRowId  = FolioDetailId
  PostingDate  = refund date

Note on balance impact:
  Refund on folio = reduces outstanding balance (same as rebate from balance perspective)
  The distinction matters for revenue reporting:
    Rebate → reduces posted revenue (revenue never fully earned)
    Refund → revenue was earned then returned (shown as reversal)
```

---

## 5. ACCEPTANCE CRITERIA

### E-RF-01: Identify all refund lines
- Filter by ChargeCodes.RevenueType='RF' and DRCR='C'
- Distinct from rebates and advance refunds

### E-RF-02: Flag refund with no original charge link
- If RefDocNo null or original not found → GL_IssueLog: RefundWithNoOriginalCharge

### E-RF-03: Flag refund exceeding original
- Sum all refunds per original charge → GL_IssueLog: RefundExceedsOriginalCharge

### E-RF-04: Flag unauthorized refund
- If no UserId or remarks → GL_IssueLog: RefundUnauthorized

### E-RF-05: Write GL_Entry per valid refund
- RevenueType='RF', DRCR='C'

---

## 6. OPEN QUESTIONS

| # | Question | Owner |
|---|----------|-------|
| OQ-RF-01 | What is the difference in charge codes between a rebate and a refund in the current system? Are they the same codes? | Business |
| OQ-RF-02 | When a refund is processed on a card, is there a card reversal record linked to FolioDetails? | Dev investigation |
| OQ-RF-03 | Are advance refunds processed separately (Module 01) or also appear in FolioDetails? | Dev investigation |

---

## 7. RELATED FILES

| File | Purpose |
|------|---------|
| [PROCESSING_RULES.md](../rules/PROCESSING_RULES.md) | RULE-RF-001 to 003 |
| [01_ADVANCE_DEPOSITS.md](01_ADVANCE_DEPOSITS.md) | ADV-003: advance refund exceeds paid |
| [06_REBATES.md](06_REBATES.md) | Comparison: rebate vs refund |
