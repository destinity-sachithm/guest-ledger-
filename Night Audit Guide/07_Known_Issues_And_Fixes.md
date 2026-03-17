# Known Issues and Fixes
## Confirmed Bugs in the Current Codebase

All bugs below are confirmed from reading the actual source files.

---

## BUG 1 — Hardcoded User ID in GL Posting (CRITICAL)

**File:** `Scienter.HotelERP.Common.Data/DayEndEntry.cs`
**Lines:** 54, 95, 129

**Problem:**
Every GL posting entry is attributed to a single hardcoded GUID regardless of who ran the audit.
This corrupts the audit trail and makes it impossible to know which auditor ran which GL posting.

```csharp
// CURRENT (WRONG) — same hardcoded GUID in 3 places:
sqlParameters.Add(new SqlParameters {
    DataType = DataType.String,
    Name = "@DayEndUserID",
    Value = "412A4FFB-C09F-41AB-AF37-001495268B51"  // ← hardcoded
});
```

**Fix:**
```csharp
// CORRECT — use the actual logged-in user
sqlParameters.Add(new SqlParameters {
    DataType = DataType.String,
    Name = "@DayEndUserID",
    Value = SessionObjects.LoggedUser.UserId  // or .Id — check which field the SP expects
});
```

**Methods affected:**
- `GLPosting()` — line 54
- `GLPosingAgain()` — line 95
- `GLPostingCommonSpPostBackdate()` — line 129

---

## BUG 2 — Type Mismatch: DirectRebateBill (DATA CORRUPTION RISK)

**File:** `Scienter.HotelERP.Common.Data/PostingEntry.cs`
**Line:** 106

**Problem:**
Parameter `@foliodetailId` is declared as `DataType.Int32` but the method receives a `string`.
Dapper will throw a runtime exception or silently pass the wrong value, causing rebates to fail
or post to the wrong folio detail record.

```csharp
// CURRENT (WRONG):
public void DirectRebateBill(string foliodetailId)
{
    sqlParameters.Add(new SqlParameters {
        DataType = DataType.Int32,   // ← Int32 but value is a string
        Name = "@foliodetailId",
        Value = foliodetailId        // ← string passed as int
    });
```

**Fix — Option A** (if the SP expects an integer):
```csharp
public void DirectRebateBill(string foliodetailId)
{
    sqlParameters.Add(new SqlParameters {
        DataType = DataType.Int32,
        Name = "@foliodetailId",
        Value = int.Parse(foliodetailId)  // parse to int before passing
    });
```

**Fix — Option B** (if the SP expects a string):
```csharp
    sqlParameters.Add(new SqlParameters {
        DataType = DataType.String,   // change to String
        Name = "@foliodetailId",
        Value = foliodetailId
    });
```

---

## BUG 3 — Type Mismatch: VoidPosting (VOID FAILURES)

**File:** `Scienter.HotelERP.Common.Data/PostingEntry.cs`
**Line:** 203

**Problem:**
Parameter `@ExtraPostingId` is declared as `DataType.String` but receives an `int`.
The stored procedure `ExtraPostings_T_Void` expects an integer ID.
This causes void operations to fail or post to wrong records.

```csharp
// CURRENT (WRONG):
public void VoidPosting(int extraPostingId)
{
    sqlParameters.Add(new SqlParameters {
        DataType = DataType.String,    // ← String but value is int
        Name = "@ExtraPostingId",
        Value = extraPostingId         // ← int passed as string
    });
```

**Fix:**
```csharp
// CORRECT:
    sqlParameters.Add(new SqlParameters {
        DataType = DataType.Int32,     // change to Int32
        Name = "@ExtraPostingId",
        Value = extraPostingId
    });
```

---

## BUG 4 — Type Mismatch: SplitFolios @UserId (FOLIO SPLIT FAILURES)

**File:** `Scienter.HotelERP.Common.Data/FolioEntry.cs`
**Line:** 273

**Problem:**
`@UserId` is declared as `DataType.String` but `SessionObjects.LoggedUser.Id` is an `int`.
The SP `FolioSplit_T_Update` expects an integer UserId.

```csharp
// CURRENT (WRONG):
sqlParameters.Add(new SqlParameters {
    DataType = DataType.String,                // ← String
    Name = "@UserId",
    Value = SessionObjects.LoggedUser.Id       // ← int
});
```

**Fix:**
```csharp
// CORRECT:
sqlParameters.Add(new SqlParameters {
    DataType = DataType.Int32,                 // change to Int32
    Name = "@UserId",
    Value = SessionObjects.LoggedUser.Id
});
```

---

## BUG 5 — Null Reference: POSValidateDayEnd (AUDIT CRASH ON POS FAILURE)

**File:** `Scienter.HotelERP.FrontOffice.Service/DayEndService.cs`
**Line:** 48

**Problem:**
If the POS database is unreachable, `POSValidateDayEnd()` returns `null`.
The next line immediately accesses `p.NotSignOff` without checking for null,
causing an unhandled `NullReferenceException` that crashes the night audit landing page.

```csharp
// CURRENT (WRONG):
POSValidates p = new DayEndEntry().POSValidateDayEnd();
if (!string.IsNullOrEmpty(p.NotSignOff))  // ← NullReferenceException if p is null
{
```

**Fix:**
```csharp
// CORRECT:
POSValidates p = new DayEndEntry().POSValidateDayEnd();
if (p == null)
{
    return new POSValidates
    {
        NotSignOffList = new List<NotSignOff>(),
        NotUploadedList = new List<NotUploaded>(),
        UnSettledOrdersList = new List<UnSettledOrders>()
    };
}

if (!string.IsNullOrEmpty(p.NotSignOff))
{
    p.NotSignOffList = ConvertUtilies.JsonToObject<List<NotSignOff>>(p.NotSignOff);
}
```

---

## BUG 6 — Trailing Space in Parameter Name @PropertyId (SILENT FAILURES)

**File:** `Scienter.HotelERP.Common.Data/DayEndEntry.cs` and others
**Multiple lines throughout the codebase**

**Problem:**
Many SP parameter names have a trailing space: `"@PropertyId "` (note the space after the `d`).
Dapper may or may not match this to the SP parameter depending on the SQL Server version.
On strict SQL Server configurations, this will cause "parameter not found" errors.

```csharp
// WRONG (trailing space):
new SqlParameters { Name = "@PropertyId ",  Value = ... }

// CORRECT (no trailing space):
new SqlParameters { Name = "@PropertyId",   Value = ... }
```

**Affected methods in DayEndEntry.cs:**
- `CompleteDay_EndDayEndSummaryGuestLedger` line 46
- `CompleteDayEnd` line 154
- `UpdateHotelDate` line 161
- `POSValidateDayEnd` line 168
- `StepCompletionInsert` line 205
- And many others across PostingEntry.cs, FolioEntry.cs

---

## BUG 7 — Currency Conversion Rate Not Validated (WRONG AMOUNTS IN GL)

**File:** `Scienter.HotelERP.Common.Data/PostingEntry.cs` — `SaveInHousePosting`

**Problem:**
The `ConvertionRate` is provided by the client UI and is not validated server-side.
If `ConvertionRate = 0`, then `Amount = AmountFC * 0 = 0.00` — a zero-amount posting
is inserted to the folio and GL, making the financial records wrong.

**Fix (in PostingService.cs or PostingEntry.cs):**
```csharp
// Add validation before JSON serialization:
if (posting.CurrencyId != BASE_CURRENCY_ID)
{
    if (posting.ConvertionRate <= 0)
        throw new ModelInvalidException(
            "A valid conversion rate greater than zero is required for foreign currency postings.");

    // Optionally recalculate to prevent client-supplied drift:
    posting.Amount = Math.Round(posting.AmountFC * posting.ConvertionRate, 2);
}
```

---

## BUG 8 — GL Posting Removed from Night Audit (OPERATIONAL CONCERN)

**File:** `DayEndProcessController.cs` lines 249-257

**Problem:**
As of 2023-02-17, `CallGLSps()` was commented out from `CompleteDayEnd()`.
GL posting no longer runs automatically during the night audit.
If the manual/scheduled GL posting is not configured properly, GL entries will be missing
and the accounting system will not reflect front office revenue.

```csharp
// CURRENTLY COMMENTED OUT:
//try
//{
//  CallGLSps();
//}
//catch (Exception)
//{
//}
```

**Action required:**
Confirm that a scheduled job or separate process is running `CallGLSps()` after
each night audit. If not, GL entries are missing from the accounting system.

---

## Priority Fix Order

| Priority | Bug | Impact |
|----------|-----|--------|
| P0 — Fix Now | BUG 1: Hardcoded User ID | Audit trail wrong for every GL entry ever posted |
| P0 — Fix Now | BUG 8: GL not running | Accounting system may have missing entries |
| P1 — Fix Soon | BUG 3: VoidPosting type mismatch | Void operations failing silently |
| P1 — Fix Soon | BUG 5: Null reference on POS down | Night audit crashes when POS unreachable |
| P1 — Fix Soon | BUG 2: DirectRebateBill type mismatch | Rebates failing or hitting wrong records |
| P2 — Plan | BUG 4: SplitFolios @UserId type | Folio splits may fail on strict SQL configs |
| P2 — Plan | BUG 6: Trailing spaces in @PropertyId | Silent failures on strict SQL configurations |
| P3 — Monitor | BUG 7: No conversion rate validation | Financial data errors for foreign currency guests |
