# Night Audit Steps
## The Complete Day-End Process — Code Level Detail

---

## Overview

The night audit runs once per day, typically at midnight or after the last guest activity.
It is triggered manually by the Night Auditor from the Day-End Process screen.

**Code entry point:**
`DayEndProcessController.CompleteDayEnd()` — `Areas/CashieringAndPosting/Controllers/DayEndProcessController.cs`

---

## Pre-Check Phase (Before Audit Can Start)

Before the audit begins, the system runs `CheckDayEndValidations()` which checks:

```mermaid
flowchart TD
    START([Auditor Opens Day-End Screen]) --> LAND[Landing Page Loads]

    LAND --> C1{IsDayEndFrontOfficeEnabled?}
    C1 -->|Yes| FO[DayEnd_FrontOffice_Check SP\nAny expected arrivals not checked in?]
    C1 -->|No| C2

    FO -->|Pending arrivals exist| FAIL1[BLOCK: Must check in or mark no-show]
    FO -->|All clear| C2

    C2{IsDayEndPOSEnabled?}
    C2 -->|Yes| POS[POS_spValidateDayEnd SP\nCheck: NotSignOff, NotUploaded, UnSettledOrders]
    C2 -->|No| C3

    POS -->|POS issues exist| FAIL2[BLOCK: Cashiers must sign off POS terminals]
    POS -->|All clear| C3

    C3{IsDayEndFrontOfficeEnabled?}
    C3 -->|Yes| PR[DayEnd_PseudoRoom_Check SP\nValidate pseudo room postings]
    PR --> RR[DayEnd_RoomRates_Check SP\nVerify all room rates set]
    RR --> C4

    C4{IsDayEndGLEnabled?}
    C4 -->|Yes| GL[SELECT 1 query\nVerify GL system reachable]
    C4 -->|No| READY

    GL --> READY([All checks passed - Ready to complete audit])
```

---

## Night Audit Execution Steps

Once all pre-checks pass, `CompleteDayEnd()` runs these steps **in order**.

Each step is tracked in the `DayEndStepCompletion` table. If the audit crashes and restarts,
completed steps are **skipped** (idempotent design via `CheckDayEndStepCompletion()`).

---

### Step 0 — Audit Start Logged

```csharp
des.StepCompletionInsert(0, true,
    "Day end starting. [ FO User : {userId} / FO Property Id : {propId} / ...]");
```

Records who started the audit, on which property, and the current hotel date.
This is the audit trail entry.

---

### Step 1 — Front Office Day Close

```csharp
// Stored Procedure: DayEnd_CompleteDayEnd
des.CompleteDayEnd(hotelDate);
```

**What this SP does:**
- Posts the **nightly room charge** for every in-house reservation
- Uses the verified room rate from `DayEndRoomRateVerify`
- Writes room charge records to `FolioChargers`
- Handles no-show processing
- Updates reservation status records
- Posts **package inclusions** (if package attached to reservation)

*Guard:* `IsDayEndFrontOfficeEnabled` flag on property settings.

---

### Step 2 — POS Kitchen Issues Sync

```csharp
// Stored Procedure: POS_spInsertKitchenIssues (Inventory DB)
des.POSKitchenIssues();
```

**What this does:**
- Reads today's kitchen orders from the POS database
- Inserts them as stock issues into the Inventory database (`SqlServer2016Inventory`)
- Reduces inventory quantities for ingredients used in kitchen production

*Guard:* `IsDayEndPOSEnabled` flag. Uses separate Inventory DB connection.

---

### Step 3 — POS Date Roll

```csharp
// Stored Procedure: POS_spUpdateDayend (POS DB)
des.POSUpdateDayend();
```

**What this does:**
- Closes today's business in the POS (restaurant/bar) system
- Rolls the POS current date forward
- Marks all POS terminals as day-ended

*Guard:* `IsDayEndPOSEnabled`. Uses POS DB connection string.

---

### Step 4 — Hotel Date Roll

```csharp
// Stored Procedure: DayEnd_UpdateHotelDate
des.UpdateHotelDate();
```

**What this does:**
- Increments `FOSettings.CurrentDate` (hotel date) by 1 day in the database
- After this step, the system is operating on the next business day
- All new postings will carry the new date

**This is the point of no return.** Once the date rolls, reverting requires manual SP execution.

---

### Steps 5-8 — GL Posting (Currently Commented Out in UI)

> **Note:** As of 2023-02-17, GL posting was removed from the front office day-end
> (see comment in `DayEndProcessController.cs` line 249).
> `CallGLSps()` exists but is not called from `CompleteDayEnd()`.
> GL posting is now triggered separately or via a scheduled job.

These steps exist in `CallGLSps()` and run when called directly:

#### Step 5 — Inventory GL Posting
```csharp
// SP: DayEndGL_Posting (Inventory DB)
des.DayEndGL_Posting();
```
Posts inventory consumption values to the inventory GL.

#### Step 6 — Main GL Posting
```csharp
// SP: GL_POSTING_COMMON_SP (Main DB)
des.GLPosting();
```
Main revenue-to-GL conversion. See `04_GL_Posting_Flow.md` for full detail.

#### Step 7 — Backdated GL Posting
```csharp
// SP: GL_POSTING_COMMON_SP_POST_BACKDATE (Main DB)
des.GLPostingCommonSpPostBackdate();
```
Handles any transactions that were posted with a prior date and need GL entries on those dates.

#### Step 8 — GL Posting Repeat
```csharp
// SP: GL_POSTING_COMMON_SP (Main DB, again)
des.GLPosingAgain();
```
Re-runs the GL SP with BlockCode='N/A' and DocNo='N/A' to catch any missed postings.

---

## Complete Step Sequence Summary

```
STEP 0   Log audit start              StepCompletionInsert(0)
  │
STEP 1   Room charge posting          DayEnd_CompleteDayEnd
  │      (room revenue to FolioChargers)
  │
STEP 2   POS kitchen sync             POS_spInsertKitchenIssues
  │      (ingredients to Inventory DB)
  │
STEP 3   POS date roll                POS_spUpdateDayend
  │      (closes POS business day)
  │
STEP 4   Hotel date roll              DayEnd_UpdateHotelDate
  │      *** NEW DAY BEGINS HERE ***
  │
STEP 5   Inventory GL posting         DayEndGL_Posting
  │      (inventory DB → GL)
  │
STEP 6   Main GL posting              GL_POSTING_COMMON_SP
  │      (FolioChargers + ExtraPostings → GL)
  │
STEP 7   Backdated GL posting         GL_POSTING_COMMON_SP_POST_BACKDATE
  │      (prior date transactions → GL)
  │
STEP 8   GL posting repeat            GL_POSTING_COMMON_SP (again)
         (catch any missed entries)
```

---

## Idempotency — How Crash Recovery Works

The `DayEndStepCompletion` table stores a record per step per hotel date per property:

```sql
-- Before running each step:
SELECT IsCompleted FROM DayEndStepCompletion
WHERE Step = @Step AND HotelDate = @HotelDate AND PropertyId = @PropertyId

-- If IsCompleted = true  → SKIP this step (already done)
-- If IsCompleted = false → RUN the step, then mark complete
```

This means if the server crashes at Step 3, you can restart and it will resume from Step 3
without re-running Steps 1 and 2. This protects against duplicate room charges.

---

## Three Database Connections Used During Night Audit

```
Main DB (HotelResWeb)          POS DB                    Inventory DB
─────────────────────          ──────                    ────────────
DayEnd_CompleteDayEnd          POS_spValidateDayEnd      DayEndGL_Posting
DayEnd_UpdateHotelDate         POS_spUpdateDayend        POS_spInsertKitchenIssues
GL_POSTING_COMMON_SP           POS_spInsertKitchenIssues
DayEnd_SummaryGuestLedger_M_Save
```
