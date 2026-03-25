# Module 02 — Room Revenue
**Revenue Type:** Room Revenue
**Source Table:** FolioWisePostingBreakUp (PRIMARY) — never FolioDetails directly
**Rules:** RULE-RR-001 through RULE-RR-006, RULE-PK-001
**Status:** Rules Defined | PRD Written | Dev: Pending

---

## 1. WHAT IS ROOM REVENUE?

Room revenue is the nightly charge for a guest's room. It is the core revenue line of any hotel stay.
It must be calculated once per night per folio, at the contracted rate, with correct tax applied.

Room revenue is **not** what appears in FolioDetails as a raw charge line.
Room revenue is what `FolioWisePostingBreakUp` produces — a per-night breakdown across the entire stay.

---

## 2. CURRENT SYSTEM PROCESS (How It Works Today)

```
Step 1 — Reservation Created
  ReservationHeaders created with:
    RateCodeHeaderId → links to contracted rate
    CheckIn, CheckOut → stay dates
    RoomId → assigned room
    NoOfAdults, NoOfChildren → occupancy
    MealPlanId → if inclusive package (MAP, AP, BB, etc.)

Step 2 — Night Audit Runs
  DayEnd_CompleteDayEnd calls:
  → Reservation_T_FolioWisePostingBreakUp_Save
       For each in-house reservation:
         Reads: RateCodeHeader.BaseRate (room rate)
         Reads: MealPlanId → splits into RoomRevenue + FnBRevenue
         Reads: TaxGroupId → calculates tax
         Writes: FolioWisePostingBreakUp row per night
           RoomRevenue    = room component
           FnBRevenue     = meal plan component
           TaxAmount      = calculated tax
           AdvanceDeposit = any advance credits

Step 3 — Issues with Current Process
  !! @IsAtDayend not passed = ALL nights recalculated every night (ISSUE-001)
  !! Duplicate WHERE conditions = same reservation processed twice (ISSUE-002)
  !! Room change not handled = old room rates persist after room move (ISSUE-008)
  !! Revenue queried from FolioDetails in some reports instead of BreakUp (ISSUE-005)
```

---

## 3. IDENTIFIED ISSUES (Current System)

| Issue ID | Severity | Description |
|----------|----------|-------------|
| ISSUE-001 | CRITICAL | DayEnd calls BreakUp_Save without @IsAtDayend=1 — recalculates all nights |
| ISSUE-002 | CRITICAL | Duplicate reservations in BreakUp → doubled room revenue |
| ISSUE-005 | HIGH | Some reports use FolioDetails instead of FolioWisePostingBreakUp |
| ISSUE-008 | MEDIUM | Room change may leave old room's rate in BreakUp for post-change nights |
| P003 | Process | Package breakup (room vs F&B) may be wrong if charge code on rate plan is incorrect |

Full details: [ISSUES_ANALYSIS.md](../ISSUES_ANALYSIS.md)

---

## 4. CORRECT PROCESS (What the New System Will Do)

### 4.1 Loading Room Revenue for a Date Range

```
For selected date range (FromDate → ToDate), selected property, selected reservation (optional):

1. Load FolioWisePostingBreakUp WHERE:
   PostingDate BETWEEN FromDate AND ToDate
   AND ReservationHeaderId = (selected OR all in-house)

2. For each BreakUp row:
   a. Check for duplicates (RULE-RR-002) → AUTO-CORRECT
   b. Compare RoomRevenue to contracted rate in ReservationHeaders (RULE-RR-003)
   c. Check TaxAmount is present and correct (RULE-RR-004)
   d. Validate ChargeCodeId exists and RevenueType is classified (RULE-RR-005)
   e. Check if room changed on or before PostingDate (RULE-RR-006)

3. Write each validated night as GL_Entry rows
```

### 4.2 Validation Rules Applied

```
RULE-RR-001: BreakUp row must exist for every night of stay
  → If missing: FLAG MissingBreakupRow (CRITICAL — revenue for that night is unknown)

RULE-RR-002: No duplicate BreakUp rows for same (ReservationHeaderId, FolioHeaderId, PostingDate)
  → If duplicates found: AUTO-CORRECT — keep highest ID row, log removed rows in GL_Corrections

RULE-RR-003: RoomRevenue in BreakUp must match contracted rate (± tolerance 0.01)
  → How to check: ReservationHeaders.RateCodeHeaderId → RateCodeHeader.BaseRate
  → If mismatch: FLAG RateMismatch (cannot auto-correct — rate changes are intentional)

RULE-RR-004: Tax must be applied on room revenue
  → Load TaxGroupId from ReservationHeaders or RateCodeHeader
  → Expected tax = RoomRevenue × TaxRate%
  → If TaxAmount = 0 but TaxRate > 0: AUTO-CORRECT (calculate and add tax entry)
  → If TaxRate unknown (TaxGroupId null): FLAG MissingTax

RULE-RR-005: ChargeCodeId must exist in ChargeCodes with RevenueType populated
  → If ChargeCode missing or RevenueType NULL: FLAG UnclassifiedChargeCode

RULE-RR-006: Room change — BreakUp for post-change dates must use new room rate
  → Check Folio_TransferLog for room change on or before PostingDate
  → If BreakUp still has old RoomId after change: AUTO-CORRECT using GetLatestRoomIdByReservationHeaderId

RULE-PK-001: Package rates must have F&B component in BreakUp
  → If MealPlanId is set (MAP, AP, BB) but FnBRevenue = 0: FLAG MissingPackageBreakup
```

### 4.3 Rate Comparison Logic

```
ContractedRate = RateCodeHeader.BaseRate (for the applicable date range)
PostedRate     = FolioWisePostingBreakUp.RoomRevenue

Tolerance = 0.01 LKR (rounding)

If |ContractedRate - PostedRate| > 0.01:
  → FLAG: RateMismatch
  → GL_IssueLog:
      ExpectedValue = ContractedRate
      ActualValue   = PostedRate
      Description   = "Room rate posted (X) does not match contracted rate (Y) on [date] for Reservation [id]"

Note: Rate change events (admin rate updates) are stored in Admin_Folio_RatesUpdated.
      Check this table first — if rate was officially changed, the new rate IS correct.
```

### 4.4 Tax Calculation Logic

```
TaxGroupId from ReservationHeaders or RateCodeHeader
→ Look up TaxGroup → TaxRate%

Expected Tax = ROUND(RoomRevenue × TaxRate / 100, 2)
Actual Tax   = FolioWisePostingBreakUp.TaxAmount

If Actual = 0 AND Expected > 0:
  → AUTO-CORRECT: write corrected TaxAmount in GL_Entry
  → Log in GL_Corrections: TaxCalculatedAndAdded

If |Expected - Actual| > 0.01:
  → FLAG: TaxAmountMismatch
```

### 4.5 Writing Room Revenue to Guest Ledger

For each validated night, write **two** GL_Entry rows:

```
Row 1 — Room Revenue
  RevenueType  = 'RR'
  DRCR         = 'D'    (Debit — charge to guest)
  DebitAmount  = RoomRevenue (corrected if needed)
  SourceTable  = 'FolioWisePostingBreakUp'
  SourceRowId  = FolioWisePostingBreakUpId
  PostingDate  = BreakUp.PostingDate

Row 2 — Tax on Room Revenue
  RevenueType  = 'TX'
  DRCR         = 'D'
  DebitAmount  = TaxAmount (corrected if needed)
  SourceTable  = 'FolioWisePostingBreakUp'
  SourceRowId  = FolioWisePostingBreakUpId
  PostingDate  = BreakUp.PostingDate

Row 3 (if package) — F&B Component
  RevenueType  = 'FB'
  DRCR         = 'D'
  DebitAmount  = FnBRevenue
  SourceTable  = 'FolioWisePostingBreakUp'
  SourceRowId  = FolioWisePostingBreakUpId
```

---

## 5. ACCEPTANCE CRITERIA

### E3-RR-01: Load BreakUp rows for date range
- Given FromDate, ToDate, PropertyId (optional ReservationHeaderId)
- Returns all FolioWisePostingBreakUp rows in range, no duplicates

### E3-RR-02: Detect missing BreakUp row
- For each night in a reservation's stay within the date range
- If no BreakUp row exists → GL_IssueLog: MissingBreakupRow, Severity=HIGH

### E3-RR-03: Detect and remove duplicate BreakUp rows
- If 2+ rows for same (ResHeaderId, FolioHeaderId, PostingDate)
- Keep highest ID, log rest as DuplicateBreakupRemoved in GL_Corrections

### E3-RR-04: Detect rate mismatch
- Compare BreakUp.RoomRevenue to RateCodeHeader.BaseRate (adjusted for Admin_Folio_RatesUpdated)
- If mismatch > 0.01: GL_IssueLog: RateMismatch, ExpectedValue=contracted, ActualValue=posted

### E3-RR-05: Auto-correct missing tax
- If TaxAmount = 0 and TaxGroupId has TaxRate > 0
- Calculate correct tax, write corrected amount in GL_Entry
- Log in GL_Corrections: TaxCalculatedAndAdded

### E3-RR-06: Detect unclassified charge code
- If ChargeCodeId not in ChargeCodes or RevenueType = NULL
- GL_IssueLog: UnclassifiedChargeCode, Severity=MEDIUM

### E3-RR-07: Detect package breakup missing
- If MealPlanId on reservation is not null (BB/MAP/AP) but FnBRevenue = 0
- GL_IssueLog: MissingPackageBreakup, Severity=MEDIUM

### E3-RR-08: Write GL_Entry for each valid room revenue night
- One row per night: RR + TX + FB (if applicable)
- IsAutoCorrected = 1 if any correction was applied

---

## 6. OPEN QUESTIONS

| # | Question | Owner |
|---|----------|-------|
| OQ-RR-01 | How are rate changes mid-stay stored? Admin_Folio_RatesUpdated or another table? | Dev investigation |
| OQ-RR-02 | Is TaxGroupId always on RateCodeHeader or can it differ per reservation? | Dev investigation |
| OQ-RR-03 | Meal plan component — is it stored in FolioWisePostingBreakUp.FnBRevenue always, or only for inclusive rates? | Dev investigation |
| OQ-RR-04 | What is the tolerance allowed for rate rounding differences (0.01 LKR)? | Business confirmation |

---

## 7. RELATED FILES

| File | Purpose |
|------|---------|
| [ISSUES_ANALYSIS.md](../ISSUES_ANALYSIS.md) | ISSUE-001, 002, 005, 008 |
| [PROCESSING_RULES.md](../rules/PROCESSING_RULES.md) | RULE-RR-001 to 006, RULE-PK-001 |
| [ARCHITECTURE.md](../architecture/ARCHITECTURE.md) | GL_Entries table design |
| [EPICS.md](../EPICS.md) | EPIC 3: Room Revenue Pipeline |
