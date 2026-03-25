# Module 03 — Extra Postings (F&B, Laundry, Miscellaneous)
**Revenue Type:** Extra Postings
**Source Table:** ExtraPostingDetails
**Rules:** RULE-EP-001 through RULE-EP-005
**Status:** Rules Defined | PRD Written | Dev: Pending

---

## 1. WHAT ARE EXTRA POSTINGS?

Extra postings are all charges on a folio that are **not room revenue**.
Examples:
- Food & Beverage (restaurant, room service, minibar)
- Laundry / dry cleaning
- Spa / wellness services
- Telephone / internet
- Car parking
- Miscellaneous (printouts, lost key, etc.)

These are posted by outlet staff or front desk during the stay.
Source table: `ExtraPostingDetails`

---

## 2. CURRENT SYSTEM PROCESS (How It Works Today)

```
Step 1 — Posting Created
  Outlet staff or front desk posts a charge:
  ExtraPostingDetails row created:
    ReservationHeaderId → links to reservation
    FolioHeaderId       → which folio
    ChargeCodeId        → what type of charge
    Amount              → charge amount
    DRCR                → 'D' for charge, 'C' for credit/rebate
    PostingDate         → when posted
    UserId              → who posted it

Step 2 — Void Processing (Current Problem)
  When a posting is voided:
  → Row is PHYSICALLY DELETED from ExtraPostingDetails (ISSUE-003)
  → No IsVoided flag, no audit trail
  → Workaround: Some voided postings are moved to Admin_ExtraPostingIssues manually

Step 3 — Night Audit
  FolioWisePostingBreakUp_Save reads ExtraPostingDetails:
  → FnBRevenue in BreakUp = SUM of F&B charge codes for that night
  → ExtraRevenue in BreakUp = SUM of misc charge codes for that night
  → (This is where extra postings become part of the nightly breakdown)

Step 4 — Admin Corrections
  If an extra posting was wrong, admin creates a record in:
  Admin_ExtraPostingIssues — with correction details
  → The system does NOT automatically apply these (ISSUE-007)
```

---

## 3. IDENTIFIED ISSUES (Current System)

| Issue ID | Severity | Description |
|----------|----------|-------------|
| ISSUE-003 | HIGH | Hard delete for voids — no audit trail, no reversal tracking |
| ISSUE-006 | HIGH | ChargeCodes.RevenueType not populated — cannot classify postings |
| ISSUE-007 | MEDIUM | Admin correction table entries not auto-applied |

Full details: [ISSUES_ANALYSIS.md](../ISSUES_ANALYSIS.md)

---

## 4. CORRECT PROCESS (What the New System Will Do)

### 4.1 Loading Extra Postings for a Date Range

```
For selected date range and reservation:

1. Load ExtraPostingDetails WHERE:
   PostingDate BETWEEN FromDate AND ToDate
   AND ReservationHeaderId = (selected OR all in-house)
   AND (IsVoided = 0 OR IsVoided IS NULL)   -- handle both old and new schema

2. Load Admin_ExtraPostingIssues for same reservation
   → Apply admin corrections before validation (RULE-EP-004)

3. For each extra posting:
   a. Classify by RevenueType via ChargeCode (RULE-EP-001)
   b. Validate DR/CR sign is correct (RULE-EP-002)
   c. Check posting date is within stay (RULE-EP-005)

4. Check for voids/reversals (RULE-EP-003)
```

### 4.2 Validation Rules Applied

```
RULE-EP-001: Charge code must be valid and classified
  → Look up ChargeCodeId in ChargeCodes
  → If missing OR RevenueType NULL: FLAG UnclassifiedChargeCode

RULE-EP-002: DR/CR sign must match charge code type
  → Charges (F&B, laundry) must be DRCR='D'
  → Credits (rebates, discounts posted via extra posting) must be DRCR='C'
  → If sign is wrong: AUTO-CORRECT DrCrSignFlipped (log correction)
  → If charge code type unknown: FLAG instead

RULE-EP-003: Voided posting must have matching reversal
  → Find any posting that was deleted (gap in ID sequence) OR IsVoided=1
  → Check for reversal: same amount, same code, opposite DRCR on same/next date
  → If void exists with no reversal: FLAG UnbalancedVoid

RULE-EP-004: Admin corrections must be applied
  → Join Admin_ExtraPostingIssues on ExtraPostingDetailsId
  → If correction record found: apply correction amount/code before writing to GL
  → Log each applied correction in GL_Corrections: AdminCorrectionApplied

RULE-EP-005: Posting date must be within reservation stay
  → Check PostingDate BETWEEN ReservationHeaders.CheckIn AND ReservationHeaders.CheckOut
  → If outside stay: FLAG PostingDateOutOfStay
  → (Exception: checkout day postings are valid up to checkout time)
```

### 4.3 Revenue Classification from ChargeCode

```
ChargeCodes.RevenueType values:
  F  → Food & Beverage (FnBRevenue in GL_Entry)
  L  → Laundry / dry cleaning
  S  → Spa / wellness
  P  → Parking
  T  → Telephone / internet
  M  → Miscellaneous
  D  → Discount (credit line)
  RB → Rebate (credit line)
  RF → Refund (credit line)

Each maps to GL_Entry.RevenueType:
  F  → 'FB'
  L  → 'LN'
  S  → 'SP'
  P  → 'PK'
  T  → 'TL'
  M  → 'EX'
  D  → 'DC'  (handled in Module 05)
  RB → 'RB'  (handled in Module 06)
  RF → 'RF'  (handled in Module 07)
```

### 4.4 Writing Extra Postings to Guest Ledger

For each validated extra posting, write one GL_Entry row:

```
RevenueType  = mapped from ChargeCodes.RevenueType
DRCR         = from ExtraPostingDetails.DRCR (corrected if RULE-EP-002 fired)
DebitAmount  = Amount if DRCR='D', else 0
CreditAmount = Amount if DRCR='C', else 0
SourceTable  = 'ExtraPostingDetails'
SourceRowId  = ExtraPostingDetailsId
PostingDate  = ExtraPostingDetails.PostingDate
IsAutoCorrected = 1 if any rule corrected this entry
```

---

## 5. ACCEPTANCE CRITERIA

### E4-EP-01: Load all extra postings for date range
- Excludes voided/deleted rows
- Applies admin corrections before validation

### E4-EP-02: Classify each posting by RevenueType
- Joins ChargeCode → RevenueType
- Unclassified ones → GL_IssueLog: UnclassifiedChargeCode

### E4-EP-03: Validate and auto-correct DR/CR sign
- Known charge types with wrong sign → AUTO-CORRECT
- Unknown types with wrong sign → FLAG

### E4-EP-04: Detect void without reversal
- Identifies orphaned voids → GL_IssueLog: UnbalancedVoid

### E4-EP-05: Apply admin corrections
- Admin_ExtraPostingIssues entries applied → GL_Corrections: AdminCorrectionApplied

### E4-EP-06: Flag out-of-stay postings
- PostingDate outside CheckIn–CheckOut → GL_IssueLog: PostingDateOutOfStay

### E4-EP-07: Write GL_Entry per valid posting
- One row per posting, correctly typed and signed

---

## 6. OPEN QUESTIONS

| # | Question | Owner |
|---|----------|-------|
| OQ-EP-01 | After soft-delete columns are added, how do we detect voids in OLD data (before the schema fix)? Use ID gap analysis or the Admin_ExtraPostingIssues table? | Dev investigation |
| OQ-EP-02 | What is the full list of active charge code IDs and their intended RevenueType? Need a mapping table. | Business |
| OQ-EP-03 | Are there posting codes that should always be DRCR='C' (internal rebate codes)? | Business |

---

## 7. RELATED FILES

| File | Purpose |
|------|---------|
| [ISSUES_ANALYSIS.md](../ISSUES_ANALYSIS.md) | ISSUE-003, 006, 007 |
| [PROCESSING_RULES.md](../rules/PROCESSING_RULES.md) | RULE-EP-001 to 005 |
| [EPICS.md](../EPICS.md) | EPIC 4: Extra Postings Pipeline |
