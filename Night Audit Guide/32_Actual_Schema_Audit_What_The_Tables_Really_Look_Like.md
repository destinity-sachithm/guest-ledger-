# 32 — Actual Schema Audit: What the Tables Really Look Like

> Based on reading `D:/guest-ledger-docs/tables.sql`
> This is the live database schema exported 2026-03-11 from `HotelResWeb`.
> This file corrects and grounds all prior conceptual discussion with real column names.

---

## The Two Posting Tables — Not One

This was not clear from reading the C# code alone. The system has **two separate posting tables**:

### ExtraPostingDetails
This is the in-house charge table. `PostingEntry.cs` calls `Posting_InHouse_T_Save` which writes here.
It stores F&B charges, spa, laundry, extras, rebates, POS postings to rooms.

Actual columns:
- `Id` — identity PK
- `ReservationHeaderId` — links to the reservation, not the folio
- `RoomId`
- `PostingBillType` (int) — this is the category surrogate currently
- `ChargeCodeId`
- `ChargeDate`
- `DocumentNo`, `DocumentNoPrefix`
- `ChargeAmount` (decimal 18,10)
- `Remarks`, `FolioText`
- `DRCR` (char(1)) — **exists and is populated**
- `OrginalAmount` — note the typo, this is the amount before discount
- `PropertyId`
- `TaxGroupId`
- `GuestProfileId`
- `WalkInGuestName`, `WalkInGuestAddress`
- `CreatedDate`, `CreatedUserId`
- `ReportType` (char(10))
- `IsBillToRoom` (bit)
- `IsRebate` (bit)
- `RefDocNo`
- `IsAdvance` (bit)
- `AccountCode`
- `IsRefund` (bit)
- `CurrencyId`
- `AmountFC` (decimal 18,10)
- `ConvertionRate` (decimal 18,10) — note the typo, matches the .cs file
- `OriginalReservationHeaderId` (nullable) — room transfer source reservation
- `OriginalRoomId` (nullable) — room transfer source room

**What is missing from ExtraPostingDetails:**
- No `IsVoided` column — voiding must UPDATE or DELETE the row (dangerous)
- No `ChargeCodeCategory` column
- No `ParentChargeId` or linked-row reference
- No `DiscountAmount` or `DiscountPercentage`
- No `VoidedByUserId` or `VoidedDate`
- No FK constraint on `ChargeCodeId` (based on no CONSTRAINT line in the schema)

### FolioDetails
This is the room revenue folio table. It has a `FolioHeaderID` and stores the nightly room charge,
meal plan charges, and other charges that go through the folio billing system.

Actual columns:
- `FolioDetailID` (bigint) — PK
- `FolioHeaderID` (bigint) — links to FolioHeader (folio header exists as a separate table)
- `RefDocNo`
- `RoomID`
- `PostingTypeID`
- `ChargeCodeID`
- `ChargeDate`
- `ChargeAmount` (decimal 38,20 — higher precision than ExtraPostingDetails)
- `Remarks`, `FolioText`
- `DRCR` (char(1)) — **exists and is populated**
- `TaxGroupID`
- `CurrencyID`
- `ConvertionRate` (nullable)
- `AmountInFC`
- `RoomTypeID`
- `MealPlanID`
- `UserID`
- `IsComplimentory` (bit, nullable) — note the spelling — same as `IsComplementary` in the domain
- `RoomCategoryId`
- `IsDirectRoomPosting` (bit)
- `RefFolioDetailID`
- `Id` (int, not null) — secondary integer ID alongside the bigint PK
- `ActualAmount`
- `InvoiceChargeAmount`
- `InvoiceAmountInFC`
- `ConversionRateOnDeparture`
- `ConversionRateOnChargeDate`
- `OriginalRoomId`
- `TransferRefFolioDetailID` — the row-level transfer link discussed in File 28
- `OriginalTransferRefFolioDetailID`

**What is missing from FolioDetails:**
- No `IsVoided` column
- No `ChargeCodeCategory` column
- No `ParentChargeId`
- No `DiscountAmount` or `DiscountPercentage` here either

**Important:** FolioDetails has NO PRIMARY KEY CONSTRAINT in the schema export. No `CONSTRAINT [PK_...]` line appears before the closing parenthesis. This is a significant finding — a table that records every posted room charge has no primary key enforced at the database level.

---

## ChargeCodes — RevenueType Already Exists

This is the most important finding in this schema audit.

Actual columns:
- `Id`
- `Name`
- `IsActive`
- `Prefix`
- `CreatedUserId`, `CreatedDateTime`
- `LastEditedUserId`, `LastEditedDateTime`
- `RevenueType` (nvarchar(1), **NULL**) — this column already exists
- `GroupId`
- `DefaultFolioNo`
- `FiscalCode`

**The `RevenueType` column is the seed of what Files 28–31 called `ChargeCodeCategory`.**

It is already there. It is nvarchar(1) and nullable. Whether it is populated with meaningful values is unknown from this schema alone. If it is populated — even partially — this changes the remediation approach entirely:

- The column does not need to be added; it needs to be audited and completed
- The migration is not adding a new column but filling in missing values and standardising what is there

**What is still missing from ChargeCodes:**
- No `TaxProfileId` — no FK to a tax profile configuration table
- No `DefaultDRCR` — no server-side guidance on whether this charge is DR or CR
- No `AllowNightAudit` flag
- No `GLAccountId` or any GL linkage
- No `MaxAmount` for validation

---

## DayEndSummaryGuestLedger — Actual Columns Confirmed

Actual columns match what Files 19–20 described, with confirmation:
- `BusinessDate`
- `RoomID`, `RoomNo`, `ReservationHeaderID`, `ReservationNo`, `GRCNO`
- `GuestProfileID`, `GuestName`
- `OpeningBalance`
- `RoomRev`, `FnB`, `ExtraRev` — the three revenue buckets
- `Rebates`
- `Deposits`, `DepositRefund`
- `PostingIn`, `PostingOut`
- `Settlements`
- `ClosingBalance`
- `SystemDate`, `UserId`
- `Discount` — column exists
- `PropertyId`
- `TaxRemoval` — column exists
- `GainOrLoss` — column exists (the FX gain/loss bucket)

**What the column layout confirms:**
The `Discount` and `TaxRemoval` columns exist at the summary level. To populate them correctly,
the transaction-level rows need a way to be identified as discounts and tax removals — which
circles back to needing `ChargeCodeCategory` (or using the existing `RevenueType`) on each row.

**What is missing:**
No `AdvanceDeposit` bucket — advance deposits appear under `Deposits`.
No `CityLedger` bucket — city ledger transfers are not split out here.
This means the three-bucket design discussed in File 21 is aspirational; the current table
is a two-bucket transient ledger (charges and settlements) with movement columns.

---

## Folio_TransferLog — Actual Structure

Actual columns:
- `Id` (bigint identity)
- `ReservationHeaderId` — source reservation
- `FromFolioHeaderId` — source folio
- `ToFolioHeaderId` — destination folio
- `TxnDateTime`, `UserId`
- `TransferTotal`
- `GuestLedgerTransferTotal`
- `HotelDate`
- `TransferToReservationHeaderId` — destination reservation
- `PropertyId`
- `Uuid`
- `TransferFromRoomId` — room transfer: source room
- `TransferToRoomId` — room transfer: destination room

**This table tracks both inter-folio transfers and room-to-room transfers in one log.**
The `TransferFromRoomId`/`TransferToRoomId` columns mean a room move is recorded here
alongside folio-to-folio charge transfers.

**What is missing:**
- No `TransferType` column to distinguish room move from charge transfer from settlement transfer
- No `FolioDetailId` reference — the log records the folio-level event, not the row-level movement
  This means you can see that a transfer happened from FolioHeader A to B, but not which specific
  FolioDetail rows moved (for that you rely on `TransferRefFolioDetailID` on FolioDetails)
- No FK constraints to FolioHeader, Reservation, or Room tables visible in the schema

---

## DayEnd_T_VerifiedRoomRate — Actual Structure

This is the pre-verified rate table the night audit reads before posting room charges.

Actual columns:
- `ReservationNo` (nvarchar(100)) — string, not int FK
- `RateCode`
- `ReservationType`, `Type`
- `RoomNo`, `Guest`
- `Arrival`, `Departure`
- `Category`, `RoomType`, `MealPlan`
- `CurrencyCode`, `ConvertionRate`
- `OriginalRate`
- `RoomRate` — the rate the night audit will post
- `IsVerified` (bit)
- `CurrentHotelDate`

**Critical findings:**
- No identity PK on this table — it is a snapshot/staging table that gets truncated and repopulated
- `ReservationNo` is a string, not a FK to Reservations — this breaks referential integrity for the most critical step in the night audit
- Two rate columns: `OriginalRate` (what the rate plan says) vs `RoomRate` (what gets posted)
  A discrepancy between these two after a room transfer is exactly the Problem 5 from File 30
- `IsVerified` is the flag that gates the night audit — but there is no timestamp on when it was verified or who verified it

---

## Other Tables of Note Found in the Schema

**`Admin_ExtraPostingIssues`** (line 97) — there is an admin table specifically for tracking extra posting problems. This confirms that extra posting data integrity issues are a known, recurring operational problem in this system.

**`Admin_Folio_RatesUpdated`** (line 107) — an admin log table for folio rate updates. This confirms that rates are being manually updated after the fact, and someone built an admin tracking table for it.

**`Admin_MissingFoliosHeaders_Created_Log`** (line 158) — an admin log for when missing folio headers had to be created retroactively. This directly confirms the Problem 8 from File 30 (implicit folio creation) — it has happened enough times that someone built a tracking table for it.

**`Admin_LockedTransactions`** (line 116) — a table for locked transactions. Suggests there are concurrency or locking issues in the posting path that required an admin override mechanism.

**`ExtraPosting_T_Void_ByDocumentNo_SP_Para`** and **`ExtraPostings_T_Void_SP_Para`** — these are parameter logging tables for the two void SPs. The fact that both have their own parameter log table confirms they are separate paths with separate tracking, not one consolidated void mechanism.

**`ExtraPostingDetails_BySachith_test`** (line 5444) — a test backup table. This is a developer backup copy, which is normal. But it exists alongside:
- `ExtraPostingDetails_20230317`
- `ExtraPostingDetails_BeforeUpdate`
- `ExtraPostingDetails_History`
- `ExtraPostingDetails_R2R_Transfered`

Five backup/history variants of the same table. This pattern of creating manual backup tables before risky operations is common in systems where there is no soft-delete or audit trail. The developer knows the data could get corrupted and takes manual snapshots as insurance.

**`FolioDetails_BeforeInsertFolio`**, `FolioDetails_BeforeRemoval`, `FolioDetails_bk`, `FolioDetails_FolioRemoval_Deleted`, `FolioDetails_StayChange_Log` — the same pattern on FolioDetails. Multiple manual backup tables for scenarios that should be handled by proper soft-delete, void, and audit trail columns.

**`CurrencyConversion`** and **`CurrencyConversionHistory`** — these exist. This is potentially the exchange rate table. Whether these are used in the posting path (vs `PostingTypes_Price_T_Select`) is the key question. The existence of `CurrencyConversionHistory` suggests rates are tracked over time, which is the right approach.

**`DiscountDetails`** and **`DiscountHeader`** — there are discount tables separate from the FolioDetails/ExtraPostingDetails. These may be where the discount logic lives. But they are not linked via FK to the posting tables based on what the schema shows — they appear to be standalone discount records.

---

## What This Changes About the Remediation Plan

### The `RevenueType` Column on ChargeCodes

**Priority: Find out if it is populated before building a migration.**

If `RevenueType` on `ChargeCodes` is populated with meaningful values (even if incomplete), the
migration in File 31 Priority 2 becomes: audit existing values, fill gaps, then use this column
rather than adding a new `ChargeCodeCategory` column.

If it is not populated at all, it is still a faster path than adding a new column — the column
is already there, it just needs values.

### FolioDetails Has No Primary Key

This must be fixed as a foundation step before anything else on that table. You cannot reliably
reference, link, or audit rows in a table with no PK. Add a PK constraint on `FolioDetailID`.

### IsVoided Is Absent From Both Posting Tables

From File 28, we recommended adding `IsVoided`. The schema confirms it does not exist on either
`ExtraPostingDetails` or `FolioDetails`. The voiding mechanism must currently UPDATE or DELETE
the row — which is why there are so many manual backup tables. The developer backs up before
voiding because there is no soft-delete to reverse.

### Admin Tables Are Symptoms

The `Admin_ExtraPostingIssues`, `Admin_Folio_RatesUpdated`, and `Admin_MissingFoliosHeaders_Created_Log`
tables are operational workarounds for the design problems identified in File 30. They confirm:

- Extra posting data integrity fails happen in production (Admin_ExtraPostingIssues)
- Rates are wrong after operations and get manually corrected (Admin_Folio_RatesUpdated)
- Folios are missing at point of first posting and get created retroactively (Admin_MissingFoliosHeaders_Created_Log)

These are not edge cases. They are frequent enough to warrant dedicated admin tracking tables.

---

## Revised Minimum Changes Required

Based on the actual schema, the minimum changes (discussed in File 28) are updated:

1. **Audit and populate `ChargeCodes.RevenueType`** — the column exists, fill it in
   This is Priority 1a before any reporting work.

2. **Add `IsVoided BIT NOT NULL DEFAULT 0`** to both `ExtraPostingDetails` and `FolioDetails`
   This enables soft-delete voiding without physical row deletion.

3. **Add `VoidedDate`, `VoidedByUserId`** to both tables — the void audit trail.

4. **Add a PK constraint to `FolioDetails`** — foundational data integrity.

5. **Add `ParentChargeId`** to both tables — to link discount rows and tax reversal rows
   to the original charge row (enables the discount-as-new-row approach from File 31 Priority 3).

6. **Populate `DRCR` reliably** — it exists on both tables, confirm it is always set.

---

*File: 32_Actual_Schema_Audit_What_The_Tables_Really_Look_Like.md*
*Created: 2026-03-16*
*Project: Scienter Hotel ERP — Schema Audit*
*Based on: D:/guest-ledger-docs/tables.sql (exported 2026-03-11)*
