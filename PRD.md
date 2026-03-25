# Product Requirements Document — Guest Ledger System
**Version:** 1.0-draft
**Date:** 2026-03-17
**Status:** Draft — Pending BA Review

---

## 1. EXECUTIVE SUMMARY

The Guest Ledger System is a new, standalone .NET 8 REST API that reads from the existing
HotelResWeb (front-office) database, validates and corrects all financial postings for every
active reservation, and writes clean, verified ledger entries into a separate `GuestLedger`
database. It provides a real-time, accurate view of every guest's financial position from
arrival to departure, with full audit trail and correction logging.

---

## 2. PROBLEM STATEMENT

The current front-office system has the following critical financial accuracy problems:

1. Room revenue is double-calculated on every night audit (ISSUE 001, 002)
2. Voided postings leave no audit trail — data is permanently deleted (ISSUE 003)
3. Revenue reports pull from wrong tables — FolioDetails instead of BreakUp (ISSUE 005)
4. Room changes and transfers can cause orphan ledger entries (ISSUE 008)
5. Guests can check out with non-zero balances — no enforcement (ISSUE 009)
6. Advance deposits are not reflected in real-time guest balance (PROCESS P002)

The result: the hotel cannot trust its own guest ledger figures.
Night audit closing balances, revenue per segment, and outstanding balance per guest
are all potentially incorrect.

---

## 3. GOALS

| # | Goal |
|---|------|
| G1 | Produce a per-reservation, per-day accurate guest ledger balance |
| G2 | Auto-correct postings where the system can confidently determine the right value |
| G3 | Flag postings that require human review with full context |
| G4 | Ensure guest ledger balance = 0 at checkout for every reservation |
| G5 | Get room revenue from FolioWisePostingBreakUp (not FolioDetails) |
| G6 | Handle all 12 revenue types correctly |
| G7 | Full audit trail — every correction, every flag, every calculation is logged |
| G8 | Provide a REST API for integration with front-office and reporting tools |

---

## 4. NON-GOALS (OUT OF SCOPE FOR V1)

- Replacing the existing front-office system
- Writing back to HotelResWeb (read-only access to source DB)
- POS integration beyond what is already in the night audit
- Mobile app or guest-facing portal
- Multi-property support (single property only in V1)
- **Folio Splits** — multi-folio per reservation handling (deferred to V2)
- **Void Postings** — soft-delete void detection and reversal matching (deferred to V2)
- **Group Settlements** — master folio group payment validation (deferred to V2)

---

## 5. USERS

| Role | What they need |
|------|---------------|
| Night Auditor | Confirm all postings are correct before closing the day |
| Front Desk Manager | See real-time guest balance, identify guests with issues |
| Accounts | Accurate revenue per type per day, reconcile with GL |
| System / Night Audit Job | API trigger to process all in-house guests each night |

---

## 6. SYSTEM ARCHITECTURE

```
┌─────────────────────────────────────────────────────────┐
│                 HotelResWeb DB (read-only)               │
│  ReservationHeaders, FolioDetails, ExtraPostingDetails  │
│  FolioWisePostingBreakUp, ChargeCodes, FolioHeader      │
└────────────────────┬────────────────────────────────────┘
                     │ reads via EF Core (read-only context)
                     ▼
┌─────────────────────────────────────────────────────────┐
│              GuestLedger.Api (.NET 8 REST API)          │
│                                                         │
│  ┌─────────────┐  ┌──────────────┐  ┌───────────────┐  │
│  │  Validation  │  │  Correction  │  │   Flagging    │  │
│  │   Engine    │  │   Engine     │  │   Engine      │  │
│  └─────────────┘  └──────────────┘  └───────────────┘  │
│                                                         │
│  ┌──────────────────────────────────────────────────┐   │
│  │              Processing Pipeline                  │   │
│  │  Reservation → Per Day → Per Posting Type →      │   │
│  │  Validate → Correct/Flag → Write to GuestLedger  │   │
│  └──────────────────────────────────────────────────┘   │
└────────────────────┬────────────────────────────────────┘
                     │ writes via EF Core (write context)
                     ▼
┌─────────────────────────────────────────────────────────┐
│              GuestLedger DB (192.168.3.140)             │
│                                                         │
│  GuestLedgerEntries     — verified posting records      │
│  PostingIssues          — flagged items for review      │
│  ProcessingLog          — audit trail of all runs       │
│  GuestLedgerBalance     — running balance per res/day   │
│  CorrectionLog          — every auto-correction made    │
└─────────────────────────────────────────────────────────┘
```

---

## 7. FUNCTIONAL REQUIREMENTS

### === SPRINT 0 — FIRST DELIVERABLE (FEAT-E0-001) ===

### FR-S0-01: Property Selection & Hotel Date
- User selects a Property from a dropdown (source: `Properties` table — columns: `Id`, `Name`, `Prefix`, `IsActive`)
- On property selection, system fetches hotel date from `FOSettings.CurrentDate WHERE PropertyId = @PropertyId`
- DateTo picker MUST NOT exceed hotel date - 1 (cannot process today or future)
- Date range limited to max 10 days

### FR-S0-02: AI Guest Ledger Table (`DayEndSummaryGuestLedger_AiAgents`)
- New table in `hotelresweb` database — same columns as `DayEndSummaryGuestLedger` PLUS:
  | Extra Column | Type | Purpose |
  |-------------|------|---------|
  | `IsActive` | BIT DEFAULT 1 | Soft delete (1=current, 0=old run) |
  | `RunId` | UNIQUEIDENTIFIER | Groups records from the same processing run |
  | `DeactivatedAt` | DATETIME NULL | When the record was soft-deleted |
  | `ProcessedByUserId` | INT | Who triggered this run (default: 1 = system) |
- On re-run for same dates: existing records are **soft-deleted** (IsActive=0, DeactivatedAt=GETDATE()), then fresh records inserted as IsActive=1
- Old data preserved for audit/comparison

### FR-S0-03: Optimized Guest Ledger SP (`DayEnd_SummaryGuestLedger_M_Save_Ai_Agent`)
- New SP based on existing `DayEnd_SummaryGuestLedger_M_Save` but **optimized**:
  - Bulk-load source data into temp tables upfront (FolioHeader, FolioDetails, FoliowiseTaxDetails, ExtraPostingDetails, InhouseReservationHeaders, CheckedOutReservationHeaders) — avoid per-reservation DB hits
  - Use reusable UDFs: `GetLatestRoomIdByReservationHeaderId`, `GetLatestReservationHeaderIdBYRoomId`, `GetRoomCodeByRoomId` for room change resolution
  - Same calculation logic: OpeningBalance, RoomRev, FnB, ExtraRev, Discount, Rebates, Deposits, DepositRefund, PostingIn, PostingOut, Settlements, GainOrLoss, TaxRemoval, ClosingBalance
  - Inserts into `DayEndSummaryGuestLedger_AiAgents` (NOT the original table)
- Parameters: `@PropertyId INT, @HotelDate DATE, @UserId INT`
- Called date-by-date for the selected range from the API
- Day 1 OpeningBalance from **original** `DayEndSummaryGuestLedger` (previous day)
- Day 2+ OpeningBalance chains from **AI table** (previous day's ClosingBalance)

### FR-S0-04: Mismatch Detection (`DayEndSummary_InhouseRevenueMissMatch`)
- New SP based on `DayEndSummary_InhouseRevenueMissMatch_Send_Mail` — **renamed, no email**
- Compares `DayEndSummaryGuestLedger_AiAgents` (IsActive=1) vs original `DayEndSummaryGuestLedger` for the same date range
- Two types of mismatches detected:
  1. **Revenue mismatch** — GL value vs FO value per revenue type (Room Rev, Restaurant/Extra, Discounts, Rebates, Advances, Refunds, Settlements, Direct Entries, Tax Removals)
  2. **Closing/Opening balance mismatch** — previous day's ClosingBalance ≠ current day's OpeningBalance per reservation
- Returns result sets (no email, no HTML) for display in Angular UI
- If no mismatches → show "No issues found"

### FR-S0-05: Angular UI — Reconciliation Dashboard
- Property dropdown → date range (max 10 days, DateTo < hotel date)
- "Run" button → calls API → runs SP date-by-date → stores in AI table → runs comparison
- Results displayed:
  - Day-by-day revenue comparison table (GL vs FO vs Diff per type)
  - Per-reservation balance mismatch list (if any)
  - Summary: total days processed, mismatches found
- Pagination for large result sets

### FR-S0-06: Reference SPs and Functions (from existing system)
- `DayEnd_SummaryGuestLedger_M_Save` — existing SP to base the optimized version on
- `DayEndSummary_InhouseRevenueMissMatch_Send_Mail` — existing mismatch SP to base comparison on
- `Folio_T_RoomToRoomTransfer` — reference for optimized temp table patterns and function usage
- `Folio_U_CreateFolioHeaderIfNotExists` — reference for folio creation pattern
- `GetLatestRoomIdByReservationHeaderId` — UDF: resolves current room after room change
- `GetLatestReservationHeaderIdBYRoomId` — UDF: resolves current reservation for a room (has known bug: no TOP(1))
- `GetRoomCodeByRoomId` — UDF: gets room code by room ID

### === END SPRINT 0 ===

---

### FR-01: Reservation Processing
- System MUST process every in-house reservation
- System MUST process every night from check-in date to current hotel date
- System MUST be idempotent — running twice produces same result (no duplicates)

### FR-02: Room Revenue Validation
- System MUST read room revenue from `FolioWisePostingBreakUp` (not FolioDetails)
- System MUST verify rate = contracted rate from `ReservationHeaders`
- System MUST verify tax is correctly applied per charge code tax rules
- System MUST detect and flag duplicate breakup rows (ISSUE 002)
- Auto-correct: if duplicate detected, take the correct single value and flag the duplicate
- **Full analysis:** [modules/ROOM_REVENUE_ISSUES.md](modules/ROOM_REVENUE_ISSUES.md)
- **13 known issues identified** (2 Critical, 7 High, 4 Medium)
- **9 validation rules defined** (VAL-RR-01 through VAL-RR-09)
- **3 implementation phases:** Compare & Detect → Identify Root Cause → Auto-Correct

### FR-03: Extra Posting Validation
- System MUST validate every row in `ExtraPostingDetails` for in-house reservations
- System MUST verify charge code exists and RevenueType is classified
- System MUST verify DR/CR sign is correct for the charge code type
- Flag: unclassified charge codes (RevenueType NULL)

### FR-04: Void / Reversal Handling
- System MUST detect voided postings (currently: rows deleted, or IsVoided = 1 after fix)
- System MUST ensure voids are balanced (original + reversal = 0)
- Flag: any void without a matching reversal entry

### FR-05: Room Transfer Handling
- System MUST use `GetLatestReservationHeaderIdBYRoomId` and `GetLatestRoomIdByReservationHeaderId`
  to resolve current room/reservation for any folio
- System MUST check `Folio_TransferLog` to correctly attribute revenue after room change
- System MUST not double-count charges across old room and new room

### FR-06: Advance Deposit Handling
- System MUST include advance deposits in the running guest balance
- System MUST show balance net of advance payments
- System MUST detect and FLAG: orphaned advance, currency mismatch, refund > paid, excess advance, double application
- System MUST AUTO-CORRECT: duplicate advance application (keep one, remove extra)
- System MUST convert advance amounts to base currency (LKR) using configured FX policy (A=Receipt Rate, B=Current Rate)
- System MUST write advance lifecycle to GL_AdvanceTracking per processing run
- Full detail: [modules/01_ADVANCE_DEPOSITS.md](modules/01_ADVANCE_DEPOSITS.md)

### FR-06b: Discount Handling
- System MUST detect discount lines in FolioDetails by ChargeCode RevenueType = 'D'
- System MUST FLAG: unauthorized discounts, discounts with no original charge, discounts exceeding original charge
- Full detail: [modules/05_DISCOUNTS.md](modules/05_DISCOUNTS.md)

### FR-06c: Rebate Handling
- System MUST detect rebate lines in FolioDetails by ChargeCode RevenueType = 'RB'
- System MUST FLAG: rebates with no reason code, no original posting, or exceeding original posting
- Full detail: [modules/06_REBATES.md](modules/06_REBATES.md)

### FR-06d: Refund Handling
- System MUST detect refund lines in FolioDetails by ChargeCode RevenueType = 'RF'
- System MUST FLAG: refunds with no original charge reference, refunds exceeding original, unauthorized refunds
- Full detail: [modules/07_REFUNDS.md](modules/07_REFUNDS.md)

### FR-06e: Tax Removal Handling
- System MUST detect tax removal lines in FolioDetails
- System MUST FLAG: tax removals without exemption record, removals exceeding tax posted, charge code mismatches
- Full detail: [modules/08_TAX_REMOVALS.md](modules/08_TAX_REMOVALS.md)

### FR-06f: Group Settlement Handling
- System MUST detect group settlement entries in FolioDetails
- System MUST FLAG: group settlement ≠ sum of folios, any folio unsettled after group payment, no master folio reference
- Full detail: [modules/12_GROUP_SETTLEMENTS.md](modules/12_GROUP_SETTLEMENTS.md)

### FR-07: Running Balance
- For each reservation, system MUST maintain:
  `Opening Balance + Charges - Payments - Advance Applied = Closing Balance`
- Balance MUST be calculated per day
- System MUST flag any checked-out reservation with non-zero closing balance

### FR-08: Auto-Correction Rules
The system will auto-correct when it can be confident. Examples:
| Scenario | Auto-Correct Action |
|----------|-------------------|
| Duplicate breakup row | Keep one, mark other as duplicate |
| Rate matches contracted rate but tax is missing | Calculate and add tax entry |
| Room revenue posted to wrong folio (room change) | Reallocate to correct folio |
| DR/CR sign wrong for known charge type | Flip sign, log correction |

### FR-09: Flagging Rules
Flag (do not auto-correct) when:
| Scenario | Flag Reason |
|----------|------------|
| Rate does not match contracted rate | RateMismatch — needs human review |
| Charge code RevenueType not classified | UnclassifiedChargeCode |
| Void without matching reversal | UnbalancedVoid |
| Admin correction table has entry for this posting | AdminCorrectionExists |
| Package breakup missing (room only, no F&B component) | MissingPackageBreakup |

### FR-11: Property Selection
- System MUST provide a list of active properties from the Properties table
- GET /api/properties returns PropertyId, PropertyName, PropertyCode for all active properties
- Frontend dropdown loads properties on page load

### FR-12: GL Reconciliation Frontend
- System MUST provide a web-based UI (served from the API) for running reconciliation
- UI MUST include: Property dropdown, Date From picker, Date To picker, Run button
- Date range validation on frontend: max 10 days, DateTo >= DateFrom
- Results displayed in a day-by-day comparison table with color-coded differences
- Totals displayed with DR/CR breakdown
- No email — view only

### FR-14: Hotel Date Restriction
- When a property is selected, system MUST fetch the current hotel date from `FOSettings.CurrentDate WHERE PropertyId = @PropertyId`
- DateTo MUST be before the hotel CurrentDate (cannot reconcile today or future dates)
- Server-side validation MUST reject any request where DateTo >= hotel CurrentDate
- API endpoint: `GET /api/properties/{propertyId}/hotel-date` returns the hotel date

### FR-15: Reconciliation Pagination & Optimization
- Reconciliation results MUST be paginated (page number + page size)
- Default page size: 10 days per page
- SQL query MUST run as a single batch (not day-by-day loop) for performance
- Response includes: totalDays, currentPage, pageSize, totalPages

### FR-13: GL Reconciliation Runner
- System MUST allow user to select a PropertyId and a date range (DateFrom, DateTo)
- Date range MUST be limited to a maximum of 10 days — system MUST reject requests exceeding 10 days
- PropertyId MUST be validated against the Properties table
- System MUST compare **two data sources** day-by-day:
  - **Source A:** GL entries from `eFinancials_Accounting..AccTxnDetails` + `accHistoryAccTxnDetails`
    (filtered by blockcode='INH' via `Destinity_GLIntegrationAccountMapping`)
  - **Source B:** `hotelresweb..DayEndSummaryGuestLedger`
- System MUST compare the following **9 revenue types** per day:
  | # | Revenue Type | GL Source (AccTxnDetails) | Summary Source (DayEndSummaryGuestLedger) |
  |---|-------------|--------------------------|------------------------------------------|
  | 1 | Room Revenue | modname='H', Narration='Room Sale' | RoomRev column |
  | 2 | Restaurant & Extra | modname='R' + Extra Posting narrations | FnB + ExtraRev columns |
  | 3 | Discounts | narration LIKE '%Discount%' | Discount column |
  | 4 | Rebates | narration LIKE '%Rebate%' | Rebates column |
  | 5 | Advances | narration LIKE 'Advance Received from Document No%' | Deposits column |
  | 6 | Refunds | narration LIKE '%Advance Refund from Document No%' | DepositRefund column |
  | 7 | Settlements | narration LIKE 'Settlement of Room Sales for Invoice No%' | Settlements column (×-1) |
  | 8 | Direct Entries | modname NOT IN ('R','H') | — (GL only) |
  | 9 | Tax Removals | — (Summary only) | TaxRemoval column |
- For each day, system MUST show: GL Amount, Summary Amount, Difference
- System MUST also show Opening Balance and Closing Balance from DayEndSummaryGuestLedger
- System MUST produce a totals summary with DR/CR breakdown of all differences
- Output is **view only** — no email, no write-back
- This is the **first deliverable** — validates the data before building the full pipeline
- Reference SQL: [reference/GL_DIFF_QUERY.sql](reference/GL_DIFF_QUERY.sql)
- Reference SP: `DayEndSummary_InhouseRevenueMissMatch_Send_Mail` (existing production SP)

### FR-16: SP-Based Reconciliation Execution (CR-E0-003)
- System MUST use a **stored procedure** (`GuestLedger_Reconciliation_Run`) for the reconciliation query instead of raw SQL from C#
- SP is based on the proven production SP `DayEndSummary_InhouseRevenueMissMatch_Send_Mail` (email logic removed)
- SP MUST accept: `@PropertyID INT, @DateStart DATE, @DateEnd DATE`
- SP MUST return two result sets:
  - **Result Set 1:** Day-by-day comparison (BusinessDate, GL values, FO values, differences per revenue type, Opening/Closing balance)
  - **Result Set 2:** Totals by revenue type (RevType, GlValue, FoValue, DiffTotal)
- C# repository calls SP via Dapper `QueryMultipleAsync` with `CommandType.StoredProcedure`
- **Why:** Raw SQL from C# was slow due to parameter sniffing and 20 repeated subqueries. SP has pre-compiled cached execution plan — matches SSMS speed.
- SP script location: [src/GuestLedger.Infrastructure/Sql/GuestLedger_Reconciliation_Run.sql](src/GuestLedger.Infrastructure/Sql/GuestLedger_Reconciliation_Run.sql)

### FR-10: REST API Endpoints

```
POST   /api/reconciliation/run            — run GL vs Summary reconciliation for property + date range (max 10 days)
GET    /api/reconciliation/{runId}        — get reconciliation results (day-by-day + totals)

POST   /api/processing/run               — trigger full processing run for hotel date
POST   /api/processing/run/{reservationId} — process single reservation
GET    /api/processing/status/{runId}    — check processing run status

GET    /api/guest-ledger/{reservationId}        — full ledger for reservation
GET    /api/guest-ledger/{reservationId}/balance — current balance
GET    /api/guest-ledger/{reservationId}/entries — all entries with detail

GET    /api/issues                        — all flagged issues (with filters)
GET    /api/issues/{issueId}             — single issue detail
PUT    /api/issues/{issueId}/resolve     — mark issue resolved (manual fix done)

GET    /api/corrections                  — all auto-corrections applied
GET    /api/report/revenue/{date}        — revenue by type for a date
GET    /api/report/outstanding-balances  — all reservations with non-zero balance
```

---

## 8. NON-FUNCTIONAL REQUIREMENTS

| # | Requirement |
|---|------------|
| NFR-01 | Processing 100 in-house reservations must complete within 60 seconds |
| NFR-02 | API response time < 500ms for all GET endpoints |
| NFR-03 | All processing is idempotent — safe to re-run |
| NFR-04 | All DB writes are transactional — partial failure rolls back |
| NFR-05 | Source DB (HotelResWeb) is READ-ONLY — no writes ever |
| NFR-06 | Full error logging with correlation IDs |
| NFR-07 | API must be secured (JWT or API key — TBD) |

---

## 9. DATA SOURCES (READ FROM HotelResWeb)

| Table | Purpose |
|-------|---------|
| ReservationHeaders | Reservation master — contracted rate, dates, status |
| FolioHeader | Folio master per reservation |
| FolioDetails | Individual charge lines on folio |
| FolioWisePostingBreakUp | Per-night room revenue breakdown (PRIMARY source) |
| ExtraPostingDetails | Extra charges (F&B, laundry, misc) |
| ChargeCodes | Charge classification |
| AdvanceRequestHeaders | Advance deposit headers |
| AdvanceRequestDetails | Advance deposit line items |
| Folio_TransferLog | Room transfer history |
| DayEndSummaryGuestLedger | Existing daily summary (reference/comparison) |
| Admin_ExtraPostingIssues | Admin corrections to apply |
| Admin_Folio_RatesUpdated | Rate corrections to apply |
| **eFinancials_Accounting Tables** | |
| AccTxnDetails | Current period GL transaction entries |
| accHistoryAccTxnDetails | Historical GL transaction entries |
| Destinity_GLIntegrationAccountMapping | Maps blockcode (e.g., 'INH') to GL account codes |

---

## 10. GUEST LEDGER DB TABLES (WRITE TO GuestLedger DB)

| Table | Purpose |
|-------|---------|
| GuestLedgerEntries | Verified posting records (one per charge per night per reservation) |
| GuestLedgerBalance | Running balance per reservation per day |
| PostingIssues | Flagged items requiring human review |
| CorrectionLog | Every auto-correction made with before/after values |
| ProcessingRun | Each processing run record (start, end, count, errors) |
| ProcessingLog | Detailed per-reservation processing log |

---

## 11. TECHNOLOGY STACK

| Layer | Technology |
|-------|-----------|
| Language | C# 12 / .NET 8 |
| API Framework | ASP.NET Core Web API |
| ORM | Entity Framework Core 8 |
| Source DB Connection | EF Core read-only DbContext → HotelResWeb |
| Ledger DB Connection | EF Core read-write DbContext → GuestLedger |
| DB Server | SQL Server @ 192.168.3.140 (sa / tommy) |
| API Documentation | Swagger / OpenAPI |
| Logging | Serilog |
| Architecture | Clean Architecture (Domain / Application / Infrastructure / API) |

---

## 12. OPEN QUESTIONS (For BA Review)

| # | Question | Status |
|---|----------|--------|
| Q1 | What is the hotel date lookup — which table/field defines "today" in the system? | Open |
| Q2 | Are there multiple properties/companies in this DB or single property? | Open |
| Q3 | Should the Guest Ledger run automatically after night audit, or manually triggered? | Open |
| Q4 | For the frontend — is this a new web app or integrated into existing front-office UI? | Open |
| Q5 | JWT auth or API key for securing the REST API? | Open |
| Q6 | Are package rate breakup rules stored in DB or hardcoded in SP? | Open |
