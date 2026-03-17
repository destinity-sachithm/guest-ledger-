# Night Audit & General Ledger Guide
## Scienter HotelERP Front Office System

This folder contains complete documentation of the Night Audit (Day-End) process —
how all revenue types are posted, balanced, and transferred to the General Ledger at midnight.

---

## Documents in This Guide

| File | What It Covers |
|------|----------------|
| `01_Revenue_Types_Overview.md` | All revenue categories the system handles |
| `02_Guest_Folio_Lifecycle.md` | How a guest folio is built from check-in to check-out |
| `03_Night_Audit_Steps.md` | Step-by-step night audit process with actual code steps |
| `04_GL_Posting_Flow.md` | How operational data converts to General Ledger entries |
| `05_Transaction_Type_Diagrams.md` | Mermaid diagrams for each transaction type |
| `06_Database_Tables_Map.md` | Which DB tables store each revenue type |
| `07_Known_Issues_And_Fixes.md` | Confirmed bugs in the codebase with fixes |
| `08_Modern_PMS_vs_Current_System.md` | Industry comparison — how modern systems handle it |
| `09_Complete_Transaction_Flows_And_Ledger_Concepts.md` | Full lifecycle transaction flows |
| `10_Simple_Front_Office_Complete_Guide.md` | All 14 transaction types explained simply |
| `11_Complex_Zero_Balance_Example.md` | Mr. Arjun Mendis 2-night complex zero-balance example |
| `12_Room_Transfer_Ledger_Deep_Dive.md` | Two-guest three-room transfer example |
| `13_Guest_Ledger_By_Date_Status_And_Design.md` | Date-based ledger, all statuses, DR/CR design, new table |
| `14_What_Guest_Ledger_Actually_Is.md` | **START HERE** — Folio vs In-House List vs Guest Ledger — what each truly is |
| `15_Guest_Ledger_Per_Reservation_Balance_Report.md` | Per-reservation balance view, room transfer handling, reconciliation to GL |

---

## Quick Reference: Night Audit Sequence

```
PRE-CHECKS  -->  FRONT OFFICE CLOSE  -->  POS CLOSE  -->  DATE ROLL  -->  GL POSTING
  (Step 0)          (Step 1)             (Steps 2-3)     (Step 4)       (Steps 5-8)
```

---

## Key Stored Procedures (Night Audit)

| SP Name | Purpose |
|---------|---------|
| `DayEnd_FrontOffice_Check`              | Validate no pending arrivals |
| `DayEnd_PseudoRoom_Check`               | Validate pseudo rooms |
| `DayEnd_RoomRates_Check`                | Validate room rates |
| `DayEnd_CompleteDayEnd`                 | Close the business day (posts room charges) |
| `DayEnd_SummaryGuestLedger_M_Save`      | Aggregate daily postings into GL summary |
| `DayEnd_UpdateHotelDate`                | Roll hotel date to next day |
| `GL_POSTING_COMMON_SP`                  | Post all transactions to General Ledger |
| `GL_POSTING_COMMON_SP_POST_BACKDATE`    | Handle backdated GL entries |
| `POS_spValidateDayEnd`                  | Check POS terminal sign-off status |
| `POS_spUpdateDayend`                    | Roll POS date forward |
| `POS_spInsertKitchenIssues`             | Sync kitchen issues to inventory DB |
| `DayEnd_DayEndDayEndStepCompletion_Check`  | Check if a step already completed |
| `DayEnd_DayEndDayEndStepCompletion_Insert` | Record a step as completed |

---

## Important Note: E: Drive

> The file `E:\Shared\Git Projects\guest-ledger\claude\Docs\Existing Tables\tables.sql`
> is **45 GB** and has filled the E: drive to 100%.
> Consider archiving or moving this file to free up space.
