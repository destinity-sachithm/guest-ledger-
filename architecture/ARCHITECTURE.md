# Guest Ledger System — Architecture Document
**Version:** 1.0
**Date:** 2026-03-17
**Author:** Architecture Agent

---

## 1. SYSTEM OVERVIEW

The Guest Ledger System is a **read-correct-write** pipeline:
- **READ** raw financial data from HotelResWeb (existing front-office DB)
- **CORRECT** any errors found using defined processing rules
- **WRITE** verified, corrected data into a separate GuestLedger database

The existing front-office system is **never modified**. All corrections live in the new system.

---

## 2. HIGH-LEVEL ARCHITECTURE

```
┌─────────────────────────────────────────────────────────────────┐
│                      FRONT-OFFICE SYSTEM                        │
│                    HotelResWeb Database                         │
│              SQL Server @ 192.168.3.140                         │
│                                                                 │
│  ReservationHeaders │ FolioWisePostingBreakUp │ ExtraPosting    │
│  FolioHeader        │ FolioDetails            │ AdvanceRequest  │
│  ChargeCodes        │ Folio_TransferLog        │ Admin_* tables  │
└────────────────────────────┬────────────────────────────────────┘
                             │ READ ONLY
                             ▼
┌─────────────────────────────────────────────────────────────────┐
│                    GUEST LEDGER API                             │
│               .NET 8 REST API @ GuestLedger.Api                │
│                                                                 │
│  ┌──────────────────────────────────────────────────────────┐   │
│  │                  PROCESSING PIPELINE                      │   │
│  │                                                          │   │
│  │   [1. Source Reader]  →  Fetches data for date range     │   │
│  │          ↓                                               │   │
│  │   [2. Rule Engine]    →  Applies all processing rules    │   │
│  │          ↓                                               │   │
│  │   [3. Validator]      →  Checks each posting             │   │
│  │          ↓                                               │   │
│  │   [4. Corrector]      →  Auto-fixes confident issues     │   │
│  │          ↓                                               │   │
│  │   [5. Issue Logger]   →  Flags uncertain issues          │   │
│  │          ↓                                               │   │
│  │   [6. Writer]         →  Inserts to GuestLedger DB       │   │
│  └──────────────────────────────────────────────────────────┘   │
│                                                                 │
│  Controllers │ Services │ Repositories │ Domain │ Validators    │
└────────────────────────────┬────────────────────────────────────┘
                             │ READ + WRITE
                             ▼
┌─────────────────────────────────────────────────────────────────┐
│                    GUEST LEDGER DATABASE                        │
│                   SQL Server @ 192.168.3.140                    │
│                   Database: GuestLedger                         │
│                                                                 │
│  GL_Entries      │ GL_Balance       │ GL_IssueLog               │
│  GL_Corrections  │ GL_ProcessingRun │ GL_ProcessingLog           │
└─────────────────────────────────────────────────────────────────┘
                             │
                             ▼
┌─────────────────────────────────────────────────────────────────┐
│                      FRONTEND DASHBOARD                         │
│              Angular 21 @ GuestLedger.Web (port 4200)           │
│                                                                 │
│  Processing Status │ Issue List │ Guest Balance │ Reports       │
└─────────────────────────────────────────────────────────────────┘
```

---

## 3. PROJECT LAYER STRUCTURE

```
GuestLedger.sln
│
├── src/
│   ├── GuestLedger.Domain/             ← No dependencies on anything
│   │   ├── Entities/                   ← DB table models (GuestLedger DB)
│   │   ├── SourceEntities/             ← Read-only models (HotelResWeb)
│   │   ├── Enums/                      ← RevenueType, IssueType, CorrectionType
│   │   ├── Interfaces/                 ← IRepository contracts
│   │   └── Rules/                      ← Processing rule definitions
│   │
│   ├── GuestLedger.Application/        ← Depends on Domain only
│   │   ├── Pipeline/                   ← Processing pipeline orchestrator
│   │   ├── Validators/                 ← Per-rule validators
│   │   ├── Correctors/                 ← Per-rule auto-correctors
│   │   ├── Services/                   ← Business logic services
│   │   └── DTOs/                       ← API request/response models
│   │
│   ├── GuestLedger.Infrastructure/     ← Depends on Domain + Application
│   │   ├── Repositories/               ← Dapper/EF implementations of interfaces
│   │   ├── Sql/                         ← Stored procedure scripts (version controlled)
│   │   │   └── GuestLedger_Reconciliation_Run.sql
│   │   ├── Data/                        ← (future) EF Core DbContexts
│   │   └── DependencyInjection.cs       ← DI registration for Infrastructure
│   │
│   ├── GuestLedger.Api/                ← Depends on all layers
│   │   ├── Controllers/                ← REST endpoints
│   │   ├── wwwroot/                    ← Static files (fallback if no Angular)
│   │   ├── Program.cs                  ← App bootstrap + DI + CORS + Swagger
│   │   └── appsettings.json            ← Config (credentials in Development.json)
│   │
│   └── GuestLedger.Web/                ← Angular 21 SPA (standalone)
│       ├── src/app/pages/              ← Page components (reconciliation, etc.)
│       ├── src/app/services/           ← API service (HttpClient calls)
│       ├── src/app/models/             ← TypeScript interfaces
│       ├── proxy.conf.json             ← Dev proxy → localhost:5045/api
│       └── angular.json                ← Angular config
```

---

## 4. DATABASE DESIGN

### 4A. GuestLedger DB — Tables

#### GL_Entries
Primary table. One row per verified posting per reservation per day.
```
GL_EntryId          INT IDENTITY PK
ReservationHeaderId INT NOT NULL        -- links to HotelResWeb
FolioHeaderId       INT NOT NULL        -- links to HotelResWeb
PostingDate         DATE NOT NULL       -- the night this entry is for
RevenueType         NVARCHAR(2) NOT NULL -- RR=Room, FB=Food, LN=Laundry, TX=Tax, etc.
ChargeCodeId        INT NOT NULL
Description         NVARCHAR(500)
DebitAmount         DECIMAL(18,4) NOT NULL DEFAULT 0
CreditAmount        DECIMAL(18,4) NOT NULL DEFAULT 0
NetAmount           DECIMAL(18,4)        -- DebitAmount - CreditAmount
SourceTable         NVARCHAR(100)        -- 'FolioWisePostingBreakUp' / 'ExtraPostingDetails'
SourceRowId         INT                  -- FK to source row
IsAutoCorrected     BIT NOT NULL DEFAULT 0
CorrectionLogId     INT NULL             -- FK to GL_Corrections if corrected
ProcessingRunId     INT NOT NULL         -- FK to GL_ProcessingRun
CreatedAt           DATETIME NOT NULL DEFAULT GETDATE()
```

#### GL_Balance
Running balance per reservation per day.
```
GL_BalanceId        INT IDENTITY PK
ReservationHeaderId INT NOT NULL
BalanceDate         DATE NOT NULL
OpeningBalance      DECIMAL(18,4) NOT NULL DEFAULT 0
TotalCharges        DECIMAL(18,4) NOT NULL DEFAULT 0
TotalPayments       DECIMAL(18,4) NOT NULL DEFAULT 0
TotalAdvances       DECIMAL(18,4) NOT NULL DEFAULT 0
ClosingBalance      DECIMAL(18,4) NOT NULL DEFAULT 0
HasIssues           BIT NOT NULL DEFAULT 0
ProcessingRunId     INT NOT NULL
CreatedAt           DATETIME NOT NULL DEFAULT GETDATE()
UNIQUE (ReservationHeaderId, BalanceDate)
```

#### GL_IssueLog
Every flagged issue that needs human review.
```
GL_IssueId          INT IDENTITY PK
ReservationHeaderId INT NOT NULL
FolioHeaderId       INT NULL
PostingDate         DATE NOT NULL
IssueType           NVARCHAR(50) NOT NULL   -- see Issue Types in rules doc
Severity            NVARCHAR(10) NOT NULL   -- CRITICAL / HIGH / MEDIUM / LOW
Description         NVARCHAR(2000) NOT NULL
AffectedTable       NVARCHAR(100)
AffectedRowId       INT
ExpectedValue       NVARCHAR(500)
ActualValue         NVARCHAR(500)
Status              NVARCHAR(20) NOT NULL DEFAULT 'Open'  -- Open / Resolved / Ignored
ResolvedBy          INT NULL
ResolvedAt          DATETIME NULL
ResolutionNotes     NVARCHAR(2000) NULL
ProcessingRunId     INT NOT NULL
CreatedAt           DATETIME NOT NULL DEFAULT GETDATE()
```

#### GL_Corrections
Every auto-correction made by the system.
```
GL_CorrectionId     INT IDENTITY PK
ReservationHeaderId INT NOT NULL
FolioHeaderId       INT NULL
PostingDate         DATE NOT NULL
CorrectionType      NVARCHAR(50) NOT NULL   -- see Correction Types in rules doc
Description         NVARCHAR(2000) NOT NULL
AffectedTable       NVARCHAR(100)
AffectedRowId       INT
ValueBefore         NVARCHAR(500)
ValueAfter          NVARCHAR(500)
ConfidenceLevel     NVARCHAR(10) NOT NULL   -- HIGH / MEDIUM
ProcessingRunId     INT NOT NULL
CreatedAt           DATETIME NOT NULL DEFAULT GETDATE()
```

#### GL_ProcessingRun
One record per processing run (per trigger).
```
GL_ProcessingRunId  INT IDENTITY PK
RunDate             DATE NOT NULL           -- hotel date being processed
DateRangeFrom       DATE NOT NULL
DateRangeTo         DATE NOT NULL
TriggeredBy         NVARCHAR(100)           -- 'NightAudit' / 'Manual' / 'API'
Status              NVARCHAR(20) NOT NULL   -- Running / Completed / Failed
TotalReservations   INT NULL
ProcessedOk         INT NULL
IssuesFound         INT NULL
CorrectionsApplied  INT NULL
StartedAt           DATETIME NOT NULL DEFAULT GETDATE()
CompletedAt         DATETIME NULL
ErrorMessage        NVARCHAR(MAX) NULL
```

#### GL_ProcessingLog
Detailed log per reservation per run.
```
GL_ProcessingLogId  INT IDENTITY PK
ProcessingRunId     INT NOT NULL
ReservationHeaderId INT NOT NULL
Status              NVARCHAR(20)    -- OK / HasIssues / Failed
IssueCount          INT DEFAULT 0
CorrectionCount     INT DEFAULT 0
Notes               NVARCHAR(MAX)
ProcessedAt         DATETIME NOT NULL DEFAULT GETDATE()
```

---

## 5. CONNECTION STRINGS

Credentials are stored in `appsettings.Development.json` (gitignored — never committed).

```json
{
  "ConnectionStrings": {
    "HotelResWeb": "Server=10.4.1.180;Database=hotelresweb;User Id=stplfo;Password=***;TrustServerCertificate=True;MultipleActiveResultSets=True;"
  }
}
```

**Note:** `appsettings.json` has a placeholder only. Real credentials in Development config only.

---

## 6. API ENDPOINT MAP

```
Reconciliation (Sprint 0 — LIVE)
  GET   /api/properties                          List active properties
  GET   /api/properties/{id}/hotel-date          Get hotel date for property
  POST  /api/reconciliation/run                  Run GL vs Summary comparison (SP-based)

Processing
  POST  /api/processing/run                     Trigger full run for date range
  POST  /api/processing/run/{reservationId}     Process single reservation
  GET   /api/processing/runs                    List all runs
  GET   /api/processing/runs/{runId}            Run status and summary

Guest Ledger
  GET   /api/ledger/{reservationId}             Full ledger entries
  GET   /api/ledger/{reservationId}/balance     Current balance
  GET   /api/ledger/{reservationId}/summary     Summary by revenue type

Issues
  GET   /api/issues                             List issues (filter: date, type, severity)
  GET   /api/issues/{issueId}                   Single issue detail
  PUT   /api/issues/{issueId}/resolve           Resolve an issue

Corrections
  GET   /api/corrections                        List corrections (filter: date, type)
  GET   /api/corrections/{reservationId}        Corrections for one reservation

Reports
  GET   /api/reports/revenue/{date}             Revenue by type for a date
  GET   /api/reports/outstanding-balances       All non-zero balances
  GET   /api/reports/issues-summary/{date}      Issue summary for a date
```

---

## 7. KEY DESIGN DECISIONS

| Decision | Choice | Reason |
|----------|--------|--------|
| Source DB access | Read-only EF context | Never risk corrupting front-office data |
| Idempotency | Delete existing run data, reprocess | Safe to re-run any date range |
| Room revenue source | FolioWisePostingBreakUp ONLY | Breakup is the authoritative nightly calculation |
| Void detection | IsVoided=1 OR missing row (after schema fix) | Handle both old and new void pattern |
| Room change | Use GetLatestReservationHeaderIdByRoomId | Already built and tested in front-office |
| Balance formula | Opening + Charges - Payments - Advances = Closing | Standard hotel accounting |
| Error strategy | Log and continue per reservation | One bad reservation should not stop others |
| **Reconciliation query** | **Stored Procedure (not raw SQL)** | **Raw SQL from C# was slow due to parameter sniffing. SP has pre-compiled plan, matches SSMS speed** |
| **Reconciliation SP** | **`GuestLedger_Reconciliation_Run`** | **Based on proven production SP `DayEndSummary_InhouseRevenueMissMatch_Send_Mail`, email logic removed** |
| **Frontend** | **Angular 21 (standalone components)** | **Separate SPA with proxy to .NET API. Not Blazor — team has Angular experience** |
| **Hotel date** | **`FOSettings.CurrentDate WHERE PropertyId=@PropertyId`** | **Date pickers restricted to before hotel date** |
| **Query engine** | **Dapper `QueryMultipleAsync` calling SP** | **SP returns 2 result sets (daily + totals), Dapper reads both** |

---

## 8. SPRINT 0 ARCHITECTURE — AI Guest Ledger Reconciliation

### Process Flow
```
User selects Property + Date Range (max 10 days, DateTo < hotel date)
         │
         ▼
┌─────────────────────────────────────────────────────────┐
│  Angular Frontend (port 4200)                            │
│  → POST /api/reconciliation/run                          │
│    { propertyId, dateFrom, dateTo }                      │
└────────────────┬────────────────────────────────────────┘
                 │ proxy → /api/*
                 ▼
┌─────────────────────────────────────────────────────────┐
│  .NET 8 API (port 5045)                                  │
│  ReconciliationController → ReconciliationService        │
│                                                          │
│  STEP 1: Validate (10-day max, DateTo < hotel date)      │
│  STEP 2: For each day in range:                          │
│    → Soft-delete existing AI records (IsActive=0)        │
│    → EXEC DayEnd_SummaryGuestLedger_M_Save_Ai_Agent     │
│      (inserts fresh records into AI table)               │
│  STEP 3: EXEC DayEndSummary_InhouseRevenueMissMatch      │
│    (compares AI table vs original, returns mismatches)   │
│  STEP 4: Return results to Angular                       │
└────────────────┬────────────────────────────────────────┘
                 │ Dapper → EXEC SPs
                 ▼
┌─────────────────────────────────────────────────────────┐
│  SQL Server (10.4.1.180) — hotelresweb DB                │
│                                                          │
│  NEW TABLE: DayEndSummaryGuestLedger_AiAgents            │
│    (same columns as original + IsActive, RunId,          │
│     DeactivatedAt, ProcessedByUserId)                    │
│                                                          │
│  NEW SP 1: DayEnd_SummaryGuestLedger_M_Save_Ai_Agent    │
│    → Bulk-loads source data into temp tables              │
│    → Uses UDFs for room change resolution                │
│    → Calculates all revenue types per reservation        │
│    → Inserts into DayEndSummaryGuestLedger_AiAgents      │
│                                                          │
│  NEW SP 2: DayEndSummary_InhouseRevenueMissMatch         │
│    → Compares AI table vs DayEndSummaryGuestLedger       │
│    → Returns: revenue mismatches + balance mismatches    │
│    → NO email — result sets only                         │
│                                                          │
│  Reads from (source tables — READ ONLY):                 │
│  ├─ FolioHeader / FolioHeaderHistory                     │
│  ├─ FolioDetails / FolioDetailsHistory                   │
│  ├─ FoliowiseTaxDetails / FoliowiseTaxDetailsHistory     │
│  ├─ ExtraPostingDetails                                  │
│  ├─ InhouseReservationHeaders / Details                  │
│  ├─ CheckedOutReservationHeaders / Details               │
│  ├─ ChargeCodes (RevenueType: R/F/E/D/A)                │
│  ├─ BillSettlementDetails                                │
│  ├─ Folio_TransferLog                                    │
│  ├─ TaxRemovedFoliowiseTaxDetailItems                    │
│  ├─ RoomDetails                                          │
│  └─ DayEndSummaryGuestLedger (for OpeningBalance Day 1)  │
│                                                          │
│  UDFs used:                                              │
│  ├─ GetLatestRoomIdByReservationHeaderId                 │
│  ├─ GetLatestReservationHeaderIdBYRoomId                 │
│  └─ GetRoomCodeByRoomId                                  │
└─────────────────────────────────────────────────────────┘
```

### New Table: DayEndSummaryGuestLedger_AiAgents
```sql
-- Same columns as DayEndSummaryGuestLedger PLUS:
IsActive              BIT NOT NULL DEFAULT 1      -- soft delete
RunId                 UNIQUEIDENTIFIER NOT NULL    -- groups records per run
DeactivatedAt         DATETIME NULL                -- when soft-deleted
ProcessedByUserId     INT NOT NULL DEFAULT 1       -- who triggered
```

### SP Optimization Strategy (vs original DayEnd_SummaryGuestLedger_M_Save)

| Original (slow) | Optimized (new) |
|-----------------|-----------------|
| Queries FolioHeader per reservation | Bulk-load ALL folio data into #tempFolioHeader once |
| Queries FolioDetails per reservation | Bulk-load ALL folio details into #tempFolioDetails once |
| Queries ExtraPostingDetails per reservation | Bulk-load ALL extras into #tempExtraPostings once |
| Queries ChargeCodes per revenue type per reservation | Pre-load charge code IDs into temp tables by RevenueType |
| Queries RoomDetails per reservation | Pre-load room codes into temp table |
| Queries GuestProfiles per reservation | Pre-load guest names into temp table |
| `CONVERT(DATE, ChargeDate) = CONVERT(DATE, @HotelDate)` (non-sargable) | Use date range: `ChargeDate >= @HotelDate AND ChargeDate < DATEADD(DAY, 1, @HotelDate)` |
| Per-reservation WHILE loop with individual SETs | Same loop but reads from pre-loaded temp tables (no DB hits inside loop) |

### API Endpoints (Sprint 0)

```
GET   /api/properties                         List active properties
GET   /api/properties/{id}/hotel-date         Get hotel date for property
POST  /api/reconciliation/run                 Run AI guest ledger + comparison
      Body: { propertyId, dateFrom, dateTo }
      Response: { runId, dailyResults[], revenueMismatches[], balanceMismatches[], summary }
```

### Key Files to Create

| Layer | File | Purpose |
|-------|------|---------|
| **SQL** | `Sql/DayEndSummaryGuestLedger_AiAgents_Table.sql` | CREATE TABLE script |
| **SQL** | `Sql/DayEnd_SummaryGuestLedger_M_Save_Ai_Agent.sql` | Optimized guest ledger SP |
| **SQL** | `Sql/DayEndSummary_InhouseRevenueMissMatch.sql` | Comparison SP (no email) |
| **Domain** | `Entities/GuestLedgerDay.cs` | AI table row model |
| **Domain** | `Entities/RevenueMismatch.cs` | Revenue mismatch model |
| **Domain** | `Entities/BalanceMismatch.cs` | Balance mismatch model |
| **Domain** | `Interfaces/IGuestLedgerRepository.cs` | Repository contract |
| **Application** | `Services/ReconciliationService.cs` | Orchestrates: validate → run SP per day → compare → return |
| **Application** | `DTOs/ReconciliationRequest.cs` | Input (PropertyId, DateFrom, DateTo) |
| **Application** | `DTOs/ReconciliationResponse.cs` | Output (daily data, mismatches, summary) |
| **Infrastructure** | `Repositories/GuestLedgerRepository.cs` | Calls both SPs via Dapper |
| **Api** | `Controllers/ReconciliationController.cs` | POST /api/reconciliation/run |
| **Angular** | `pages/reconciliation/` | UI component |
| **Angular** | `services/api.ts` | HTTP calls |
