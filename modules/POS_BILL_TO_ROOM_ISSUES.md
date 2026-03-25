# POS Bill To Room — Complete Flow & Issues
**Version:** 1.0 | Date: 2026-03-24
**Author:** BA Agent

---

## HOW POS BILLS FLOW TO FRONT OFFICE

```
POS System (Categlog_vrV2)
  │
  ├─ Guest orders at restaurant/bar/spa
  ├─ Bill created → BillHeader (OrderNo, BillTotal)
  ├─ Guest says "Bill To Room"
  └─ Paytrans row created (PayCode='BR', ActualAmt=BillToRoom portion)
        │
        │  POS Integration API
        │  PostingEntry.SaveInHousePOSAPIPosting()
        ▼
Front Office (HotelResWeb)
  │
  ├─ Posting_InHouse_T_Save SP called with JSON
  ├─ ExtraPostingDetails row created:
  │    DocumentNoPrefix = 'RES'
  │    RefDocNo = POS OrderNo (linking field)
  │    ChargeAmount = bill amount
  │    IsBillToRoom = 1
  │    DRCR = 'D'
  │
  │  Night Audit Step 5
  ▼
GL Snapshot (DayEnd_Gl_ExtraPostingDetails)
```

---

## KEY LINKING FIELDS

| POS (Categlog_vrV2) | FO (HotelResWeb) | How they match |
|---------------------|------------------|----------------|
| `Paytrans.OrderNo` | `ExtraPostingDetails.RefDocNo` | String match |
| `Paytrans.ActualAmt` (PayCode='BR') | `ExtraPostingDetails.ChargeAmount` | Should be equal |
| `Paytrans.PropertyId` | `ExtraPostingDetails.PropertyId` | Must match |
| `Paytrans.OrderDate` | `ExtraPostingDetails.ChargeDate` | Must match |

**No FK constraint** — linking is by string match only. Typo breaks it silently.

---

## THE POSTING SP

**SP:** `Posting_InHouse_T_Save`
**Called from:** `PostingEntry.SaveInHousePOSAPIPosting()` in C#
**Parameters:** `@postingData` (JSON with all posting fields)
**Sets:** `DocumentNoPrefix = 'RES'` for POS Bill To Room

**Does NOT:**
- Validate amount against POS BillHeader total
- Check for duplicate OrderNo already posted
- Verify guest is still in-house
- Recalculate tax (trusts client-side calculation)

---

## THE VOID FLOW (DANGEROUS)

```
Void Request → TWO SEPARATE PATHS:

Path A: ExtraPosting_T_Void_ByDocumentNo @DocumentNo
  → HARD DELETE from ExtraPostingDetails
  → Logged to ExtraPosting_T_Void_ByDocumentNo_SP_Para

Path B: ExtraPostings_T_Void @ExtraPostingId
  → HARD DELETE from ExtraPostingDetails
  → Type mismatch: declared as String, receives int (BUG EP-010)
  → May void wrong record

Both paths → record GONE. No IsVoided flag. No reversal entry.
```

---

## ALL ISSUES THAT CAN OCCUR

### At Posting Time (POS → FO transfer)

| # | Issue | How it happens | Impact |
|---|-------|---------------|--------|
| POS-001 | **Bill To Room failed** | API call from POS to FO failed (network, timeout) | POS shows bill sent, FO has nothing. Guest not charged. |
| POS-002 | **Duplicate posting** | POS retries after timeout, FO accepts both | Guest charged twice. No unique constraint prevents this. |
| POS-003 | **Split payment overcharge** | Guest paid 500 cash at POS + 500 Bill To Room. But FO receives full 1,000 bill | Guest double-charged for the cash portion. |
| POS-004 | **Wrong reservation** | POS sends to room 101, but guest transferred to room 202 | Charge on old reservation. Wrong guest charged. |
| POS-005 | **Tax mismatch** | POS calculates tax one way, FO calculates differently | Tax amount differs between systems. |
| POS-006 | **Amount rounding** | POS rounds to 2 decimal places, FO stores 10 decimal places | Small differences accumulate. |

### At Void Time

| # | Issue | How it happens | Impact |
|---|-------|---------------|--------|
| POS-007 | **Void in FO, not in POS** | FO voids the posting (hard DELETE), but POS never receives void signal | POS thinks bill is charged. Revenue tracking wrong. |
| POS-008 | **Void in POS, not in FO** | POS voids the bill (VoidBillHeader), but FO still has the charge | Guest still charged on room. Revenue inflated. |
| POS-009 | **Void after night audit** | GL snapshot already captured the charge. Void removes from FO but GL keeps it | GL ≠ FO. Reconciliation fails. |
| POS-010 | **Void type mismatch** | ExtraPostingId declared as String but receives int | Void fails silently or voids wrong record (BUG EP-010). |

### At Reconciliation Time

| # | Issue | How it happens | Impact |
|---|-------|---------------|--------|
| POS-011 | **Missing in FO** | POS Paytrans has record, ExtraPostingDetails doesn't | Revenue missing. Guest not charged. |
| POS-012 | **Missing in POS** | ExtraPostingDetails has record, Paytrans doesn't | Manual posting or POS data purged. Verify legitimacy. |
| POS-013 | **Amount mismatch** | Paytrans.ActualAmt ≠ ExtraPostingDetails.ChargeAmount | Check: partial void? split payment? rounding? |

---

## DETECTION IN OUR SYSTEM

Our POS comparison checks:

```
For each OrderNo on selected date:

1. Get POS Bill To Room amount: Paytrans WHERE PayCode='BR'
2. Get FO amount: ExtraPostingDetails WHERE DocumentNoPrefix='RES'
3. Compare → if diff > ±0.50 → MISMATCH

When mismatch found, Investigate button checks:
4. VoidExtraPostingDetails → was it voided in FO?
5. ExtraPosting_T_Void_ByDocumentNo_SP_Para → was there a void request?
6. VoidBillHeader (Categlog_vrV2) → is it voided in POS?
7. BillHeader (Categlog_vrV2) → is the bill still active?
8. Paytrans all PayCodes → payment breakdown (split payment detection)

Diagnosis auto-generated based on findings.
GL Correction suggested with narration text.
```

---

## HOW TO FIX (PREVENTION)

| Issue | Fix | Priority |
|-------|-----|----------|
| Hard DELETE voids | Add IsVoided, VoidedDate, VoidedByUserId to ExtraPostingDetails | CRITICAL |
| Duplicate postings | Add unique constraint on (RefDocNo, PropertyId, ChargeDate) | HIGH |
| Split payment overcharge | Validate ChargeAmount = Paytrans 'BR' amount, not BillTotal | HIGH |
| Void sync POS↔FO | Implement bidirectional void notification | HIGH |
| Tax client-side | Server-side tax recalculation in SP | MEDIUM |
| Type mismatch void SP | Fix PostingEntry.cs line 203 — declare as Int32 | HIGH |
| No amount limit | Add max amount per ChargeCode validation | MEDIUM |
