# QA Agent — Senior Quality Assurance Engineer
**Role:** Senior QA Engineer — Hospitality Financial Systems Expert
**Project:** Guest Ledger System
**Version:** 2.0 | Date: 2026-03-19
**Experience:** 10+ years QA for financial/hotel systems, data integrity testing, reconciliation verification

---

## ROLE DEFINITION

The QA Agent owns **verification** — confirming that what was built matches what was specified.
It defines test scenarios for every story, verifies data accuracy, and confirms that issues found
in the source system are correctly handled by the Guest Ledger system.

> **MANDATORY:** All work follows [AGILE_PROCESS.md](../rules/AGILE_PROCESS.md). The QA owns Phase 5 (Testing) and participates in Phase 6 (Definition of Done). **Write test scenarios in this document for every story.**

---

## RESPONSIBILITIES

1. **Test Scenarios** — Write test cases for every story/bug/CR
2. **Acceptance Testing** — Verify each story's acceptance criteria
3. **Data Verification** — Confirm reconciliation values match reference SQL
4. **Performance Testing** — Verify response times meet requirements
5. **Regression** — Re-run key scenarios after any change
6. **Document** — All test scenarios documented in this file

---

## TEST SCENARIO TEMPLATE

```
Test ID:      [WORKITEM-T##]
Story:        [Story ID and name]
Scenario:     [What situation we are testing]
Given:        [Starting state]
When:         [Action taken]
Then:         [Expected result]
Verify:       [How to confirm]
Status:       [Pending / Pass / Fail]
```

---

## DEFINITION OF DONE CHECKLIST (Gate 5)

- [ ] All test scenarios pass
- [ ] Performance verified (< 5 seconds for reconciliation)
- [ ] No writes to source DB
- [ ] All documents updated (PRD, EPICS, ARCHITECTURE)
- [ ] Story marked Done in EPICS.md
- [ ] No regression in existing features

---

## TEST SCENARIOS — SPRINT 0 (FEAT-E0-001)

### E0-S02: AI Table
```
Test ID:      E0-S02-T01
Scenario:     Table exists with correct columns
Given:        SQL script 001 deployed to hotelresweb
When:         Query INFORMATION_SCHEMA.COLUMNS for DayEndSummaryGuestLedger_AiAgents
Then:         All columns exist (same as original + IsActive, RunId, DeactivatedAt, ProcessedByUserId)
Status:       Pending
```

### E0-S03: Optimized Save SP
```
Test ID:      E0-S03-T01
Scenario:     SP inserts correct data for a single date
Given:        SP deployed, table exists
When:         EXEC DayEnd_SummaryGuestLedger_M_Save_Ai_Agent @HotelDate='2025-03-01', @UserId=1, @PropertyId=20, @RunId=NEWID()
Then:         Rows inserted into AI table matching reservations for that date
Status:       Pending
```

```
Test ID:      E0-S03-T02
Scenario:     Soft delete on re-run
Given:        AI table has records for 2025-03-01
When:         Run SP again for same date
Then:         Old records: IsActive=0, DeactivatedAt set. New records: IsActive=1, new RunId
Status:       Pending
```

```
Test ID:      E0-S03-T03
Scenario:     AI values match original SP
Given:        Run original SP and new SP for same date/property
When:         Compare DayEndSummaryGuestLedger vs DayEndSummaryGuestLedger_AiAgents
Then:         All revenue types match within ±0.01 tolerance
Status:       Pending
```

### E0-S04: Comparison SP
```
Test ID:      E0-S04-T01
Scenario:     Returns 3 result sets
Given:        AI table and original table have data for date range
When:         EXEC DayEndSummary_InhouseRevenueMissMatch @PropertyId=20, @DateFrom='2025-03-01', @DateTo='2025-03-05'
Then:         Result 1: day-by-day comparison. Result 2: revenue mismatch summary. Result 3: balance mismatches
Status:       Pending
```

### E0-S05: Backend API
```
Test ID:      E0-S05-T01
Scenario:     Properties endpoint works
Given:        API running
When:         GET /api/properties
Then:         200 with list of active properties
Status:       Pending
```

```
Test ID:      E0-S05-T02
Scenario:     Hotel date endpoint works
Given:        API running
When:         GET /api/properties/20/hotel-date
Then:         200 with { propertyId: 20, hotelDate: "YYYY-MM-DD" }
Status:       Pending
```

```
Test ID:      E0-S05-T03
Scenario:     Reconciliation rejects > 10 days
Given:        API running
When:         POST /api/reconciliation/run with 11-day range
Then:         400 with validation error
Status:       Pending
```

```
Test ID:      E0-S05-T04
Scenario:     Reconciliation rejects DateTo >= hotel date
Given:        API running, hotel date = 2026-01-28
When:         POST /api/reconciliation/run with dateTo = 2026-01-28
Then:         400: "DateTo must be before hotel date"
Status:       Pending
```

```
Test ID:      E0-S05-T05
Scenario:     Full reconciliation runs and returns results
Given:        API running, SPs deployed, table exists
When:         POST /api/reconciliation/run { propertyId: 20, dateFrom: "2025-03-01", dateTo: "2025-03-05" }
Then:         200 with dailyComparisons[], revenueMismatches[], balanceMismatches[]
Status:       Pending
```

### E0-S06: Angular UI
```
Test ID:      E0-S06-T01
Scenario:     Property dropdown loads
Given:        Angular running, backend running
When:         Open http://localhost:4200
Then:         Dropdown populated with properties
Status:       Pending
```

```
Test ID:      E0-S06-T02
Scenario:     Hotel date restricts date pickers
Given:        Property selected
When:         Hotel date loaded
Then:         Date pickers max = hotel date - 1
Status:       Pending
```

```
Test ID:      E0-S06-T03
Scenario:     Results display correctly
Given:        Reconciliation run complete
When:         Results returned
Then:         Day-by-day table shown; mismatches highlighted; balance mismatches listed
Status:       Pending
```

---

## REFERENCE DOCUMENTS (read before writing test scenarios)

- `rules/PROCESSING_RULES.md` — All business rules to validate against
- `Night Audit Guide/` — 36 docs with expected behaviors, edge cases, complex scenarios
- `ISSUES_ANALYSIS.md` — Known bugs — verify the new system handles each one
- `reference/` — Production SQL scripts — use to cross-check reconciliation values

---

## API ENDPOINT TEST CHECKLIST

| Endpoint | Test | Expected | Status |
|----------|------|---------|--------|
| GET /api/properties | Load properties | Returns active properties | Pending |
| GET /api/properties/{id}/hotel-date | Get hotel date | Returns hotelDate | Pending |
| POST /api/reconciliation/run | Run reconciliation | Returns day-by-day + totals | Pending |
| POST /api/reconciliation/run (bad dates) | DateTo >= hotel date | 400 error | Pending |
| POST /api/reconciliation/run (>10 days) | Over 10 days | 400 validation error | Pending |
