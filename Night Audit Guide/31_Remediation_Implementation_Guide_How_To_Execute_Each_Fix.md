# 31 — Remediation Implementation Guide: How to Execute Each Fix

> Continuation of File 30.
> This file explains HOW to execute each remediation priority — the transition approach,
> the risks, and the sequencing decisions.
> No code. Conceptual implementation guide for Scienter HotelERP FrontOffice.

---

## Before Anything Else: The Caller Inventory

Before touching `Posting_InHouse_T_Save`, you need a complete list of every caller.

From the code read, confirmed callers are:

- `SaveInHousePosting(string posting)` — UI-initiated, raw JSON from browser
- `SaveInHousePosting(Posting posting)` — UI-initiated, Posting object from service layer
- `SaveInHousePOSAPIPosting` — POS system posting to a room
- Possibly: scheduled jobs, housekeeping charges, wake-up call billing, any automation that posts to a room folio

The risk with any change to `Posting_InHouse_T_Save` is that you only know about the callers you can see. If there is a direct SQL exec, an SSRS report that posts, or an integration point you have forgotten about, it will break silently when the SP behaviour changes.

**Action before starting remediation:** Search the entire codebase for `Posting_InHouse_T_Save` and every variation. Count the callers. Understand each one. This inventory is your safety net.

---

## Priority 1: Move Tax Calculation to the Server

### What the transition looks like

The current caller flow is:

1. Caller builds Posting object
2. Caller populates `TaxBreakup` list with calculated taxes
3. Caller serialises to JSON
4. JSON goes to SP
5. SP stores taxes from JSON

The target flow is:

1. Caller builds Posting object
2. Caller does NOT populate `TaxBreakup`
3. Caller serialises to JSON (without tax)
4. JSON goes to SP
5. SP reads `ChargeCodeId`, looks up `TaxProfile`, calculates taxes
6. SP stores the calculated taxes

### The transition problem

You cannot flip this overnight. You have multiple callers that currently calculate and send tax. If you change the SP to recalculate server-side and ignore the incoming `TaxBreakup`, the existing callers still send tax (harmless, just ignored). But if you change the SP to recalculate AND the existing callers still send tax expecting it to be stored, there will be a moment of inconsistency.

### The safest transition approach: the server-side tax flag

Add one column to the input contract (or use an existing parameter): `@UseServerTax BIT`.

When `@UseServerTax = 1`: the SP ignores the incoming TaxBreakup and recalculates.
When `@UseServerTax = 0`: the SP stores what arrives (current behaviour, preserved).

This gives you a migration switch. New callers set `@UseServerTax = 1`. Existing callers default to 0. You convert callers one by one. When all callers are converted, remove the flag and hard-code server-side calculation.

### What has to exist before you flip the switch for any caller

The ChargeCode table must have a `TaxProfileId` column that is populated for every charge code.
The TaxProfile → TaxProfileDetail → TaxType chain must exist and be populated with correct rates.
The SP must have the tax calculation logic (reading TaxProfileDetail by sequence, applying compound logic, rounding correctly to match what the UI currently produces).

If you flip `@UseServerTax = 1` before TaxProfile is populated for a charge code, the SP calculates zero tax. Charges post with no tax. That is worse than the current problem.

### The test condition

For each charge code, run a parallel test: post the same charge via the old path (client-calculated tax) and the new path (server-calculated tax). The tax breakdown amounts must be identical. If they differ, the TaxProfile configuration or the SP calculation logic is wrong. Do not proceed until they match.

### The POS caller is the highest risk

`SaveInHousePOSAPIPosting` comes from an external POS system. That system has its own tax calculation logic. When you move to server-side tax for the POS path, the POS system's tax amounts will differ from what the SP calculates. You need to coordinate with the POS vendor: tell them to stop sending tax amounts. The SP will own tax. Until the POS vendor is ready, the POS path stays on `@UseServerTax = 0`.

---

## Priority 2: Add ChargeCodeCategory to FolioChargers

### What this involves

This was discussed in File 28. The change is:

Add one column `ChargeCodeCategory CHAR(1) NOT NULL DEFAULT 'O'` to the FolioChargers table.

Run the migration SP that backfills values from the existing PostingType, IsRebate, IsComplementary fields.

Update `Posting_InHouse_T_Save` to populate `ChargeCodeCategory` on insert based on what ChargeCode configuration says the category should be — not based on what the caller sends.

### Why the category must come from ChargeCode, not from the caller

If the category is passed in by the caller, the same problem exists — a caller can send the wrong category. The ChargeCode row knows its category. The SP reads it from there. The caller does not need to know.

### The reporting benefit is immediate

Once `ChargeCodeCategory` is on every FolioCharger row, the DayEndSummaryGuestLedger population query can be rewritten. Instead of inferring what a row represents from PostingType or amount sign, the query filters by category. Room revenue is `WHERE ChargeCodeCategory = 'R'`. Tax is `WHERE ChargeCodeCategory = 'T'`. Discounts are `WHERE ChargeCodeCategory = 'K'`. This is one of the highest-value changes in the entire remediation.

### The migration risk

The migration SP should be run on a copy of the database first. After running, check that every FolioCharger row has a non-null, non-empty category. Check that the distribution makes sense — the count of 'R' rows should roughly match the count of room-night charges over the hotel's operating history. Check that no row has a category that contradicts what you know about it (a payment row should be 'P', not 'R').

---

## Priority 3: Fix Discount and Tax Removal — New Rows, Not Field Updates

### Why this is urgent

Every day the current system runs, more discounts and tax removals are stored as field updates on existing rows. Each one is a gap in the audit trail. The longer you wait, the more historical data has this problem.

### What changes in the SP behaviour

**For discounts:**

Currently: `FolioChargers_T_Save_Discount` updates `DiscountAmount` and `DiscountPercentage` on an existing row.

Target: The SP inserts a new FolioCharger row with:
- Category = 'K'
- Amount = negative of the discount (credit)
- PostingDate = current business date (not the original charge date)
- LinkedToFolioChargerId = the original row's ID
- Reason code from the user

The original charge row is never touched.

**For tax removal:**

Currently: `Save_TaxRemoval` sets `IsTaxRemoved = true` on affected rows.

Target: The SP inserts new FolioCharger rows — one per tax line being removed — with:
- Category = 'J' (tax reversal)
- Amount = negative of the original tax amount (credit)
- PostingDate = current business date
- LinkedToFolioChargerId = the original tax row's ID
- Authorisation reference from the tax removal policy

The original tax rows are never touched.

### The historical data problem

For all discounts and tax removals that were stored the old way, the history is permanently incomplete. There is no corrective action for those rows — you cannot retroactively manufacture a credit row for a past discount and call it authoritative, because the date would be wrong.

The practical approach is: accept the old data as-is. Document that all discount/tax removal records before the migration date have limited audit trail. From migration date forward, all new discounts and tax removals follow the new approach.

### What this means for the Guest Ledger movement columns

The DayEndSummaryGuestLedger `TaxRemoval` column is currently unreliable because it depends on detecting flag changes. Once tax removals become new transaction rows with Category = 'J' and a current business date, the `TaxRemoval` column can be populated by summing Category = 'J' rows where PostingDate = the business date of that summary row. Reliable and accurate.

The same logic applies to discounts — the `Discount` movement column in the summary can be populated from Category = 'K' rows.

---

## Priority 4: Fix FX Rate Source

### The specific problem to fix

`GetPrice(postingTypeId, CurrencyType)` calls `PostingTypes_Price_T_Select`. This returns a configured price per posting type per currency. This is not an exchange rate — it is a price point configuration. The hotel manually sets it. When the real exchange rate changes, nobody may update this configuration.

The ExchangeRateMaster table (if it exists) or its equivalent holds the daily bank rate. FC postings should use that rate, not the posting type price configuration.

### What the transition requires

The ExchangeRateMaster table must be populated daily — either manually by the front office manager or via a bank API integration. If it is not populated for today, there is no valid FX rate and the SP should reject the posting rather than use a stale rate.

The client-facing change is: when a user enters a USD charge, the UI shows them the current rate from ExchangeRateMaster (read-only, cannot be overridden). The LKR equivalent is calculated and displayed. The user confirms. The SP recalculates from ExchangeRateMaster — the LKR value the SP stores is always derived from the authoritative daily rate, not from what the UI sent.

### When to do this

This is Priority 4 because it requires external process discipline — someone must update ExchangeRateMaster daily. If the process is not in place, the fix makes things worse (SP rejects postings because no rate exists). So the operational process must be confirmed and tested before the SP change goes live.

---

## Priority 5: Consolidate the Two Void Paths

### What the two paths are

`ExtraPosting_T_Void_ByDocumentNo` — voids by the document number, used from the POS path.
`ExtraPostings_T_Void` — voids by the posting ID, used from the UI path.

If these two SPs have the same internal logic — same validation, same reversal behaviour, same GL reversal queuing — then consolidation is low risk. You write one SP, both callers use it, pass either document number or posting ID as the lookup key.

If they have diverged — different logic for what counts as a valid void, different treatment of closed dates, different what-gets-updated — consolidation requires deciding which behaviour is correct and applying it to both paths. That is the riskier scenario.

### The investigation step first

Before consolidating, read both SPs side by side. List every difference. For each difference, decide: which behaviour is correct? If the POS path allows voiding a posting from a closed date and the UI path does not, one of them is wrong. Decide which policy is correct, then consolidate on that policy.

---

## Priority 6: Make Folio Creation Explicit at Check-In

### What the gap is today

Because folios are created implicitly as a side effect of the first posting, a checked-in guest has no folio until the first charge arrives. If the reservation has company billing, the company link is applied after the folio exists — but there is a window where the folio exists without it.

### What explicit folio creation looks like

At check-in confirmation, the check-in SP creates the FolioHeader row before any posting happens. The folio is created with: linked company (if any), tax exemption status, FC currency (if the guest is an FC guest), rate lock policy, initial zero balance.

When `Posting_InHouse_T_Save` runs, it looks up the existing FolioHeader for this reservation. If no FolioHeader exists, it returns an error — it does not create one. This enforces the policy that postings only go to existing folios.

### The sequencing dependency

This fix must come after tax calculation is server-side, because the folio needs to know the TaxProfile at creation time — specifically tax exemption status. If tax is still client-side when you implement explicit folio creation, the folio's tax exemption flag is set but nobody enforces it server-side. Both changes together make tax exemption reliable.

---

## Priority 7: Rate Refresh After Room Transfer

### The specific failure scenario

Guest moves from Room 101 to Room 202 mid-stay. Room 202 has a different room type and different rate.

`DayEndRoomRateVerify` drives the night audit rate posting. If the rate for this reservation in `DayEndRoomRateVerify` still shows Room 101's rate after the transfer, the night audit posts the wrong amount.

### What the fix looks like

When `Folio_T_RoomToRoomTransfer` completes, it should also update the relevant rate-verification record for the reservation — either by recalculating from the new room type's rate plan, or by flagging the record as "needs rate review" and preventing the night audit from running until a front desk user confirms the rate.

The second approach (flag + verification prompt) is safer for hotels that have complex pricing because the new room type may be in a different rate plan, the rate may be negotiated, or there may be a special instruction. Auto-recalculation assumes a clean mapping from new room type to rate that may not exist.

### The `LineItemRoomToRoomTransfer` gap

When moving individual charges (not the whole folio) to a different room, there is no check on the target folio's state. The minimum safe checks to add are:

- Target room has an active reservation (not checked out)
- Target folio is open (not settled, not locked)
- The business date on the transfer matches the current business date (no posting to a future-dated folio)

These are validation rules, not logic changes. They can be added as guard conditions in the SP before the transfer executes.

---

## How to Sequence the Work in Practice

The remediation above has dependencies:

**Phase 1 (can start now):**
- Caller inventory — read the codebase, find all callers of Posting_InHouse_T_Save
- TaxProfile data — confirm TaxProfile, TaxProfileDetail, TaxType tables are populated correctly for every charge code
- ExchangeRateMaster process — confirm whether the table exists and whether there is a daily update process

**Phase 2 (data readiness complete):**
- Add ChargeCodeCategory to FolioChargers (migration SP, test on copy first)
- Add `@UseServerTax` flag mechanism to SP (backward-compatible, nothing changes for existing callers yet)
- Test server-side tax calculation against client-calculated tax for each charge code — must match

**Phase 3 (test environment validated):**
- Convert UI callers to `@UseServerTax = 1` one by one, testing each
- Fix discount path to insert new credit row instead of updating existing row
- Fix tax removal path to insert new credit row instead of flipping boolean flag

**Phase 4 (core callers converted):**
- Coordinate with POS vendor on server-side tax
- Fix FX rate source (requires ExchangeRateMaster process to be live)
- Consolidate void paths

**Phase 5 (after Phase 4 stable):**
- Implement explicit folio creation at check-in
- Implement rate refresh after room transfer
- Remove `@UseServerTax = 0` fallback — server-side tax becomes unconditional

---

## The One Thing That Must Not Happen

Do not partially implement Priority 1 and leave it half-done.

If `@UseServerTax = 1` is live for the UI path and `@UseServerTax = 0` for the POS path, and nobody remembers to finish the POS path, you will have two different tax calculation paths running indefinitely. Auditors will find postings where the same charge code has different tax amounts on different rows depending on which path created them.

Every partial implementation must have a completion date assigned before it goes live. If you cannot commit to completing a migration, do not start it. Run the old path until you can do the full transition.

---

## What Does Not Need to Change (Repeated From File 30)

These are working and should not be touched as part of this remediation:

- The signed amount model on FolioChargers
- The DRCR column (add as computed column, no data impact)
- Multi-currency fields (Amount, AmountFC, ConvertionRate exist — only the source of ConvertionRate changes)
- Step completion tracking in DayEndStepCompletion
- TransferRefFolioDetailID (extend FK references, do not replace)
- DayEndSummaryGuestLedger table structure (update the population query, not the table)
- Split folio, merge folio, group settlement logic

---

## What Success Looks Like

After all seven priorities are complete:

1. Post any charge — the tax is correct regardless of which caller or path created it
2. Run a Guest Ledger report — every row has a category, every column sums to the right bucket
3. Apply a discount — a new credit row exists with a date, a reason, and a link to the original charge
4. Do a tax removal — a new reversal row exists dated today, the original row is untouched
5. Do a room transfer — the next night audit posts the correct rate for the new room
6. Void a charge — the same void logic runs whether the request came from the UI or the POS
7. Check in a guest — the folio is created with all billing properties set before any charge arrives
8. Post an FC charge — the LKR amount is derived from today's ExchangeRateMaster, not from a configured price point

None of these require a full system rewrite. They are targeted changes to existing SPs and one table addition. The sequence and transition approach above allows you to do them without breaking a live hotel operation.

---

*File: 31_Remediation_Implementation_Guide_How_To_Execute_Each_Fix.md*
*Created: 2026-03-16*
*Project: Scienter Hotel ERP — Current System Remediation*
*Depends on: File 30 (problem identification)*
