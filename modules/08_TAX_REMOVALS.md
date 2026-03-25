# Module 08 — Tax Removals
**Revenue Type:** Tax Removals
**Source Table:** FolioDetails (tax removal credit lines)
**Rules:** RULE-TR-001 through RULE-TR-003
**Status:** Rules Defined | PRD Written | Dev: Pending

---

## 1. WHAT IS A TAX REMOVAL?

A tax removal is the reversal of a tax charge that was already posted to a folio.
It is issued when a guest or company is **legally exempt from tax**.

Common exemption scenarios:
- Diplomatic guests (embassy, consulate staff with exemption card)
- Government organizations (with tax exemption certificate)
- Tax-exempt NGOs or international organizations
- Guests whose country has a tax treaty

Tax removal is NOT the same as:
- A discount on the room rate (that reduces the base charge)
- A rebate (that reduces a specific service charge)
- A refund (that returns money for a cancelled charge)

Tax removal specifically reverses the **tax line** while keeping the **base charge** intact.

---

## 2. CURRENT SYSTEM PROCESS (How It Works Today)

```
Step 1 — Tax Posted During Stay
  Night audit posts room charge + tax:
  FolioDetails or FolioWisePostingBreakUp:
    RoomRevenue = 5,000 LKR
    TaxAmount   = 500 LKR  (10% tax)
  Guest balance += 5,500 LKR

Step 2 — Exemption Identified
  Guest presents exemption certificate (diplomatic card, government letter, etc.)
  Front desk or accounts applies tax removal:
  FolioDetails row:
    DRCR         = 'C'
    ChargeCodeId = tax removal charge code
    ChargeAmount = 500 LKR (the tax amount to be removed)
    Remarks      = "Diplomatic exemption - [card/cert reference]"

Step 3 — Issues with Current Process
  !! No TaxExemptionId field — exemption stored only in free-text Remarks
  !! No validation that removal amount = tax actually posted
  !! No check that charge code matches a tax code (could remove wrong tax)
  !! RevenueType not populated for tax removal codes (ISSUE-006)
```

---

## 3. IDENTIFIED ISSUES (Current System)

| Issue ID | Severity | Description |
|----------|----------|-------------|
| ISSUE-006 | HIGH | Tax removal charge codes have no RevenueType — unclassified |
| RULE-TR-001 risk | HIGH | Tax removed without verified exemption record |
| RULE-TR-002 risk | HIGH | Tax removal can exceed tax originally posted |
| RULE-TR-003 risk | MEDIUM | Tax removal charge code may not match the tax code that was posted |

---

## 4. CORRECT PROCESS (What the New System Will Do)

### 4.1 Identifying Tax Removals

```
Tax removals identified by:
  ChargeCodes.RevenueType = 'TR'   (Tax Removal)
  AND FolioDetails.DRCR = 'C'

OR heuristic:
  Charge code name contains 'TAX REMOVE', 'TAX EXEMPT', 'TAX REVERSAL', 'TAX FREE'

Loading:
  SELECT fd.*
  FROM FolioDetails fd
  JOIN ChargeCodes cc ON fd.ChargeCodeId = cc.Id
  WHERE cc.RevenueType = 'TR'
  AND fd.DRCR = 'C'
  AND fd.FolioHeaderId IN (folios for reservation)
  AND fd.PostingDate BETWEEN @FromDate AND @ToDate
```

### 4.2 Validation Rules Applied

```
RULE-TR-001: Tax removal must have exemption record
  → Check: Is there a TaxExemptionCertificate record for this reservation?
           OR is the guest profile flagged as tax-exempt?
           OR does Remarks contain a recognizable exemption reference?
  → If none of the above: FLAG TaxRemovalWithNoExemption, Severity=HIGH
  → Note: After schema fix, TaxExemptionId field should be added to FolioDetails

RULE-TR-002: Tax removal must not exceed tax originally posted
  → Load all tax postings for this folio and date range
    (FolioWisePostingBreakUp.TaxAmount OR FolioDetails with tax charge codes)
  → Compare: SUM(tax removals) ≤ SUM(tax posted)
  → If removal > posted: FLAG TaxRemovalExceedsTaxPosted, Severity=HIGH

RULE-TR-003: Tax removal charge code must match the tax that was posted
  → The tax removal ChargeCodeId should correspond to the same tax type
    that was posted (e.g., VAT removal vs Service Charge removal)
  → Check ChargeCodes pairing: removal code should reference the original tax code
  → If mismatch: FLAG TaxRemovalChargeCodeMismatch, Severity=MEDIUM
```

### 4.3 Effect on Guest Ledger

```
Tax removal in GL:
  GL_Entry (original tax posting):
    RevenueType  = 'TX'
    DRCR         = 'D'
    DebitAmount  = tax amount

  GL_Entry (tax removal):
    RevenueType  = 'TR'
    DRCR         = 'C'
    CreditAmount = removed tax amount

Net effect on balance: tax is zeroed out for exempt guest.
Revenue reporting: tax removal shown as a separate line from base room revenue.
```

### 4.4 Writing Tax Removals to Guest Ledger

```
GL_Entry per tax removal:
  RevenueType  = 'TR'
  DRCR         = 'C'
  CreditAmount = removal amount
  DebitAmount  = 0
  SourceTable  = 'FolioDetails'
  SourceRowId  = FolioDetailId
  PostingDate  = removal date
```

---

## 5. ACCEPTANCE CRITERIA

### E-TR-01: Identify all tax removal lines
- Filter by ChargeCodes.RevenueType='TR' and DRCR='C'

### E-TR-02: Flag tax removal without exemption record
- No exemption record or profile flag → GL_IssueLog: TaxRemovalWithNoExemption

### E-TR-03: Flag tax removal exceeding tax posted
- Sum check → GL_IssueLog: TaxRemovalExceedsTaxPosted

### E-TR-04: Flag tax removal charge code mismatch
- Compare removal code to original tax code type → GL_IssueLog: TaxRemovalChargeCodeMismatch

### E-TR-05: Write GL_Entry per valid tax removal
- RevenueType='TR', DRCR='C'

---

## 6. OPEN QUESTIONS

| # | Question | Owner |
|---|----------|-------|
| OQ-TR-01 | Is there a TaxExemption table in HotelResWeb or is exemption tracked only in Remarks? | Dev investigation |
| OQ-TR-02 | Is guest profile flagged as tax-exempt in GuestProfile table? Which column? | Dev investigation |
| OQ-TR-03 | What charge code IDs are used for tax removal in the current system? | Business |
| OQ-TR-04 | Are there multiple tax types (VAT, service charge, tourism levy) that each need separate removal codes? | Business |

---

## 7. RELATED FILES

| File | Purpose |
|------|---------|
| [PROCESSING_RULES.md](../rules/PROCESSING_RULES.md) | RULE-TR-001 to 003, RULE-RR-004 |
| [02_ROOM_REVENUE.md](02_ROOM_REVENUE.md) | Tax on room revenue (RULE-RR-004) |
| [ERROR_LOG_DESIGN.md](../rules/ERROR_LOG_DESIGN.md) | TaxRemovalWithNoExemption, TaxRemovalExceedsTaxPosted |
