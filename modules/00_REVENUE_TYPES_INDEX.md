# Guest Ledger — Revenue Types Index
**Purpose:** One entry per revenue type. Track process, issues, rules, and PRD status.
**Updated:** 2026-03-17

---

## Revenue Type Coverage

| # | Revenue Type | Source Table(s) | Rules | Module File | Status |
|---|-------------|----------------|-------|-------------|--------|
| 1 | Room Revenue | FolioWisePostingBreakUp | RULE-RR-* | [02_ROOM_REVENUE.md](02_ROOM_REVENUE.md) | PRD Written |
| 2 | Extra Postings (F&B, Laundry, Misc) | ExtraPostingDetails | RULE-EP-* | [03_EXTRA_POSTINGS.md](03_EXTRA_POSTINGS.md) | PRD Written |
| 3 | Advance Deposits | AdvanceRequestHeaders/Details | RULE-AD-* | [01_ADVANCE_DEPOSITS.md](01_ADVANCE_DEPOSITS.md) | PRD Written |
| 4 | Settlements / Payments | SettledFolios / FolioDetails | RULE-ST-* | [04_SETTLEMENTS.md](04_SETTLEMENTS.md) | PRD Written |
| 5 | Discounts | FolioDetails (discount lines) | RULE-DC-* | [05_DISCOUNTS.md](05_DISCOUNTS.md) | PRD Written |
| 6 | Rebates | FolioDetails (rebate lines) | RULE-RB-* | [06_REBATES.md](06_REBATES.md) | PRD Written |
| 7 | Refunds | FolioDetails | RULE-RF-* | [07_REFUNDS.md](07_REFUNDS.md) | PRD Written |
| 8 | Tax Removals | FolioDetails | RULE-TR-* | [08_TAX_REMOVALS.md](08_TAX_REMOVALS.md) | PRD Written |
| 9 | Room Transfers | Folio_TransferLog | RULE-FT-* | [09_ROOM_TRANSFERS.md](09_ROOM_TRANSFERS.md) | PRD Written |
| 10 | Folio Splits | FolioHeader | RULE-FT-002 | [10_FOLIO_SPLITS.md](10_FOLIO_SPLITS.md) | **OUT OF SCOPE V1** |
| 11 | Void Postings | ExtraPostingDetails | RULE-EP-003 | [11_VOID_POSTINGS.md](11_VOID_POSTINGS.md) | **OUT OF SCOPE V1** |
| 12 | Group Settlements | FolioDetails (group lines) | RULE-GS-* | [12_GROUP_SETTLEMENTS.md](12_GROUP_SETTLEMENTS.md) | **OUT OF SCOPE V1** |

---

## Processing Order in Pipeline

```
For each reservation, for each night in date range:

  1. Room Revenue        → FolioWisePostingBreakUp   (primary revenue)
  2. Extra Postings      → ExtraPostingDetails        (F&B, laundry, misc)
  3. Advance Deposits    → AdvanceRequestHeaders      (credits against balance)
  4. Discounts           → FolioDetails (DRCR='C' discount codes)
  5. Rebates             → FolioDetails (DRCR='C' rebate codes)
  6. Tax Removals        → FolioDetails (tax removal lines)
  7. Void Postings       → ExtraPostingDetails (IsVoided=1 or deleted)
  8. Settlements         → SettledFolios / FolioDetails (payment lines)
  9. Refunds             → FolioDetails (refund lines)
 10. Room Transfers      → Folio_TransferLog
 11. Folio Splits        → FolioHeader (multi-folio)
 12. Group Settlements   → FolioDetails (group billing)

  → Calculate Running Balance
  → Write GL_Entries, GL_IssueLog, GL_CorrectionLog
```

---

## Definition of "Correct" Per Revenue Type

| Revenue Type | What "Correct" Means |
|-------------|----------------------|
| Room Revenue | Amount = contracted rate from ReservationHeaders; tax applied; from BreakUp table |
| Extra Postings | Valid charge code; RevenueType populated; correct DR/CR sign; within stay dates |
| Advance Deposits | Applied as credit; currency converted; not over-refunded; not duplicated |
| Settlements | Amount ≤ outstanding balance; matches payment mode; posted on correct date |
| Discounts | Authorized; within allowed % or amount limit; posted against correct charge |
| Rebates | Authorized; reason code present; matches an original charge |
| Refunds | Matches an original charge; not greater than original; reason code present |
| Tax Removals | Linked to a tax exemption record; authorized; tax removed = original tax posted |
| Room Transfers | Charges on source folio = charges that moved; no double-counting |
| Folio Splits | Sum of split folios = original folio total |
| Void Postings | Void has matching reversal entry; net = 0 |
| Group Settlements | Total settlement = sum of all individual folio balances in group |
