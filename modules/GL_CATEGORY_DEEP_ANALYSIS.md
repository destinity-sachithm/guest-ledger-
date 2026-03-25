# GL Category Deep Analysis — Next Implementation
**Version:** 1.0 | Date: 2026-03-25
**Author:** BA Agent

---

## WHAT TO BUILD

### 1. BreakUp Breakdown by Room Category + Charge Code
```sql
SELECT SUM(Amount) AS Amount, C.Name AS RoomCategory, D.Name AS ChargeCode
FROM FolioWisePostingBreakUp B WITH(NOLOCK)
INNER JOIN RoomCategories C ON B.RoomCategoryID = C.Id
INNER JOIN ChargeCodes D ON B.ChargeCodeID = D.Id
WHERE [DATE] = @BusinessDate AND PropertyID = @PropertyId
GROUP BY C.Name, D.Name
ORDER BY C.Name, D.Name
```

### 2. BreakUp Tax Breakdown by Tax Type
```sql
SELECT SUM(Amount) AS Amount, C.Name AS TaxType
FROM FolioWisePostingBreakUpWiseTax B WITH(NOLOCK)
INNER JOIN TaxTypes C ON B.TaxTypeId = C.ID
WHERE ChargeDate = @BusinessDate AND PropertyId = @PropertyId
GROUP BY TaxTypeId, C.Name
```

### 3. GL Entries from eFinancials (per transaction)
```sql
SELECT Narration, AccAmount
FROM [eFinancials_Accounting]..AccTxnDetails
WHERE txndate = @BusinessDate AND MASTERID = @MasterID
AND acccode IN (SELECT TOP(1) acccode FROM [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WHERE blockcode='INH')
```

### 4. Compare Category by Category
- BreakUp Room Category totals vs GL Room Sale narration total
- BreakUp Tax totals vs GL tax entries
- Find which category has the difference

### 5. Missing Folio Nights Detection
For each reservation on this date:
- Check: does InHouseReservationDetails have a night for this date?
- Check: does FolioDetails have a room charge for this date?
- If night exists but no folio → "Unbilled Night — revenue missing"
- If day-use reservation (Arrival = Departure = today) → check if billed

### 6. Show Proper Entries
When mismatch found:
- Show the GL entries from eFinancials
- Show the BreakUp entries
- Show the difference
- Suggest correction entry

---

## EF CORE ENTITIES NEEDED

- `RoomCategories` (Id, Name) — for BreakUp room category grouping
- `TaxTypes` (Id, Name) — for tax type grouping

---

## UI

Button: "GL Deep Analysis (Category + Tax Breakdown)"
Shows:
1. Room Category × Charge Code table (from BreakUp)
2. Tax Type table (from BreakUp Tax)
3. GL entries table (from eFinancials)
4. Missing folio nights table
5. Category comparison with differences highlighted
