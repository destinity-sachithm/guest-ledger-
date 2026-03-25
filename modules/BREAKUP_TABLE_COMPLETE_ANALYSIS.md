
# FolioWisePostingBreakUp — Complete Operations & Issues
**Version:** 1.0 | Date: 2026-03-25
**Author:** BA Agent

---

## HOW IT'S POPULATED

**SP:** `Reservation_T_FolioWisePostingBreakUp_Save`
**Called from:** `DayEnd_CompleteDayEnd` (Step 4, line 232)
**Pattern:** DELETE existing rows → INSERT fresh calculated rows (no UPDATE)

### Flow:
```
1. Read reservation header (Inhouse OR CheckedOut)
2. Read reservation details (nightly rates)
3. Calculate actual departure (extend if folio charges past departure — POINT A)
4. Read folio charges (FolioDetails + History)
5. Read tax (FoliowiseTaxDetails + History)
6. DELETE existing BreakUp rows for this reservation
7. For each night: calculate room rate + allocations + tax → INSERT
```

---

## ALL OPERATIONS

| Operation | When | What happens |
|-----------|------|-------------|
| **DELETE + INSERT** | Night audit (every night) | Delete today's row (or ALL future if @IsAtDayend=0), recalculate, insert fresh |
| **DELETE + INSERT** | Manual rerun (BreakUp_ByDate) | Same but for specific historical date |
| **No UPDATE** | Never | Table only uses delete-then-insert pattern |
| **No direct INSERT** | Never | Only populated by the SP, not by any other process |

---

## CRITICAL ISSUES (11 total)

### P0 — CRITICAL

| # | Issue | Impact | Fix |
|---|-------|--------|-----|
| 1 | **@IsAtDayend not passed** (defaults to 0) | Entire stay recalculated every night. Future nights deleted. Mid-stay rate changes corrupt old nights. | Add `@IsAtDayend=1` to DayEnd call |
| 2 | **Duplicate reservations in loop** | Same reservation processed twice → DOUBLED revenue | Add deduplication before WHILE loop |

### P1 — HIGH

| # | Issue | Impact |
|---|-------|--------|
| 3 | Duplicate BreakUp rows from Issue 2 | Revenue doubled in DayEndSummaryGuestLedger |
| 4 | GetLatestRoomId no TOP(1) | Wrong room after transfer |
| 5 | GetLatestReservationHeaderId no TOP(1) | Wrong reservation for room |
| 6 | CreateFolioHeader always inserts | Duplicate folio headers |
| 7 | Room transfer missing PropertyId | Wrong room in multi-property |
| 8 | ChargeCodes.RevenueType NULL | Can't classify revenue |

### P2 — MEDIUM

| # | Issue | Impact |
|---|-------|--------|
| 9 | FolioDetails no PK | Duplicate rows possible |
| 10 | Revenue from FolioDetails not BreakUp | Wrong per-night revenue |
| 11 | Early departure extension risk | BreakUp extends past original departure |

---

## WHAT OUR SYSTEM CHECKS

The GL Deep Analysis now shows:
1. **BreakUp by Room Category + Charge Code** — revenue per room type
2. **BreakUp Tax by Tax Type** — Service Charge, VAT, SSCL
3. **Revenue & Tax per Charge Code** — with tax rate % and breakdown
4. **GL Entries by Narration** — from eFinancials
5. **GL vs BreakUp Difference** — highlights if GL doesn't match
6. **Missing Folio Nights** — reservations with nights but no BreakUp

---

## VALIDATION RULES FOR BREAKUP

| Check | What to verify |
|-------|---------------|
| No duplicate rows per (Reservation, Date) | `COUNT(*) = expected charge codes` |
| Amount matches contracted rate | BreakUp.Amount should match RateCode.Rate |
| Tax matches expected rate | BreakUpWiseTax total / BreakUp.Amount ≈ configured tax % |
| All nights have BreakUp | Every reservation night has corresponding BreakUp rows |
| Room Category is correct | After transfer, RoomCategoryId should match new room |
| GL account is correct | AccountCode from PostingTypes should be valid |
