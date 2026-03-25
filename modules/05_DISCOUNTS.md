# Module 05 — Discounts
**Revenue Type:** Discounts
**Source Table:** FolioDetails (discount credit lines), ExtraPostingDetails
**Rules:** RULE-DC-001 through RULE-DC-003
**Status:** Rules Defined | PRD Written | Dev: Pending

---

## 1. WHAT IS A DISCOUNT?

A discount is a **reduction in a charge** agreed at the time of booking or applied during the stay.
Examples:
- 10% corporate discount on room rate
- Loyalty member discount
- Promotional package discount
- Manager-approved discount for service failure
- Complimentary upgrade credit

Discounts are posted as **credit lines** (DRCR='C') against specific charge codes.
They reduce the revenue amount for that charge category.

**Discounts differ from rebates:**
- Discount = pre-agreed or policy-based rate reduction
- Rebate = post-charge credit for specific reason (complaint, wrong item, etc.)

---

## 2. CURRENT SYSTEM PROCESS (How It Works Today)

```
Step 1 — Discount Applied
  During stay or at checkout, discount posted:
  FolioDetails row:
    DRCR          = 'C'
    ChargeCodeId  = discount charge code
    ChargeAmount  = discount amount
    UserId        = who applied it
    Remarks       = free text (often empty — no structured reason code)

  OR via ExtraPostingDetails:
    Same structure, posted via outlet

Step 2 — Issues with Current Process
  !! No structured authorization field — only free-text Remarks
  !! No link to original charge that was discounted
  !! No limit check — can discount more than original charge
  !! ChargeCodes.RevenueType not populated for discount codes (ISSUE-006)
     → System cannot distinguish discount from rebate from room credit
```

---

## 3. IDENTIFIED ISSUES (Current System)

| Issue ID | Severity | Description |
|----------|----------|-------------|
| ISSUE-006 | HIGH | RevenueType not populated — discount codes look the same as other credits |
| RULE-DC-001 risk | HIGH | Discounts can be posted without authorization record |
| RULE-DC-002 risk | HIGH | No mandatory link from discount to the original charge |
| RULE-DC-003 risk | HIGH | No validation that discount ≤ original charge amount |

---

## 4. CORRECT PROCESS (What the New System Will Do)

### 4.1 Identifying Discounts

```
Discounts are identified by:
  ChargeCodes.RevenueType = 'D'
  AND FolioDetails.DRCR = 'C'

OR (if RevenueType not populated — current state):
  Heuristic: charge code name contains 'DISC', 'DISCOUNT', 'REDUCTION'
  → FLAG UnclassifiedChargeCode in addition to processing

Loading:
  SELECT fd.*
  FROM FolioDetails fd
  JOIN ChargeCodes cc ON fd.ChargeCodeId = cc.Id
  WHERE fd.FolioHeaderId IN (folios for reservation)
  AND fd.DRCR = 'C'
  AND cc.RevenueType = 'D'   -- or heuristic fallback
  AND fd.PostingDate BETWEEN @FromDate AND @ToDate
```

### 4.2 Validation Rules Applied

```
RULE-DC-001: Discount must have authorization
  → Check: UserId is populated AND (Remarks is not null OR AuthCode is populated)
  → If no UserId or no Remarks/AuthCode: FLAG DiscountUnauthorized, Severity=HIGH
  → Note: After schema improvement, a structured AuthorizationId field should be added

RULE-DC-002: Discount must reference an original charge
  → Check: For the same FolioHeaderId and PostingDate range
           Exists at least one FolioDetails or ExtraPostingDetails row
           WHERE DRCR='D' AND ChargeCodeId = related charge code
  → If no original charge found: FLAG DiscountWithNoOriginalCharge, Severity=HIGH

RULE-DC-003: Discount must not exceed original charge
  → Sum all DRCR='D' amounts for same charge category on this folio (stay total)
  → Sum all DRCR='C' discount amounts for same charge category on this folio
  → If SUM(discounts) > SUM(original charges): FLAG DiscountExceedsCharge, Severity=HIGH
```

### 4.3 Writing Discounts to Guest Ledger

```
GL_Entry per discount line:
  RevenueType  = 'DC'
  DRCR         = 'C'    (Credit — reduces guest balance)
  CreditAmount = discount amount
  DebitAmount  = 0
  SourceTable  = 'FolioDetails'
  SourceRowId  = FolioDetailId
  PostingDate  = discount date

Effect on Balance:
  OpeningBalance + Charges - Discounts - Payments = ClosingBalance
  Discounts are counted as credits in the balance formula
```

---

## 5. ACCEPTANCE CRITERIA

### E-DC-01: Identify all discount lines for reservation
- Filter FolioDetails by ChargeCode.RevenueType = 'D' and DRCR='C'
- Fallback heuristic if RevenueType not populated (log as unclassified)

### E-DC-02: Flag unauthorized discount
- If UserId null or no remarks/auth code → GL_IssueLog: DiscountUnauthorized

### E-DC-03: Flag discount with no original charge
- Check original charge exists for same charge category on folio
- If not found → GL_IssueLog: DiscountWithNoOriginalCharge

### E-DC-04: Flag discount exceeding original charge
- Sum check: total discounts ≤ total original charges for category
- If over → GL_IssueLog: DiscountExceedsCharge

### E-DC-05: Write GL_Entry per valid discount
- RevenueType='DC', DRCR='C', correctly amounts

---

## 6. OPEN QUESTIONS

| # | Question | Owner |
|---|----------|-------|
| OQ-DC-01 | What charge code IDs are used for discounts in the system? Need a list. | Business |
| OQ-DC-02 | Is there a manager override / authorization code stored anywhere (approval table)? | Dev investigation |
| OQ-DC-03 | Should discounts reduce room revenue (net revenue = gross - discount) or appear as a separate line in reports? | Business |

---

## 7. RELATED FILES

| File | Purpose |
|------|---------|
| [PROCESSING_RULES.md](../rules/PROCESSING_RULES.md) | RULE-DC-001 to 003 |
| [ERROR_LOG_DESIGN.md](../rules/ERROR_LOG_DESIGN.md) | DiscountUnauthorized, DiscountWithNoOriginalCharge, DiscountExceedsCharge |
| [06_REBATES.md](06_REBATES.md) | Similar module — compare discount vs rebate handling |
