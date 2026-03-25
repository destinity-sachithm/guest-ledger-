# Extra Posting — Issues Analysis & Validation Points
**Version:** 1.0 | Date: 2026-03-24
**Author:** BA Agent
**Related PRD:** FR-03 (Extra Posting Validation)

---

## SUMMARY: 20 ISSUES FOUND

| Severity | Count | Key Issues |
|----------|-------|-----------|
| **Critical** | 3 | Hard DELETE voids, RevenueType NULL, duplicate postings |
| **High** | 7 | Tax not server-validated, POS amount mismatch, no amount limits, rebate categorization, admin corrections ignored, no ParentChargeId, void type mismatch |
| **Medium** | 5 | Rebate type mismatch, wrong reservation after transfer, posting outside stay, two rebate paths, FX rate not stored |
| **Low** | 5 | Discount on charge row, tax removal as flag, no PK, no rollback, hardcoded GL user |

---

## CRITICAL ISSUES

| # | Issue | Table/SP | Impact |
|---|-------|----------|--------|
| EP-001 | **Void = hard DELETE** (no IsVoided, no audit trail) | ExtraPostingDetails, ExtraPostings_T_Void | Lost history, can't reconcile |
| EP-002 | **RevenueType NULL** on ChargeCodes | ChargeCodes | Can't classify F&B vs Laundry vs Misc |
| EP-003 | **Duplicate postings** (same bill posted twice, no unique constraint) | ExtraPostingDetails | Revenue doubled, balance wrong |

## HIGH ISSUES

| # | Issue | Table/SP | Impact |
|---|-------|----------|--------|
| EP-004 | **Tax calculated client-side** (no server validation) | Posting_InHouse_T_Save | Wrong tax amounts stored permanently |
| EP-005 | **POS Bill To Room amount mismatch** | ExtraPostingDetails vs Paytrans | POS says one amount, folio shows different |
| EP-006 | **No amount limit check** on postings | ExtraPostingDetails | Staff typo (10x charge) goes to folio |
| EP-007 | **Rebate mixed with regular extras** (IsRebate=1 but wrong ChargeCode) | ExtraPostingDetails | Wrong GL account, wrong summary column |
| EP-008 | **Admin corrections not auto-applied** | Admin_ExtraPostingIssues | Fixes logged but ignored by system |
| EP-009 | **No ParentChargeId** (discount/rebate not linked to original) | ExtraPostingDetails | Can't validate discount < original |
| EP-010 | **VoidPosting type mismatch** (@ExtraPostingId declared String, receives int) | PostingEntry.cs:203 | Void fails or wrong record voided |

## MEDIUM ISSUES

| # | Issue | Table/SP | Impact |
|---|-------|----------|--------|
| EP-011 | DirectRebateBill type mismatch | PostingEntry.cs:106 | Rebate posts to wrong detail |
| EP-012 | Extra posted to wrong reservation after room transfer | GetLatestReservationHeaderIdBYRoomId | Revenue on wrong reservation |
| EP-013 | Posting date outside stay not detected | ExtraPostingDetails | Charge on wrong business date |
| EP-014 | Two rebate paths (ExtraPosting vs FolioDetail) | Both tables | Inconsistent handling |
| EP-015 | FX conversion rate not always stored | ExtraPostingDetails.ConvertionRate | Can't reconcile FC amounts |

---

## WHAT OUR AI SYSTEM MUST CHECK FOR EXTRA POSTINGS

| Check # | What to Check | How to Detect | Flag |
|---------|--------------|---------------|------|
| 1 | **Duplicate postings** | Same (ReservationHeaderId, ChargeCodeId, ChargeAmount, ChargeDate) appears > 1 time | RED: "Duplicate extra posting" |
| 2 | **FO vs GL mismatch** | ExtraPostingDetails total ≠ DayEnd_Gl_ExtraPostingDetails total per reservation | RED: "GL vs FO extra mismatch" |
| 3 | **POS vs FO mismatch** | Paytrans (PayCode='BR') total ≠ ExtraPostingDetails (DocumentNoPrefix='RES') per order | RED: "POS bill not matching FO" |
| 4 | **Tax mismatch** | Tax on extra posting ≠ expected tax from TaxGroup rate | YELLOW: "Tax may be wrong" |
| 5 | **Unclassified charge code** | ChargeCodes.RevenueType IS NULL for this ChargeCodeId | YELLOW: "Unclassified charge" |
| 6 | **Posting outside stay** | ChargeDate < CheckIn OR ChargeDate > CheckOut | YELLOW: "Posting outside stay dates" |
| 7 | **Rebate categorization** | IsRebate=1 but ChargeCodeId NOT in rebate codes | YELLOW: "Rebate miscategorized" |
| 8 | **Admin correction exists** | Admin_ExtraPostingIssues has record for this posting | INFO: "Admin correction pending" |

---

## COMPARISON SOURCES (3-way)

```
For each reservation per date:

  FO_FnB = SUM(ExtraPostingDetails.ChargeAmount WHERE ChargeCodeId IN (RevenueType='F') AND ChargeAmount >= 0)
  GL_FnB = SUM(DayEnd_Gl_ExtraPostingDetails.ChargeAmount WHERE ChargeCodeId IN (RevenueType='F') AND ChargeAmount >= 0)

  FO_Extra = SUM(ExtraPostingDetails.ChargeAmount WHERE ChargeCodeId IN (RevenueType='E') AND DRCR='D' AND IsBillToRoom=1)
  GL_Extra = SUM(DayEnd_Gl_ExtraPostingDetails.ChargeAmount WHERE same filters)

  POS_BillToRoom = SUM(Paytrans.ActualAmt WHERE PayCode='BR' AND PropertyId AND OrderDate)
  FO_BillToRoom = SUM(ExtraPostingDetails.ChargeAmount WHERE DocumentNoPrefix='RES')

  IF FO_FnB ≠ GL_FnB → FLAG
  IF FO_Extra ≠ GL_Extra → FLAG
  IF POS_BillToRoom ≠ FO_BillToRoom → FLAG
```

---

## REFERENCES

| Document | What it covers |
|----------|---------------|
| Night Audit Guide/30 | Root cause analysis of posting problems |
| Night Audit Guide/32 | Schema audit — what columns exist/missing |
| Night Audit Guide/36 | DayEnd issues and fixes |
| ISSUES_ANALYSIS.md | Full issue catalog |
| modules/03_EXTRA_POSTINGS.md | Extra posting module PRD |
| modules/11_VOID_POSTINGS.md | Void handling |
| modules/05_DISCOUNTS.md | Discount rules |
| modules/06_REBATES.md | Rebate rules |
| rules/PROCESSING_RULES.md | RULE-EP-001 through EP-005 |
