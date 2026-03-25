# DayEnd GL Extra Posting — How It Works & What Can Go Wrong
**Version:** 1.0 | Date: 2026-03-24
**Author:** BA Agent

---

## WHAT IS DayEnd_Gl_ExtraPostingDetails?

It's a **GL snapshot** of all extra postings, created during night audit Step 5.

```
ExtraPostingDetails (live, changes anytime)
        │
        │ Night Audit Step 5
        │ EXEC DayEnd_GL_ExtraPosting_Save @HotelDate, @PropertyId
        ▼
DayEnd_Gl_ExtraPostingDetails (frozen GL copy, append-only)
        │
        │ Night Audit Step 8
        │ EXEC DayEnd_SummaryGuestLedger_M_Save
        ▼
DayEndSummaryGuestLedger (uses GL copy for FnB, ExtraRev, Discount, etc.)
```

**Purpose:** Locks the extra posting data at night audit time so GL reconciliation uses a consistent snapshot, not live data that can change.

---

## HOW THE SP WORKS

**SP:** `DayEnd_GL_ExtraPosting_Save`
**Called:** DayEnd_CompleteDayEnd line 249
**Parameters:** `@HotelDate DATE, @PropertyId INT`

1. Reads from `ExtraPostingDetails` WHERE `ChargeDate = @HotelDate AND PropertyId = @PropertyId`
2. Copies to `DayEnd_Gl_ExtraPostingDetails` with minimal columns (9 cols vs 27 in source)
3. Does NOT validate, recalculate tax, check duplicates, or handle voids

**Missing columns in GL table:** DocumentNo, RoomId, OriginalReservationHeaderId, audit trail fields

---

## WHAT CAN GO WRONG (13 Issues)

### When FO has posting but GL doesn't (FO > GL):

| # | Cause | How it happens |
|---|-------|---------------|
| 1 | **Posting added AFTER night audit** | Staff posts F&B at 11:55 PM, night audit ran at 11:50 PM — GL copy missed it |
| 2 | **SP filter mismatch** | GL SP filters differently than FO (e.g., only certain ChargeCodeIds) |
| 3 | **Night audit failed mid-process** | Step 5 ran partially, some postings not copied |

### When GL has posting but FO doesn't (GL > FO):

| # | Cause | How it happens |
|---|-------|---------------|
| 4 | **Void AFTER night audit** | Posting existed when GL copied, then voided (hard DELETE) next morning — GL still has it |
| 5 | **Transfer after GL copy** | Posting transferred to different reservation — GL has old copy, FO has new location |

### When amounts differ:

| # | Cause | How it happens |
|---|-------|---------------|
| 6 | **Duplicate posting** | Same bill posted twice to FO, GL copied both — FO total = 2x, GL total = 2x (both wrong) |
| 7 | **Amount correction without reversal** | Admin corrected amount in FO but GL has old amount |
| 8 | **FX rate difference** | Posting done in FC, rate changed between posting and night audit |

### Classification issues:

| # | Cause | How it happens |
|---|-------|---------------|
| 9 | **RevenueType NULL** | ChargeCode not classified — GL SP can't categorize, lumps into wrong bucket |
| 10 | **Rebate path mismatch** | Rebate posted as ExtraPosting with IsRebate=1, but GL SP doesn't read IsRebate flag |
| 11 | **Tax not in GL** | GL table doesn't store tax breakdown — tax lost in copy |

### Process issues:

| # | Cause | How it happens |
|---|-------|---------------|
| 12 | **Admin corrections ignored** | Admin_ExtraPostingIssues has fix, but GL SP doesn't read it |
| 13 | **Posting date outside stay** | Charge posted on wrong date, GL copies as-is |

---

## WHAT OUR COMPARISON SHOWS

When we compare `ExtraPostingDetails` (FO) vs `DayEnd_Gl_ExtraPostingDetails` (GL):

**If match = 0 differences:** Night audit Step 5 ran correctly. All postings were captured in GL.

**If mismatch found:** One of the 13 issues above occurred. To investigate:
1. Find which DocumentNo is different
2. Check: was it voided after night audit? (VoidExtraPostingDetails)
3. Check: was it posted after night audit? (CreatedDate > night audit run time)
4. Check: was it transferred? (OriginalReservationHeaderId changed)

---

## COMPARISON MESSAGE UPDATE

Instead of "FO vs GL" which is confusing, the message should say:

**"Checking if Night Audit correctly captured all extra postings to GL reference table"**

- ✅ **Match:** "All extra postings were correctly captured during night audit"
- ❌ **Mismatch:** "X postings differ between live FO and GL snapshot — investigate void/timing/transfer"
