# Extra Posting — Comparison Logic & Issue Detection
**Version:** 1.0 | Date: 2026-03-24
**Author:** BA Agent
**Related PRD:** FR-03 (Extra Posting Validation)

---

## WHAT TO COMPARE

For each date, per reservation:

| Source | Table | What it represents |
|--------|-------|-------------------|
| **FO Extra Postings** | `ExtraPostingDetails` | What Front Office posted (F&B, laundry, spa, Bill To Room) |
| **GL Extra Postings** | `DayEnd_Gl_ExtraPostingDetails` | What GL captured during night audit |
| **POS Bills** | `Categlog_vrV2..Paytrans` (WHERE PayCode='BR') | POS bills transferred to room |

---

## COMPARISON LOGIC

### FnB (Food & Beverage)
```sql
-- FO side
SELECT SUM(ChargeAmount) FROM ExtraPostingDetails
WHERE ChargeCodeID IN (SELECT Id FROM ChargeCodes WHERE RevenueType = 'F')
AND ChargeAmount >= 0 AND PropertyId = @PropertyId AND ChargeDate = @Date

-- GL side
SELECT SUM(ChargeAmount) FROM DayEnd_Gl_ExtraPostingDetails
WHERE ChargeCodeID IN (SELECT Id FROM ChargeCodes WHERE RevenueType = 'F')
AND ChargeAmount >= 0 AND PropertyId = @PropertyId AND ChargeDate = @Date

-- Diff = FO - GL (should be 0)
```

### Extra Revenue (Laundry, Spa, Misc)
```sql
-- FO side
SELECT SUM(ChargeAmount) FROM ExtraPostingDetails
WHERE ChargeCodeID IN (SELECT Id FROM ChargeCodes WHERE RevenueType = 'E')
AND DRCR = 'D' AND IsBillToRoom = 1 AND ChargeAmount >= 0
AND PropertyId = @PropertyId AND ChargeDate = @Date

-- GL side (same filter on DayEnd_Gl_ExtraPostingDetails)
```

### POS to Room (Bill To Room)
```sql
-- POS side
SELECT OrderNo, SUM(ActualAmt) FROM Categlog_vrV2..Paytrans
WHERE OrderDate = @Date AND PayCode = 'BR' AND PropertyId = @PropertyId
GROUP BY OrderNo HAVING SUM(ActualAmt) <> 0

-- FO side
SELECT RefDocNo, SUM(ChargeAmount) FROM ExtraPostingDetails
WHERE PropertyId = @PropertyId AND DocumentNoPrefix = 'RES' AND ChargeDate = @Date
GROUP BY RefDocNo HAVING SUM(ChargeAmount) <> 0

-- Match by OrderNo = RefDocNo → any mismatch = issue
```

---

## PER-RESERVATION COMPARISON

For each reservation on selected date:
1. Get all ExtraPostingDetails (grouped by RevenueType: F, E, D, A)
2. Get all DayEnd_Gl_ExtraPostingDetails (same grouping)
3. Compare each category
4. If diff > ±0.50 → FLAG in red

---

## TABLES INVOLVED

| Table | Database | Purpose |
|-------|----------|---------|
| `ExtraPostingDetails` | HotelResWeb | FO extra postings (base) |
| `DayEnd_Gl_ExtraPostingDetails` | HotelResWeb | GL captured extras (night audit) |
| `Paytrans` | Categlog_vrV2 | POS transactions (Bill To Room) |
| `BillHeader` | Categlog_vrV2 | POS bill headers |
| `VoidBillHeader` | Categlog_vrV2 | Voided POS bills |
| `ChargeCodes` | HotelResWeb | Charge classification (RevenueType: F, E, D, A) |

---

## KNOWN ISSUES

| # | Issue | Impact |
|---|-------|--------|
| EP-001 | POS bill transferred but ExtraPostingDetails not created | FO missing charge, GL has it |
| EP-002 | ExtraPostingDetails voided (hard DELETE) but GL still has it | GL has charge, FO doesn't |
| EP-003 | POS bill voided after transfer to room | POS void but FO still has charge |
| EP-004 | ChargeCodeID.RevenueType NULL | Can't classify extra posting |
| EP-005 | Rebate posted as extra posting with IsRebate=1 | Mixed with regular extras |

---

## IMPLEMENTATION PLAN

### Phase 1: Daily totals comparison (like room revenue)
- FO FnB total vs GL FnB total
- FO Extra total vs GL Extra total
- Show diff per revenue type

### Phase 2: Per-reservation detail
- Same as room revenue detail: per reservation, FO vs GL per category
- Flag mismatches in red

### Phase 3: POS cross-check
- Match POS Paytrans (Bill To Room) with ExtraPostingDetails
- Flag: POS bill exists but no FO posting, or vice versa
