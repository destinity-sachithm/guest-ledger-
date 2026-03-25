# Guest Ledger — Error & Issue Log Design
**Version:** 1.0
**Date:** 2026-03-17
**Author:** Architecture Agent

---

## 1. PURPOSE

Every time the processing pipeline finds a problem or makes a correction, it must be recorded.
This document defines exactly what gets logged, where, and how to use those logs.

There are two separate logs:
- **GL_IssueLog** — problems the system found but could NOT fix (needs human)
- **GL_Corrections** — problems the system found and DID fix automatically

---

## 2. GL_IssueLog — Issue Severity Levels

| Severity | Meaning | Example |
|----------|---------|---------|
| CRITICAL | Guest balance is wrong at checkout; financial impact | CheckoutBalanceNotZero, OverSettlement |
| HIGH | Revenue figure is likely wrong; needs urgent fix | RateMismatch, UnbalancedVoid, MissingBreakupRow |
| MEDIUM | Classification or data quality problem | UnclassifiedChargeCode, PostingDateOutOfStay |
| LOW | Minor data quality, no direct financial impact | TransferLogMissing |

---

## 3. GL_IssueLog — Issue Types

| IssueType | Rule | Meaning |
|-----------|------|---------|
| `MissingBreakupRow` | RULE-RR-001 | No room revenue breakup row for a stay night |
| `RateMismatch` | RULE-RR-003 | Posted rate ≠ contracted rate |
| `MissingTax` | RULE-RR-004 | Tax not applied on room revenue (tax rate unknown) |
| `UnclassifiedChargeCode` | RULE-RR-005, RULE-EP-001 | Charge code has no RevenueType |
| `UnbalancedVoid` | RULE-EP-003 | Void without matching reversal |
| `PostingDateOutOfStay` | RULE-EP-005 | Charge posted outside stay dates |
| `AdvanceOrphanedFromReservation` | RULE-AD-001 | Advance not linked to a valid reservation |
| `AdvanceRefundExceedsPaid` | RULE-AD-003 | Total refunded > original advance paid |
| `AdvanceCurrencyMismatch` | RULE-AD-004 | Advance currency ≠ folio currency, no conversion applied |
| `AdvanceExcessDetected` | RULE-AD-005 | Advance total > total folio charges |
| `AdvanceFXRateNotRecorded` | RULE-AD-007 | FC advance applied with no FX rate logged |
| `OverSettlement` | RULE-ST-001 | Settlement > outstanding balance |
| `CheckoutWithOpenBalance` | RULE-ST-002 | Partial payment, reservation checked out |
| `CheckoutBalanceNotZero` | RULE-CO-001 | Checked-out guest has non-zero balance |
| `TransferLogMissing` | RULE-FT-001 | Room change with no transfer log |
| `FolioSplitAmountMismatch` | RULE-FT-002 | Split folio amounts don't add up |
| `MissingPackageBreakup` | RULE-PK-001 | Package rate posted without F&B split |
| `DiscountUnauthorized` | RULE-DC-001 | Discount has no authorization record |
| `DiscountWithNoOriginalCharge` | RULE-DC-002 | Discount line with no matching original charge |
| `DiscountExceedsCharge` | RULE-DC-003 | Discount amount > original charge amount |
| `RebateWithNoReason` | RULE-RB-001 | Rebate has no reason code or remarks |
| `RebateWithNoOriginalPosting` | RULE-RB-002 | Rebate cannot be traced to an original charge |
| `RebateExceedsOriginalPosting` | RULE-RB-003 | Rebate amount > original posting |
| `RefundWithNoOriginalCharge` | RULE-RF-001 | Refund not linked to original charge via RefDocNo |
| `RefundExceedsOriginalCharge` | RULE-RF-002 | Refund amount > original charge |
| `RefundUnauthorized` | RULE-RF-003 | Refund has no authorization record |
| `TaxRemovalWithNoExemption` | RULE-TR-001 | Tax removed without exemption certificate |
| `TaxRemovalExceedsTaxPosted` | RULE-TR-002 | Tax removal > tax originally posted |
| `TaxRemovalChargeCodeMismatch` | RULE-TR-003 | Tax removal code doesn't match any tax posted |
| `GroupSettlementAmountMismatch` | RULE-GS-001 | Group payment ≠ sum of all folio balances |
| `GroupFolioNotFullySettled` | RULE-GS-002 | One or more group folios unsettled after payment |
| `GroupSettlementNoMasterFolio` | RULE-GS-003 | Group settlement has no master folio reference |

---

## 4. GL_Corrections — Correction Types

| CorrectionType | Rule | What Was Fixed |
|----------------|------|---------------|
| `DuplicateBreakupRemoved` | RULE-RR-002 | Extra duplicate BreakUp row removed |
| `TaxCalculatedAndAdded` | RULE-RR-004 | Tax was missing; calculated and added |
| `RoomChangeReallocation` | RULE-RR-006 | Revenue reallocated to correct room after room change |
| `DrCrSignFlipped` | RULE-EP-002 | Wrong debit/credit sign corrected |
| `AdminCorrectionApplied` | RULE-EP-004 | Admin_ExtraPostingIssues fix applied |
| `AdvanceAppliedToBalance` | RULE-AD-002 | Advance deposit credited to guest balance |
| `AdvanceDuplicateApplicationRemoved` | RULE-AD-006 | Duplicate advance credit line removed from folio |
| `MissingBalanceRowCreated` | RULE-CO-002 | Balance row was missing; calculated and created |

---

## 5. ISSUE STATUS LIFECYCLE

```
  [Open]
     │
     ├── Human reviews the issue
     │
     ├── Fix applied in front-office system
     │
     ├── Human marks Resolved: PUT /api/issues/{id}/resolve
     │
     └── [Resolved] ── or ── [Ignored] (not a real issue after investigation)
```

---

## 6. HOW ISSUES APPEAR IN PROCESSING LOG

When a reservation is processed, GL_ProcessingLog records:

```
ReservationHeaderId: 1234
Status: HasIssues
IssueCount: 2
CorrectionCount: 1
Notes: |RULE-RR-003:RateMismatch on 2026-03-10| |RULE-RR-004:TaxCalculatedAndAdded on 2026-03-10|
```

---

## 7. PROCESSING RUN STATUS FLOW

```
[Running] → [Completed]
          → [Failed]       (unexpected exception, partial data written)
          → [CompletedWithIssues]  (finished but issues found — normal operation)
```

`CompletedWithIssues` is normal and expected. It means the pipeline ran successfully
and found things to flag — not that something crashed.

---

## 8. WHAT A DEVELOPER / AUDITOR SEES

### Example: Issue Record
```json
{
  "GL_IssueId": 45,
  "ReservationHeaderId": 1234,
  "FolioHeaderId": 567,
  "PostingDate": "2026-03-10",
  "IssueType": "RateMismatch",
  "Severity": "HIGH",
  "Description": "Room rate posted (1500.00) does not match contracted rate (1800.00) on 2026-03-10 for Reservation 1234.",
  "AffectedTable": "FolioWisePostingBreakUp",
  "AffectedRowId": 9901,
  "ExpectedValue": "1800.00",
  "ActualValue": "1500.00",
  "Status": "Open"
}
```

### Example: Correction Record
```json
{
  "GL_CorrectionId": 12,
  "ReservationHeaderId": 1234,
  "PostingDate": "2026-03-10",
  "CorrectionType": "DuplicateBreakupRemoved",
  "Description": "Duplicate FolioWisePostingBreakUp row found for Reservation 1234 on 2026-03-10. Kept row ID 9901, removed row ID 9902.",
  "AffectedTable": "FolioWisePostingBreakUp",
  "AffectedRowId": 9902,
  "ValueBefore": "RoomAmount=1800.00 (duplicate)",
  "ValueAfter": "Removed — single row kept",
  "ConfidenceLevel": "HIGH"
}
```

---

## 9. QUERYING ISSUES — COMMON FILTERS

```
GET /api/issues?severity=CRITICAL
GET /api/issues?issueType=RateMismatch
GET /api/issues?date=2026-03-10
GET /api/issues?reservationId=1234
GET /api/issues?status=Open
GET /api/issues?status=Open&severity=CRITICAL   (most urgent list)
```

---

## 10. RULES FOR WRITING GOOD ISSUE DESCRIPTIONS

Every issue description must answer:
1. **What** is wrong (specific values)
2. **Where** it is (table, row ID, reservation, date)
3. **Why** it might have happened (possible cause)
4. **What** should be checked to fix it

Bad: `"Rate mismatch found"`
Good: `"Room rate posted (1500.00) does not match contracted rate (1800.00) on 2026-03-10 for Reservation 1234, Folio 567. Possible cause: rate change applied in system but not reflected in night audit run. Check if a manual rate change was applied after night audit."`
