# 30 — Current System: What Is Wrong With the Posting Process and How To Fix It

> Based on reading actual source code:
> PostingEntry.cs, FolioEntry.cs, Posting.cs, DayEndEntry.cs
> Real problems found. Honest assessment. Practical remediation path.

---

## What We Read and What It Revealed

The posting entry point is `Posting_InHouse_T_Save` — one stored procedure called for all
in-house postings: room bills, F&B, laundry, spa, rebates, restaurant POS, guest portal.

The calling class is `PostingEntry.SaveInHousePosting` and it sends the entire posting
as a JSON string: `@postingData`. Everything the SP needs comes pre-packaged from the
calling layer. The SP unpacks and saves.

That one design decision — send everything as JSON, trust what arrives — is the root
of most of the problems below.

---

## Problem 1: Tax Calculation Happens on the Client, Not the Server

**What the code shows:**

The `Posting` object has a `TaxBreakup` list. This list is built by the UI or the calling
service before the save call. The JSON that goes into `@postingData` already contains the
calculated tax amounts. The SP receives finished tax numbers and stores them.

**Why this is wrong:**

The server never recalculates taxes. It trusts whatever the client sends.

If the UI has a bug in tax calculation, wrong taxes are stored permanently. If a developer
calls the SP directly — from POS API, from a scheduled job, from any other path — and
gets the tax wrong, it stores silently with no error.

There is also no check against the TaxType table on the server side. The SP does not know
what the correct tax rate should be for this charge code. It just stores what arrives.

The correct design is: the SP should read the TaxProfile linked to the ChargeCode and
calculate taxes itself. The client should never send tax amounts. The client sends the
net charge amount and the charge code. The server calculates tax.

---

## Problem 2: FX Conversion Happens on the Client, Not the Server

**What the code shows:**

The `Posting` object carries `Amount` (LKR), `AmountFC` (foreign currency), and
`ConvertionRate`. All three are set before the save call. The `GetPrice` method fetches
a price for a posting type and currency — this happens in the client layer. The result
is put on the Posting object. Then the whole thing is sent as JSON.

`GetPrice` calls `PostingTypes_Price_T_Select` and returns a `PostingTypeWiseCurrency`.
This appears to return the price in a specific currency. The LKR conversion is then done
somewhere in the UI or service layer.

**Why this is wrong:**

The server never validates the exchange rate. If the UI loaded the exchange rate two hours
ago and the rate changed, the stored ConvertionRate is stale. Nobody checks.

There is no reference to `ExchangeRateMaster` in the posting path. The rate comes from
`PostingTypes_Price_T_Select` which is a posting-type-wise price — meaning the price is
configured per posting type per currency, not sourced from a daily central rate table.

This means FX rates for charges are not driven by the daily bank rate. They are driven by
whatever price is configured against that posting type. If nobody updates the posting type
price when the exchange rate changes, all FC postings use the wrong rate silently.

---

## Problem 3: Multiple Flags Instead of a Single Category

**What the code shows:**

The `Posting` object has `IsRebate`, `IsComplementary`, `IsBillToRoom`, `IsRestaurantBill`.
Each is a separate boolean. Inside `Posting_InHouse_T_Save`, the SP branches on these flags
to decide what kind of posting this is and what to write.

**Why this is wrong:**

A rebate is not a charge with `IsRebate = true`. A rebate is a credit row with its own
category, its own GL account, its own audit identity. When you store `IsRebate` as a flag
on the posting object and branch inside the SP, you get:

- Different execution paths that may not be consistently tested
- A rebate that looks identical to a negative charge in the FolioChargers data
- No way to distinguish "this was a rebate" from "this was a void" from "this was a discount"
  when looking at the stored data later

The `IsComplementary` flag has the same problem. A complementary posting should create
two rows — a full-rate charge and an offset credit — so that revenue is recognised and the
comp is visible as a cost. A flag that changes how the SP behaves instead gives you a
zero-value row or a suppressed revenue row, and comp value is invisible in reports.

The correct design is one category field on every FolioCharger row. The SP does not need
flags. It reads the category and behaves accordingly.

---

## Problem 4: The Same SP Handles Too Many Different Scenarios

**What the code shows:**

`Posting_InHouse_T_Save` is called from:
- `SaveInHousePosting(string posting)` — UI-initiated posting, raw JSON
- `SaveInHousePosting(Posting posting)` — UI-initiated posting, object converted to JSON
- `SaveInHousePOSAPIPosting` — POS system posting to a room, includes `isRestaurantBill` and `RestaurantOrderNo`

The two overloads of `SaveInHousePosting` behave differently. The string version passes
straight to the SP. The object version checks `Configs.GetAppSettingBoolValue("IsApi")`
and adds different parameters depending on whether it is running in API mode.

This means the same method has two different behaviours based on a configuration flag.

**Why this is wrong:**

When the same SP is called with different parameter sets from different callers, the SP
must handle all cases internally. Over time, it accumulates branches for UI calls,
POS calls, restaurant calls, guest portal calls. Each branch has slightly different
validation, slightly different data written, slightly different business rules.

Nobody can confidently say what the SP does for a given input without tracing through
all the branches. Testing one caller does not test the others. A change made for the
POS path can silently break the UI path.

---

## Problem 5: Room Transfer Does Not Reconsider Future Rates

**What the code shows:**

`RoomToRoomTransfer` calls `Folio_T_RoomToRoomTransfer` with a JSON list of reservations
and a target room ID. The default FolioNo is 0, meaning the whole folio transfers.

**Why this is wrong:**

When a guest moves from Room 101 (rate 8,000) to Room 202 (rate 12,000), the transfer
SP moves the folio association. But there is no explicit step that updates the rate for
future nights.

The night audit uses `DayEndRoomRateVerify` to determine what rate to post. If the
verified rate for the reservation still shows the old room's rate because nobody updated
it after the transfer, the night audit posts the wrong rate for the new room.

The transfer process should also trigger a rate review step — either automatically
recalculating from the new room type's rate plan, or surfacing a verification prompt
to the front desk. Currently it does not.

Additionally, when `LineItemRoomToRoomTransfer` is called to move specific charges, there
is no mechanism to confirm that the target room's folio is in an appropriate state to
receive those charges. The SP receives the target room and moves the line items without
checking whether the target folio is open, whether it is the same business date, or
whether the guest in the target room is even in-house.

---

## Problem 6: Two Separate Void Paths

**What the code shows:**

There are two void methods:
- `VoidInHousePosting(POSParameter)` → `ExtraPosting_T_Void_ByDocumentNo`
- `VoidPosting(int extraPostingId)` → `ExtraPostings_T_Void`

One voids by document number. The other voids by posting ID.

**Why this is wrong:**

If these two SPs have different internal logic — different validation, different GL
reversal behaviour, different FolioCharger handling — then a posting voided via the UI
may behave differently from a posting voided via the POS path, even for the same type
of charge.

There should be one void path. The identifier (document number or posting ID) is an
input to that one path. The business logic — validate, reverse, update FolioBalance,
queue GL reversal — should execute identically regardless of which identifier was used
to find the posting.

---

## Problem 7: Amount Is Set by the Caller With No Server Validation

**What the code shows:**

The `Posting` object has an `Amount` field set before the call. The SP receives this amount
and stores it. There is no server-side check that the amount makes sense for the charge
code, the room type, the guest's rate plan, or the currency.

**Why this is wrong:**

A front desk user can post any amount they want to any charge code. There is no upper
limit validation against the charge code's configured max amount. There is no check
that a room revenue charge matches the rate plan for that reservation.

For room charges posted by the night audit, the rate comes from `DayEndRoomRateVerify`
which is pre-verified, so this is handled. But for manual postings, there is nothing
stopping a user from posting Room Revenue of 1 LKR or 1,000,000 LKR with no alert.

---

## Problem 8: Folio Creation Is Not Explicit

**What the code shows:**

`FolioEntry.cs` has no explicit `CreateFolio` method. Folios are created implicitly —
when a posting is saved to a room for the first time, the SP presumably creates a
FolioHeader if one doesn't exist.

**Why this is wrong:**

When folio creation is implicit and hidden inside a posting SP, you lose control over
when and how folios are created. You cannot set the folio's currency, linked company,
rate lock policy, or tax exemption status at creation time because the folio is just
a side effect of the first posting.

If a reservation is checked in with a company that requires City Ledger billing, the
folio should be created at check-in with the company linked and the City Ledger flag set.
If the folio is created implicitly at first posting, those properties have to be set
retroactively — which means there is a window where the folio exists without the correct
billing configuration.

---

## Problem 9: Discount Is Stored on the Charge Row, Not as a Separate Row

**What the code shows:**

`SaveDiscount` calls `FolioChargers_T_Save_Discount` with a JSON list of discounts.
The Posting object itself has no discount field — discounts are applied separately via
`FolioChargers_T_Save_Discount` which appears to update `DiscountAmount` and
`DiscountPercentage` on the existing FolioCharger row.

**Why this is wrong:**

When a discount modifies an existing row rather than creating a new credit row:

The original amount is overwritten or partially hidden. If someone wants to know "what
was the gross room revenue before discounts for March 10", they cannot see it — the
original amount is gone or requires reconstructing from the discount percentage.

The discount has no date. If a discount is applied on March 12 to a charge from March 10,
the March 10 row is updated with no record that the discount happened on March 12.

The GL cannot attribute a discount to a specific date correctly.

A discount should always be a new row — a credit entry with Category='K', linked to
the original charge via ParentChargeId, with its own date. The original charge row
stays unchanged.

---

## Problem 10: Tax Removal Is a Flag, Not a Transaction

**What the code shows:**

`ApplyTaxRemoval` calls `Save_TaxRemoval` with a JSON list of `TaxRemovalPolicies`.
The SP presumably sets `IsTaxRemoved = true` on the affected FolioCharger rows.

**Why this is wrong:**

The same problem as discounts but more serious. A tax removal that works by flipping a
boolean on an existing row:

- Has no date (when was the tax removed?)
- Has no user (who removed the tax?)
- Has no reason code
- Is invisible in the DayEndSummaryGuestLedger movement columns
- Cannot be traced to a GL journal entry on a specific date
- If the date was already closed, modifying that row retroactively changes what was
  reported during that night's audit

The TaxRemoval column in DayEndSummaryGuestLedger should represent tax reversed on the
current business date. If the removal is just a flag on a past row, there is no reliable
way to populate that column correctly for the current date.

---

## The Remediation Path — What to Change and in What Order

### Priority 1 — Fix Tax Calculation (Move to Server)

The most important change. Tax should be calculated inside the SP, not sent from the
client. The Posting object should send: charge amount and charge code ID. Nothing else
for tax. The SP reads the TaxProfile for that charge code and calculates.

This fixes Problems 1 and ensures the TaxBreakup data in the database is always correct
regardless of which caller posts the charge.

### Priority 2 — Add ChargeCodeCategory to FolioChargers

As discussed in File 28. One character column that identifies what every row is.
This replaces the need for IsRebate, IsComplementary, and PostingType flags.
The SP stops branching on flags and starts routing by category.

This fixes Problem 3 and makes all reporting and GL mapping stable.

### Priority 3 — Fix Discount and Tax Removal to Create New Rows

Stop updating existing FolioCharger rows for discounts and tax removals. Both should
insert a new credit row with the correct category, linked to the original via ParentChargeId,
on the current business date.

This fixes Problems 9 and 10 and makes the Guest Ledger movement columns accurate.

### Priority 4 — Fix FX Rate Source

`GetPrice` should not be the source of the exchange rate for FX postings. The rate should
come from a daily ExchangeRateMaster table, validated server-side. The client sends the
FC amount and the currency code. The server looks up today's rate and calculates the LKR
amount. The client cannot override the rate.

This fixes Problem 2.

### Priority 5 — Separate the Void Paths Into One

One void mechanism. One SP. Inputs: the posting identifier (document number or row ID).
Logic: validate, check date is open or apply adjustment on current date, reverse, update
balance, queue GL reversal. Same logic regardless of caller.

This fixes Problem 6.

### Priority 6 — Make Folio Creation Explicit

Create a dedicated `CreateFolio` step that runs at check-in. The folio is created with
all its properties set: linked company, tax exemption status, FC currency, rate lock
policy. Posting SPs only post to existing folios — they never create one implicitly.

This fixes Problem 8 and prevents the billing configuration gap.

### Priority 7 — Rate Refresh After Room Transfer

When a room transfer completes, trigger a rate review. Either auto-calculate from the
new room type's rate plan or surface a verification prompt. The `DayEndRoomRateVerify`
table should be updated to reflect the new room's rate before the next night audit.

This fixes Problem 5.

---

## What Can Stay As-Is

**The DRCR column** — it exists and is used. Keep it.

**The multi-currency fields** — Amount, AmountFC, ConvertionRate exist on FolioChargers.
The structure is correct. Only the source of ConvertionRate needs to change.

**The step completion tracking** — DayEndStepCompletion with idempotency is good design.
Keep it and extend it.

**The TransferRefFolioDetailID** — the transfer link exists. Extend it as discussed in
File 28 rather than replacing it.

**The DayEndSummaryGuestLedger** — the table already has the right columns. The population
query just needs to be updated once ChargeCodeCategory exists on FolioChargers.

**The split folio, merge folio, group settlement logic** — these are complex and working.
Do not touch them as part of this remediation. They can be improved later.

---

## Honest Overall Assessment

The system is not fundamentally broken. The data is largely correct. The balance
calculations work. The DRCR model exists. Multi-currency is built in.

The issues are in how data gets there — tax calculated externally, FX rates from wrong
source, modifications stored as flags on rows rather than as new rows, too much branching
inside one SP.

These are fixable without rewriting. The fixes are targeted additions and policy changes.
The order matters: fix tax calculation first because everything downstream depends on
correct tax data. Then add category column. Then fix discount and tax removal to create
new rows. Everything else follows from those three.

---

*File: 30_Current_System_Posting_Problems_And_Remediation_Path.md*
*Created: 2026-03-16*
*Project: Scienter Hotel ERP — Current System Analysis*
*Based on: PostingEntry.cs, FolioEntry.cs, Posting.cs, DayEndEntry.cs*
