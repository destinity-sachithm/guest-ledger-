# Module 01 — Advance Deposits
**Revenue Type:** Advance Deposits
**Source Tables:** AdvanceRequestHeaders, AdvanceRequestDetails, AdvancePaymentLinks, FolioDetails, FolioWisePostingBreakUp
**Rules:** RULE-AD-001 through RULE-AD-007
**Status:** Analysis Complete | Rules Defined | PRD Written | Dev: Pending

---

## 1. WHAT IS AN ADVANCE DEPOSIT?

An advance deposit is money collected from a guest **before arrival** to secure a reservation.
It is a liability for the hotel — the hotel owes the guest either a stay or a refund.

At check-in, the advance is applied as a **credit** against the folio (reducing what the guest owes).
At checkout, the guest ledger balance should be zero (charges − advance applied − settlements = 0).

---

## 2. CURRENT SYSTEM PROCESS (How It Works Today)

```
Step 1 — Request Created
  Guest or agent requests advance payment.
  Record created in: AdvanceRequestHeaders
    CurrencyCode = guest's currency (LKR, USD, etc.)
    TotalAmount  = requested amount
    ConversionRateOnRequested = FX rate today
    Status = 'Pending'

Step 2 — Payment Received (Online via Sampath IPG)
  Guest pays via payment gateway link.
  SP: AdvanceRequestOnlinePaymentResponse_T_Save
    → Updates AdvancePaymentLinks (bank ref, card, status)
    → Marks AdvanceRequestHeaders.Status = 'Paid'
    → Stores: ConversionRateAtPayment

Step 2b — Payment Received (Offline/Manual)
  Front desk records cash/card advance.
  SP: Advance_Payment_T_Save
    → Creates FolioDetails row (DRCR='C') directly on folio
    → No separate AdvanceRequestHeaders record in some cases

Step 3 — Applied to Folio at Check-In
  Front desk applies the advance.
  SP: Reservation_T_AdvanceRequest_Save
    → Creates FolioDetails row: DRCR='C', RefDocNo = AdvanceDocNo
    → Updates FolioWisePostingBreakUp.AdvanceDeposit
    → !! No currency conversion check !!
    → !! Uses original request-time rate, not payment rate !!

Step 4 — Night Audit Picks Up Advance
  SP: Reservation_T_FolioWisePostingBreakUp_Save (called by DayEnd)
    → Reads FolioDetails advance credit rows
    → Sets FolioWisePostingBreakUp.AdvanceDeposit = sum of advance credits
    → !! Recalculates ALL nights, not just today (ISSUE-001) !!

Step 5 — Cancellation / Refund
  If advance must be refunded:
  SP: Advance_Payment_Cancellation_T_Save
    → Reverses FolioDetails credit
    → Creates refund payment entry
    → Marks AdvanceRequestHeaders.Status = 'Refunded'
    → !! No validation: refund amount ≤ paid amount (ADV-003) !!
```

---

## 3. IDENTIFIED ISSUES (Current System)

| Issue ID | Severity | Description |
|----------|----------|-------------|
| ADV-001 | HIGH | No FX policy — advance applied at wrong exchange rate |
| ADV-002 | HIGH | Currency mismatch between advance and folio not detected |
| ADV-003 | HIGH | Refund can exceed original advance amount |
| ADV-004 | MEDIUM | No partial advance application — entire advance on night 1 |
| ADV-005 | MEDIUM | No handling of excess advance (advance > total charges) |
| ADV-006 | MEDIUM | Room change after advance applied — credit not re-attributed |
| ADV-007 | MEDIUM | No validation guards before advance application |
| P002 | Process | Advance not reflected in real-time guest balance |
| ISSUE-001 | CRITICAL | DayEnd recalculates all nights → advance amounts recalculated incorrectly |

Full details: [ISSUES_ANALYSIS.md](../ISSUES_ANALYSIS.md)

---

## 4. CORRECT PROCESS (What the New System Will Do)

### 4.1 Loading Advances for a Reservation

```
For a selected date (D) and selected reservation (R):

1. Load AdvanceRequestHeaders WHERE ReservationHeaderId = R.Id
   AND Status IN ('Paid', 'Applied', 'PartiallyApplied')

2. For each advance:
   a. Get PaidAmount, CurrencyCode, ConversionRateAtPayment
   b. Get AppliedAmount from FolioDetails (DRCR='C', RefDocNo = DocNo)
   c. Get RefundedAmount from Advance_Payment_Cancellation records
   d. Calculate: RemainingAmount = PaidAmount - AppliedAmount - RefundedAmount

3. Validate each advance using RULE-AD-001 through RULE-AD-007

4. Write to GL_AdvanceTracking (one row per advance per processing run)
```

### 4.2 Currency Conversion (FX Policy)

The system will follow **Policy A — Receipt Rate** (IFRS 9 / IAS 21 compliant):

```
Advance paid: USD 500 at 100 LKR/USD  → LKR 50,000 received by hotel
Applied at:   USD 500 at 200 LKR/USD  → LKR 100,000 if using current rate

Policy A (Receipt Rate):
  → Credit folio: LKR 50,000   (what hotel actually received)
  → FX Gain: LKR 50,000        (recognized separately as gain)
  → Net folio credit: LKR 50,000

Policy B (Current Rate):
  → Credit folio: LKR 100,000  (current market value of USD 500)
  → FX Loss:  LKR 50,000       (hotel paying out more than received)
```

**Default Policy:** A (Receipt Rate) — configurable via `AdvanceDepositFXPolicy` setting.
**Where stored:** `GL_AdvanceTracking.FXPolicy`

### 4.3 Validation Rules Applied

```
RULE-AD-001: Is advance linked to an active reservation?
  → If ReservationHeaders.Status NOT IN ('Reserved','InHouse','CheckedOut') → FLAG

RULE-AD-002: Is advance reflected as a credit in running balance?
  → If advance Paid and not in FolioWisePostingBreakUp.AdvanceDeposit → AUTO-CORRECT

RULE-AD-003: Does refund exceed paid amount?
  → If SUM(RefundedAmount) > PaidAmount → FLAG: AdvanceRefundExceedsPaid

RULE-AD-004: Does advance currency match folio currency?
  → If AdvanceCurrencyCode ≠ FolioCurrencyCode AND no conversion in BreakUp → FLAG

RULE-AD-005: Is total advance > total folio charges?
  → If AppliedAmount > SUM(FolioCharges) → FLAG: AdvanceExcessDetected

RULE-AD-006: Is the advance applied more than once?
  → If COUNT(FolioDetails WHERE RefDocNo = AdvanceDocNo) > 1 → AUTO-CORRECT (keep one)

RULE-AD-007: Is FX rate recorded at application?
  → If CurrencyCode ≠ 'LKR' AND ExchangeRateAtApplication IS NULL → FLAG
```

### 4.4 Writing to Guest Ledger

For each **valid advance credit**, write one `GL_Entry` row:

```
RevenueType    = 'AD'           (Advance Deposit)
DRCR           = 'C'            (Credit — reduces guest balance)
CreditAmount   = AppliedAmountLKR  (converted using FX policy)
DebitAmount    = 0
SourceTable    = 'FolioWisePostingBreakUp'
SourceRowId    = FolioWisePostingBreakUpId
PostingDate    = date advance was applied
IsAutoCorrected = 0 (or 1 if corrected)
```

For each **corrected advance**, also write one `GL_CorrectionLog` row.
For each **flagged advance**, write one `GL_IssueLog` row.

---

## 5. ACCEPTANCE CRITERIA (Per Story)

### E5-AD-01: Load Advance Deposits for a Reservation
- Given a ReservationHeaderId and a date range
- System returns all advances: paid, applied, refunded
- Amounts: RequestedAmount, PaidAmount, AppliedAmount, RefundedAmount, RemainingAmount
- Each advance has its currency and the FX rate at payment time

### E5-AD-02: Validate Advance Currency vs Folio Currency
- If advance is in USD and folio is in LKR → detect mismatch
- Apply FX conversion using ExchangeRate table for the application date
- Log corrected LKR amount in GL_AdvanceTracking.AppliedAmountLKR

### E5-AD-03: Validate Refund Does Not Exceed Advance
- System checks: SUM(refunds) ≤ PaidAmount
- If over-refund found → create GL_IssueLog: AdvanceRefundExceedsPaid
- Do NOT auto-correct — requires human review

### E5-AD-04: Detect Double Application
- System checks: COUNT(FolioDetails WHERE RefDocNo = DocNo AND DRCR='C')
- If > 1 → keep first application, flag others as AdvanceDuplicateApplicationRemoved
- Create GL_CorrectionLog for each duplicate removed

### E5-AD-05: Detect Excess Advance
- System compares: TotalApplied vs SUM(GL_Entries for reservation, DRCR='D')
- If advance > charges → create GL_IssueLog: AdvanceExcessDetected
- System does NOT resolve this automatically

### E5-AD-06: Write Advance to GL_Entries
- For each valid advance credit: one GL_Entry row (RevenueType='AD', DRCR='C')
- Amount in LKR (base currency), using FX policy
- SourceTable + SourceRowId populated for traceability

### E5-AD-07: API — Get Advance Summary for Reservation
- `GET /api/advances/reservation/{id}` returns:
  - All advance records with lifecycle (requested → paid → applied → refunded)
  - Total applied, total refunded, remaining
  - Any issues flagged

---

## 6. SNAPSHOT TABLE: GL_AdvanceTracking

One row per advance per processing run.

```sql
AdvanceTrackingId     BIGINT PK IDENTITY
ProcessingRunId       BIGINT FK
ReservationHeaderId   INT
AdvanceDocNo          NVARCHAR(50)
RequestedAmount       DECIMAL(18,4)
RequestedCurrencyCode CHAR(3)
RequestedFXRate       DECIMAL(18,6)   -- rate at request time
PaidAmount            DECIMAL(18,4)
PaidCurrencyCode      CHAR(3)
PaidFXRate            DECIMAL(18,6)   -- rate at payment time
AppliedAmount         DECIMAL(18,4)
AppliedFXRate         DECIMAL(18,6)   -- rate at application time
AppliedAmountLKR      DECIMAL(18,4)   -- converted to base currency
FXPolicy              CHAR(1)         -- A or B
FXGainLoss            DECIMAL(18,4)   -- positive = gain, negative = loss
RefundedAmount        DECIMAL(18,4)
RemainingAmount       DECIMAL(18,4)
IssueFlags            NVARCHAR(MAX)   -- JSON array of issue codes found
Status                NVARCHAR(20)    -- Clean / Corrected / Flagged
CreatedAt             DATETIME
```

---

## 7. OPEN QUESTIONS

| # | Question | Owner |
|---|----------|-------|
| OQ-AD-01 | Confirm FX policy: Receipt Rate (A) or Current Rate (B)? | Business |
| OQ-AD-02 | Excess advance policy: refund, carry over, or manual decision? | Business |
| OQ-AD-03 | Are offline (manual) advances always in AdvanceRequestHeaders or sometimes only in FolioDetails? | Dev investigation |
| OQ-AD-04 | For group bookings with multiple folios, which folio gets the advance? | Business |

---

## 8. RELATED FILES

| File | Purpose |
|------|---------|
| [ISSUES_ANALYSIS.md](../ISSUES_ANALYSIS.md) | ADV-001 through ADV-007 detail |
| [PROCESSING_RULES.md](../rules/PROCESSING_RULES.md) | RULE-AD-001 through RULE-AD-007 |
| [ERROR_LOG_DESIGN.md](../rules/ERROR_LOG_DESIGN.md) | Issue types and correction types |
| [ARCHITECTURE.md](../architecture/ARCHITECTURE.md) | GL_AdvanceTracking table design |
| [EPICS.md](../EPICS.md) | EPIC 5: Advances, Settlements & Transfers |
