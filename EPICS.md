# Guest Ledger System — Epics & User Stories
**Version:** 1.0-draft
**Date:** 2026-03-17

---

## EPIC 0: AI Guest Ledger Reconciliation (First Deliverable)
**Goal:** Recalculate guest ledger using an optimized SP, store in a new AI table, compare against existing DayEndSummaryGuestLedger, and show mismatches in Angular UI.

**Requirement:** [PRD FR-S0-01 through FR-S0-06](PRD.md)
**Reference SPs:** `DayEnd_SummaryGuestLedger_M_Save`, `DayEndSummary_InhouseRevenueMissMatch_Send_Mail`, `Folio_T_RoomToRoomTransfer`

### Stories
| ID | Story | Acceptance Criteria | Status |
|----|-------|-------------------|--------|
| E0-S01 | As a developer, I need the .NET 8 solution with Clean Architecture (Domain, Application, Infrastructure, Api) + Angular project | Solution builds zero errors; Angular builds zero errors; project references correct | Pending |
| E0-S02 | As a developer, I need the `DayEndSummaryGuestLedger_AiAgents` table created in hotelresweb | Same columns as DayEndSummaryGuestLedger + IsActive, RunId, DeactivatedAt, ProcessedByUserId; soft delete works | Pending |
| E0-S03 | As a developer, I need the optimized SP `DayEnd_SummaryGuestLedger_M_Save_Ai_Agent` | Bulk-loads source data into temp tables; uses UDFs for room resolution; calculates all revenue types; inserts into AI table; soft-deletes on re-run | Pending |
| E0-S04 | As a developer, I need the comparison SP `DayEndSummary_InhouseRevenueMissMatch` (no email) | Compares AI table vs original table; returns revenue mismatches + balance mismatches as result sets; no email logic | Pending |
| E0-S05 | As a developer, I need the backend API: properties, hotel date, run reconciliation, get results | GET /api/properties; GET /api/properties/{id}/hotel-date; POST /api/reconciliation/run (calls SP day-by-day, then comparison); GET results with pagination | Pending |
| E0-S06 | As a user, I need Angular UI: property dropdown, date pickers (max 10 days, < hotel date), Run button, results display | Property loads from API; hotel date restricts pickers; Run triggers processing; day-by-day table + mismatch list displayed | Pending |
| E0-S07 | As a QA, I need to verify AI table values match original SP output, and mismatches are correctly detected | Run original SP + new SP for same dates; values match; known mismatches shown correctly | Pending |

---

## EPIC 1: Foundation & Infrastructure
**Goal:** Set up the project, databases, connections, and skeleton API so all other epics can build on top.

### Stories
| ID | Story | Acceptance Criteria |
|----|-------|-------------------|
| E1-S1 | As a developer, I need the .NET 8 solution with 4 projects (Domain, Application, Infrastructure, Api) | Solution builds, all projects referenced correctly |
| E1-S2 | As a developer, I need EF Core configured with two DB contexts (read-only HotelResWeb, read-write GuestLedger) | Can connect to both DBs, migrations run cleanly |
| E1-S3 | As a developer, I need the GuestLedger database created with all tables and indexes | All tables exist, EF migrations applied |
| E1-S4 | As a developer, I need Swagger/OpenAPI configured so the API is self-documenting | All endpoints visible in Swagger UI |
| E1-S5 | As a developer, I need Serilog configured with structured logging and correlation IDs | All requests/errors logged with trace IDs |
| E1-S6 | As a developer, I need health check endpoints for both DB connections | GET /health returns status of both DB connections |

---

## EPIC 2: Source Data Mapping (Read from HotelResWeb)
**Goal:** Map all source tables from HotelResWeb into EF Core read-only entities so the processing pipeline has accurate data.

### Stories
| ID | Story | Acceptance Criteria |
|----|-------|-------------------|
| E2-S1 | As a developer, I need EF Core entities for ReservationHeaders, FolioHeader, FolioDetails | Can query all three tables, unit tests pass |
| E2-S2 | As a developer, I need EF Core entities for FolioWisePostingBreakUp and ExtraPostingDetails | Breakup rows queryable per reservation per date |
| E2-S3 | As a developer, I need EF Core entities for ChargeCodes with RevenueType | Can filter charge codes by revenue type |
| E2-S4 | As a developer, I need EF Core entities for AdvanceRequestHeaders and Details | Can sum advances per reservation |
| E2-S5 | As a developer, I need EF Core entities for Folio_TransferLog | Can retrieve transfer history for a reservation |
| E2-S6 | As a developer, I need repository interfaces defined for all source queries | IReservationRepository, IFolioRepository, IPostingRepository |
| E2-S7 | As a developer, I need the reusable lookup functions (GetLatestReservationHeaderIdByRoomId, GetLatestRoomIdByReservationHeaderId) integrated as repository methods | Can resolve current room/reservation for any folio |

---

## EPIC 3: Processing Pipeline — Room Revenue
**Goal:** Validate room revenue per reservation per night using FolioWisePostingBreakUp as the authoritative source.

### Stories
| ID | Story | Acceptance Criteria |
|----|-------|-------------------|
| E3-S1 | As the system, I need to retrieve all in-house reservations for the processing date | Returns correct list with no duplicates (ISSUE 002 fix) |
| E3-S2 | As the system, I need to validate that a breakup row exists for every night of a stay | Flags MissingBreakup if any night has no breakup row |
| E3-S3 | As the system, I need to detect duplicate breakup rows for the same night | Auto-corrects: keep one, log duplicate as CorrectionLog entry |
| E3-S4 | As the system, I need to compare room rate in breakup to contracted rate in ReservationHeaders | Flags RateMismatch if rate differs beyond tolerance |
| E3-S5 | As the system, I need to validate tax on room revenue is correctly calculated | Auto-corrects missing tax if charge code rules are clear; flags otherwise |
| E3-S6 | As the system, I need to write validated room revenue as GuestLedgerEntries | Entry created for each night with amount, tax, folio, source reference |

---

## EPIC 4: Processing Pipeline — Extra Postings
**Goal:** Validate all F&B, laundry, and miscellaneous charges from ExtraPostingDetails.

### Stories
| ID | Story | Acceptance Criteria |
|----|-------|-------------------|
| E4-S1 | As the system, I need to retrieve all ExtraPostingDetails for in-house reservations | Returns all non-voided postings |
| E4-S2 | As the system, I need to classify each posting by RevenueType via ChargeCodes | Each posting has a revenue type; unclassified are flagged |
| E4-S3 | As the system, I need to validate DR/CR sign is correct per charge type | Auto-corrects wrong signs for known types; flags unknown |
| E4-S4 | As the system, I need to validate that voided postings have a matching reversal | Flags UnbalancedVoid if void exists without reversal |
| E4-S5 | As the system, I need to apply admin correction table entries (Admin_ExtraPostingIssues) | Admin corrections are applied before writing to GuestLedger; logged in CorrectionLog |
| E4-S6 | As the system, I need to write validated extra postings as GuestLedgerEntries | Entry per posting with revenue type, amount, source reference |

---

## EPIC 5: Processing Pipeline — Advances, Settlements & Transfers
**Goal:** Handle advance deposits, payments, room transfers, and folio splits correctly.

### Stories
| ID | Story | Acceptance Criteria |
|----|-------|-------------------|
| E5-S1 | As the system, I need to include advance deposits in the running balance | Advance amounts shown as credits against guest balance |
| E5-S2 | As the system, I need to handle room-to-room transfers (charges moved between rooms) | Folio_TransferLog used; no double-counting across old/new room |
| E5-S3 | As the system, I need to handle folio splits (multiple folios per reservation) | All folios for a reservation are aggregated into one balance |
| E5-S4 | As the system, I need to handle settlements (payments against the folio) | Settlements reduce balance; partial settlements tracked |
| E5-S5 | As the system, I need to handle discounts and rebates applied to postings | DR/CR entries for discounts/rebates correctly reduce revenue |

---

## EPIC 6: Balance Engine
**Goal:** Calculate and maintain accurate running balances per reservation per day.

### Stories
| ID | Story | Acceptance Criteria |
|----|-------|-------------------|
| E6-S1 | As the system, I need to calculate opening balance for each day of a stay | Opening = previous day closing balance (0 for first day) |
| E6-S2 | As the system, I need to calculate: Opening + Charges - Payments - Advances = Closing | Formula is correct for all 12 revenue types |
| E6-S3 | As the system, I need to write daily balances to GuestLedgerBalance table | One row per reservation per date |
| E6-S4 | As the system, I need to flag checked-out reservations with non-zero closing balance | Flags CheckoutBalanceNotZero for any checked-out res with balance ≠ 0 |
| E6-S5 | As a manager, I need a list of all reservations with non-zero outstanding balances | GET /api/report/outstanding-balances returns correct results |

---

## EPIC 7: Issue Management & Corrections
**Goal:** Track all flagged issues and auto-corrections with full audit trail.

### Stories
| ID | Story | Acceptance Criteria |
|----|-------|-------------------|
| E7-S1 | As the system, I need to write PostingIssues records for every flagged item | Each flag has: type, reservation, posting reference, description, severity |
| E7-S2 | As the system, I need to write CorrectionLog records for every auto-correction | Each correction has: before value, after value, reason, timestamp |
| E7-S3 | As a manager, I need to view all open issues with filtering by type/date/reservation | GET /api/issues with query params |
| E7-S4 | As a manager, I need to mark an issue as resolved after manual fix | PUT /api/issues/{id}/resolve updates status |
| E7-S5 | As an auditor, I need to see all corrections made to a reservation's ledger | GET /api/corrections?reservationId=X |

---

## EPIC 8: REST API & Reporting
**Goal:** Expose all processed data and reports via REST API.

### Stories
| ID | Story | Acceptance Criteria |
|----|-------|-------------------|
| E8-S1 | As the night audit, I need to trigger processing for all in-house guests | POST /api/processing/run runs pipeline, returns runId |
| E8-S2 | As a user, I need to check processing status | GET /api/processing/status/{runId} returns progress |
| E8-S3 | As front desk, I need to view full ledger for a reservation | GET /api/guest-ledger/{reservationId} returns all entries |
| E8-S4 | As front desk, I need to see current balance for a guest | GET /api/guest-ledger/{reservationId}/balance returns net balance |
| E8-S5 | As accounts, I need revenue by type for a specific date | GET /api/report/revenue/{date} returns breakdown by type |
| E8-S6 | As accounts, I need all outstanding balances | GET /api/report/outstanding-balances |
| E8-S7 | As a developer, I need API key authentication on all endpoints | 401 returned if no valid API key; key configured in appsettings |

---

## EPIC 9: Frontend (UI Dashboard)
**Goal:** Build a web UI so managers and auditors can see processing status, issues, and guest balances visually.

### Stories
| ID | Story | Acceptance Criteria |
|----|-------|-------------------|
| E9-S1 | As a manager, I need a dashboard showing today's processing summary | Count: processed, issues found, corrections made |
| E9-S2 | As a manager, I need a list of all current issues with severity indicators | Red/amber/green by severity; click to drill down |
| E9-S3 | As front desk, I need to search a reservation and see its ledger | Search by room or reservation number; shows balance and entries |
| E9-S4 | As night auditor, I need a "Run Processing" button with live progress | Button triggers POST /api/processing/run; shows progress |
| E9-S5 | As accounts, I need the revenue report by date in a table/chart | Date picker → revenue table by type |
| E9-S6 | As accounts, I need the outstanding balances list with export to Excel | Table with export button |

---

## DELIVERY ORDER (Recommended Sprint Sequence)

```
Sprint 0: EPIC 0 (GL Reconciliation Runner) ← CURRENT — first deliverable
Sprint 1: EPIC 1 (Foundation) + EPIC 2 (Source Data Mapping)
Sprint 2: EPIC 3 (Room Revenue Pipeline)
Sprint 3: EPIC 4 (Extra Postings Pipeline)
Sprint 4: EPIC 5 (Advances, Settlements, Transfers)
Sprint 5: EPIC 6 (Balance Engine)
Sprint 6: EPIC 7 (Issue Management)
Sprint 7: EPIC 8 (REST API & Reporting)
Sprint 8: EPIC 9 (Frontend)
```

---

## STORY POINT ESTIMATES (T-Shirt Sizing)

| Epic | Stories | Estimated Complexity |
|------|---------|---------------------|
| EPIC 1 | 6 stories | Medium |
| EPIC 2 | 7 stories | Medium |
| EPIC 3 | 6 stories | High |
| EPIC 4 | 6 stories | High |
| EPIC 5 | 5 stories | High |
| EPIC 6 | 5 stories | High |
| EPIC 7 | 5 stories | Medium |
| EPIC 8 | 7 stories | Medium |
| EPIC 9 | 6 stories | Medium-High |
