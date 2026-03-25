# Module 04 — Settlements & Payments
**Revenue Type:** Settlements / Payments
**Source Tables:** SettledFolios, FolioDetails (settlement lines), FolioHeader
**Rules:** RULE-ST-001, RULE-ST-002
**Status:** Rules Defined | PRD Written | Dev: Pending

---

## 1. WHAT IS A SETTLEMENT?

A settlement is a **payment** made by the guest (or a third party) to clear the folio balance.
Settlements reduce the outstanding balance. Common settlement methods:
- Cash
- Credit card (Visa, Mastercard, Amex)
- City ledger transfer (company account)
- Travel agent voucher
- Complimentary (hotel-absorbed cost)
- Transfer to another folio

A fully settled folio has balance = 0.
A partially settled folio has a remaining outstanding balance.

---

## 2. CURRENT SYSTEM PROCESS (How It Works Today)

```
Step 1 — Payment Received
  Cashier records payment at checkout (or during stay for interim payment):
  SettledFolios row created:
    FolioHeaderId     → which folio
    SettlementMethod  → Cash / Card / City Ledger / etc.
    Amount            → payment amount
    CurrencyId        → currency of payment
    ConvertionRate    → FX rate if FC payment
    SettlementDate    → when paid
    UserId            → who posted it

Step 2 — Balance Check (Currently Missing — ISSUE-009)
  !! No validation that settlement ≤ outstanding balance
  !! No enforcement that balance = 0 at checkout
  !! Reservation can check out with open balance

Step 3 — City Ledger Transfer
  If guest account is on city ledger (company billing):
  FolioDetails row with specific charge code for city ledger transfer
  → Balance moves from guest ledger to city ledger
  → Guest ledger balance = 0, city ledger balance increases

Step 4 — Complimentary
  If room is complimentary (COMP rate):
  Settlement posted as 'Complimentary' method = hotel absorbs the cost
  → Revenue still recognized, but payment = hotel internal credit
```

---

## 3. IDENTIFIED ISSUES (Current System)

| Issue ID | Severity | Description |
|----------|----------|-------------|
| ISSUE-009 | MEDIUM | No "balance = 0 at checkout" enforcement |
| P001 | Process | No formal opening balance concept per reservation per day |
| RULE-ST-001 | HIGH risk | Settlement can exceed outstanding balance — no validation |

---

## 4. CORRECT PROCESS (What the New System Will Do)

### 4.1 Loading Settlements for a Reservation

```
For selected reservation and date range:

1. Load SettledFolios WHERE FolioHeaderId IN (folios for this reservation)
   AND SettlementDate BETWEEN FromDate AND ToDate

2. Load FolioDetails WHERE ChargeCodeId = SettlementChargeCode AND DRCR='C'
   (some systems post settlement as a FolioDetails credit line)

3. For each settlement:
   a. Convert to LKR if FC payment (using SettlementDate FX rate)
   b. Compare against outstanding balance at settlement date (RULE-ST-001)
   c. Check checkout balance is zero (RULE-ST-002 / RULE-CO-001)
```

### 4.2 Validation Rules Applied

```
RULE-ST-001: Settlement must not exceed outstanding balance
  → Calculate: OutstandingBalance = SUM(GL_Entries.DebitAmount) - SUM(GL_Entries.CreditAmount)
               (as of settlement date, before this settlement)
  → If SettlementAmount > OutstandingBalance + 0.01: FLAG OverSettlement

RULE-ST-002: Partial settlement + checkout = flag
  → If settlement is partial (RemainingBalance > 0.01)
     AND ReservationHeaders.Status = 'CheckedOut'
  → FLAG CheckoutWithOpenBalance (CRITICAL)

RULE-CO-001: Checked-out reservation must have zero closing balance
  → After all settlements applied:
     If ClosingBalance ≠ 0 AND Status = 'CheckedOut'
  → FLAG CheckoutBalanceNotZero (CRITICAL)
```

### 4.3 City Ledger Transfer Handling

```
City ledger transfer is a special settlement type:
  → Guest ledger balance moves to zero (payment recorded on guest ledger)
  → City ledger (accounts receivable) balance increases by same amount
  → For Guest Ledger purposes: treat as a full settlement
  → GL_Entry: DRCR='C', RevenueType='ST', Amount=transfer amount

The new system does NOT manage city ledger — only records the transfer for balance purposes.
```

### 4.4 Complimentary Handling

```
COMP reservations:
  → Room revenue is still posted (RR GL_Entry with DebitAmount)
  → Settlement posted as 'Complimentary' (hotel absorbs cost)
  → GL_Entry: DRCR='C', RevenueType='CM', Amount=room revenue

For guest ledger: balance = 0 (comp settlement = full payment)
For revenue reporting: room revenue still counted (not zeroed out)
```

### 4.5 Writing Settlements to Guest Ledger

```
GL_Entry per settlement:
  RevenueType  = 'ST'  (Settlement) or 'CM' (Complimentary) or 'CL' (City Ledger)
  DRCR         = 'C'   (Credit — reduces guest balance)
  CreditAmount = settlement amount in LKR (converted if FC)
  SourceTable  = 'SettledFolios'
  SourceRowId  = SettledFolioId
  PostingDate  = SettlementDate
```

---

## 5. ACCEPTANCE CRITERIA

### E5-ST-01: Load settlements for reservation
- Returns all SettledFolios rows for the reservation's folios in date range
- Includes: amount, method, currency, FX conversion to LKR

### E5-ST-02: Validate settlement does not exceed balance
- Calculates outstanding balance at settlement date from existing GL_Entries
- If over-settlement: GL_IssueLog: OverSettlement, Severity=HIGH

### E5-ST-03: Flag checkout with open balance
- For checked-out reservations: verify ClosingBalance = 0 after all settlements
- If non-zero: GL_IssueLog: CheckoutBalanceNotZero, Severity=CRITICAL

### E5-ST-04: Handle city ledger transfer
- Recognize CL transfer as full settlement for guest ledger balance
- GL_Entry: RevenueType='CL', DRCR='C'

### E5-ST-05: Write GL_Entry per settlement
- One row per settlement, correctly typed

---

## 6. OPEN QUESTIONS

| # | Question | Owner |
|---|----------|-------|
| OQ-ST-01 | Is the settlement table called SettledFolios or is it FolioDetails with a specific charge code? Need to confirm exact table. | Dev investigation |
| OQ-ST-02 | How are split payments (e.g., 50% cash + 50% card) stored — one row or two rows? | Dev investigation |
| OQ-ST-03 | For FC settlements — which FX rate is used? Same-day rate from ExchangeRate table? | Business |
| OQ-ST-04 | What charge code identifies a city ledger transfer in FolioDetails? | Dev investigation |

---

## 7. RELATED FILES

| File | Purpose |
|------|---------|
| [ISSUES_ANALYSIS.md](../ISSUES_ANALYSIS.md) | ISSUE-009, P001 |
| [PROCESSING_RULES.md](../rules/PROCESSING_RULES.md) | RULE-ST-001, 002, RULE-CO-001 |
| [EPICS.md](../EPICS.md) | EPIC 5: Advances, Settlements & Transfers; EPIC 6: Balance Engine |
