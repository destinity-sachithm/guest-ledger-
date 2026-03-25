# Guest Ledger — Processing Rules
**Version:** 1.0
**Date:** 2026-03-17
**Author:** Architecture Agent + BA Agent

---

## HOW TO READ THIS DOCUMENT

Each rule has:
- **Rule ID** — used in code, logs, and issue records
- **Applies To** — which revenue type / process
- **Condition** — when the rule fires
- **Action** — AUTO-CORRECT (system fixes it) or FLAG (human must review)
- **Issue Type** — the string written to GL_IssueLog.IssueType

---

## RULE SET 1 — ROOM REVENUE

### RULE-RR-001
**Name:** Room Revenue Must Come From BreakUp Table
**Applies To:** Room Revenue
**Condition:** FolioWisePostingBreakUp has no row for a reservation on a given night
**Action:** FLAG
**Issue Type:** `MissingBreakupRow`
**Severity:** HIGH
**Description:** For every in-house night, there must be a FolioWisePostingBreakUp row.
If missing, room revenue for that night was never calculated.
**What to check:** Was night audit run that night? Was reservation checked in?

---

### RULE-RR-002
**Name:** No Duplicate BreakUp Rows for Same Night
**Applies To:** Room Revenue
**Condition:** More than one FolioWisePostingBreakUp row exists for same (ReservationHeaderId, FolioHeaderId, PostingDate)
**Action:** AUTO-CORRECT
**Correction Type:** `DuplicateBreakupRemoved`
**Confidence:** HIGH
**Description:** Duplicate rows cause doubled room revenue.
System keeps the row with the highest ID (most recent insert) and marks others as duplicates.
Logs each removed row in GL_Corrections.

---

### RULE-RR-003
**Name:** Room Rate Must Match Contracted Rate
**Applies To:** Room Revenue
**Condition:** BreakUp row RoomRate ≠ ReservationHeaders contracted rate (beyond tolerance of ±0.01)
**Action:** FLAG
**Issue Type:** `RateMismatch`
**Severity:** HIGH
**Description:** The posted room rate does not match what was agreed at booking.
Could be rate change, room change, or data entry error.
**What to check:** Was there a rate change? Room upgrade/downgrade? Manual override?

---

### RULE-RR-004
**Name:** Tax Must Be Applied on Room Revenue
**Applies To:** Room Revenue / Tax
**Condition:** Room revenue row exists but corresponding tax charge code row is missing or zero
**Action:** AUTO-CORRECT (if tax rate is defined on charge code) / FLAG (if tax rate unknown)
**Correction Type:** `TaxCalculatedAndAdded`
**Issue Type:** `MissingTax`
**Confidence:** HIGH when charge code has tax %, MEDIUM when not
**Description:** Every room revenue posting must have the correct tax applied.

---

### RULE-RR-005
**Name:** Room Revenue Must Have Valid Charge Code
**Applies To:** Room Revenue
**Condition:** BreakUp row has a ChargeCodeId that does not exist in ChargeCodes table
OR ChargeCode.RevenueType is NULL
**Action:** FLAG
**Issue Type:** `UnclassifiedChargeCode`
**Severity:** MEDIUM
**Description:** Cannot classify revenue without a valid charge code.

---

### RULE-RR-006
**Name:** Room Change — Revenue Must Follow New Room
**Applies To:** Room Revenue / Room Change
**Condition:** Reservation has a room change (record in Folio_TransferLog) and BreakUp row
PostingDate is after room change date but still has old RoomId
**Action:** AUTO-CORRECT
**Correction Type:** `RoomChangeReallocation`
**Confidence:** HIGH
**Description:** After room change, all revenue must be attributed to new room.
Use GetLatestRoomIdByReservationHeaderId to resolve.

---

## RULE SET 2 — EXTRA POSTINGS (F&B, Laundry, Misc)

### RULE-EP-001
**Name:** Extra Posting Must Have Valid Charge Code
**Applies To:** Extra Postings
**Condition:** ExtraPostingDetails.ChargeCodeId not in ChargeCodes OR RevenueType NULL
**Action:** FLAG
**Issue Type:** `UnclassifiedChargeCode`
**Severity:** MEDIUM

---

### RULE-EP-002
**Name:** DR/CR Sign Must Match Charge Code Type
**Applies To:** Extra Postings
**Condition:** DRCR field value does not match expected direction for that charge code type
(e.g., a charge posted as CR instead of DR)
**Action:** AUTO-CORRECT
**Correction Type:** `DrCrSignFlipped`
**Confidence:** HIGH for known charge types
**Description:** Wrong sign means revenue appears as a negative or a credit appears as a charge.

---

### RULE-EP-003
**Name:** Voided Posting Must Have Matching Reversal
**Applies To:** Extra Postings / Voids
**Condition:** A posting is marked voided (IsVoided=1 or row deleted) but no matching
reversal entry exists for the same amount on the same or subsequent date
**Action:** FLAG
**Issue Type:** `UnbalancedVoid`
**Severity:** HIGH
**Description:** A void without a reversal leaves the ledger unbalanced.

---

### RULE-EP-004
**Name:** Admin Correction Must Be Applied
**Applies To:** Extra Postings
**Condition:** Admin_ExtraPostingIssues has a record for this ExtraPostingDetailsId
**Action:** AUTO-CORRECT (apply the admin correction)
**Correction Type:** `AdminCorrectionApplied`
**Confidence:** HIGH (admin already decided the fix)
**Description:** Admin corrections are pre-approved fixes. Apply them and log them.

---

### RULE-EP-005
**Name:** Extra Posting Date Must Be Within Stay
**Applies To:** Extra Postings
**Condition:** ExtraPostingDetails.PostingDate is outside the reservation CheckIn–CheckOut range
**Action:** FLAG
**Issue Type:** `PostingDateOutOfStay`
**Severity:** MEDIUM
**Description:** A posting outside the stay dates may be on wrong reservation.

---

## RULE SET 3 — ADVANCES & DEPOSITS

### RULE-AD-001
**Name:** Advance Must Be Linked to Active Reservation
**Applies To:** Advances
**Condition:** AdvanceRequestHeaders.ReservationHeaderId has no active reservation
**Action:** FLAG
**Issue Type:** `AdvanceOrphanedFromReservation`
**Severity:** HIGH

---

### RULE-AD-002
**Name:** Advance Must Reduce Guest Balance
**Applies To:** Advances / Balance
**Condition:** Advance amount is not reflected as a credit in the running balance
**Action:** AUTO-CORRECT
**Correction Type:** `AdvanceAppliedToBalance`
**Confidence:** HIGH

---

### RULE-AD-003
**Name:** Advance Refund Must Not Exceed Amount Paid
**Applies To:** Advances / Refunds
**Condition:** SUM(refunded amounts) > AdvanceRequestDetails.PaidAmount
**Action:** FLAG
**Issue Type:** `AdvanceRefundExceedsPaid`
**Severity:** HIGH
**Description:** The total refunded amount exceeds what the guest originally paid.
This creates a fraudulent credit balance. Must be reviewed and reversed manually.
**What to check:** Were multiple refund SPs called for the same advance? Was a manual
correction done without validation?

---

### RULE-AD-004
**Name:** Advance Currency Must Match Folio Currency
**Applies To:** Advances / Currency
**Condition:** AdvanceRequestHeaders.CurrencyCode ≠ resolved currency of the folio
AND no conversion applied in FolioWisePostingBreakUp
**Action:** FLAG
**Issue Type:** `AdvanceCurrencyMismatch`
**Severity:** HIGH
**Description:** Advance was collected in one currency (e.g., LKR) but folio is billed
in another (e.g., USD). Without conversion this results in a deeply wrong balance.
**What to check:** Was the rate code changed after advance was collected? Was the guest
profile currency different from the property base currency?

---

### RULE-AD-005
**Name:** Excess Advance Must Be Flagged
**Applies To:** Advances / Balance
**Condition:** Total advance applied > total folio charges for reservation
**Action:** FLAG
**Issue Type:** `AdvanceExcessDetected`
**Severity:** MEDIUM
**Description:** Guest paid more in advance than their total charges. Excess must be
handled: refunded, carried over, or transferred to city ledger.

---

### RULE-AD-006
**Name:** Advance Must Not Be Double-Applied
**Applies To:** Advances
**Condition:** Same AdvanceDocNo appears more than once in FolioDetails (DRCR='C')
for the same folio
**Action:** AUTO-CORRECT (keep one, remove duplicate credit line)
**Correction Type:** `AdvanceDuplicateApplicationRemoved`
**Confidence:** HIGH
**Description:** Double application of an advance doubles the guest credit, creating
an understated balance.

---

### RULE-AD-007
**Name:** Advance FX Rate Must Be Recorded at Application
**Applies To:** Advances / Currency
**Condition:** Advance is in foreign currency AND FolioWisePostingBreakUp has no
ExchangeRateAtApplication value (or column is NULL)
**Action:** FLAG
**Issue Type:** `AdvanceFXRateNotRecorded`
**Severity:** MEDIUM
**Description:** Without the FX rate at application time, the advance cannot be
reconciled to its LKR equivalent. FX gain/loss cannot be calculated.

---

## RULE SET 4 — SETTLEMENTS & PAYMENTS

### RULE-ST-001
**Name:** Settlement Must Have Matching Folio Balance
**Applies To:** Settlements
**Condition:** Settlement amount > outstanding folio balance at time of settlement
**Action:** FLAG
**Issue Type:** `OverSettlement`
**Severity:** HIGH

---

### RULE-ST-002
**Name:** Partial Settlement Must Not Zero Balance Prematurely
**Applies To:** Settlements
**Condition:** Partial payment applied, remaining balance > 0 but reservation is checked out
**Action:** FLAG
**Issue Type:** `CheckoutWithOpenBalance`
**Severity:** CRITICAL

---

## RULE SET 5 — CHECKOUT BALANCE

### RULE-CO-001
**Name:** Guest Balance Must Be Zero at Checkout
**Applies To:** All / Checkout
**Condition:** Reservation status = Checked Out AND GL_Balance.ClosingBalance ≠ 0
**Action:** FLAG
**Issue Type:** `CheckoutBalanceNotZero`
**Severity:** CRITICAL
**Description:** This is the most important rule. Every checked-out guest must have a zero balance.

---

### RULE-CO-002
**Name:** In-House Balance Must Be Tracked Daily
**Applies To:** All / In-House
**Condition:** In-house reservation has no GL_Balance row for any night of stay
**Action:** AUTO-CORRECT (calculate and create missing balance row)
**Correction Type:** `MissingBalanceRowCreated`
**Confidence:** HIGH

---

## RULE SET 6 — FOLIO / TRANSFER

### RULE-FT-001
**Name:** Room Transfer Must Have Folio_TransferLog Entry
**Applies To:** Room Transfer
**Condition:** Room changed (detected from ReservationHeaders history) but no Folio_TransferLog entry
**Action:** FLAG
**Issue Type:** `TransferLogMissing`
**Severity:** MEDIUM

---

### RULE-FT-002
**Name:** Folio Split Must Not Leave Charges Unattributed
**Applies To:** Folio Split
**Condition:** FolioHeader has split folios but sum of split amounts ≠ original folio total
**Action:** FLAG
**Issue Type:** `FolioSplitAmountMismatch`
**Severity:** HIGH

---

## RULE SET 7 — DISCOUNTS

### RULE-DC-001
**Name:** Discount Must Have Authorization
**Applies To:** Discounts
**Condition:** FolioDetails discount line exists but no linked authorization record (no ManagerId, no AuthCode)
**Action:** FLAG
**Issue Type:** `DiscountUnauthorized`
**Severity:** HIGH
**Description:** Discounts without authorization could indicate unauthorized rate reduction.
**What to check:** Was a manager override recorded? Is there an auth code in the remarks?

---

### RULE-DC-002
**Name:** Discount Must Reference an Original Charge
**Applies To:** Discounts
**Condition:** Discount line (DRCR='C') has no corresponding original charge (DRCR='D') with same ChargeCodeId on same folio
**Action:** FLAG
**Issue Type:** `DiscountWithNoOriginalCharge`
**Severity:** HIGH
**Description:** A discount with no original charge is a phantom credit entry.

---

### RULE-DC-003
**Name:** Discount Must Not Exceed Original Charge
**Applies To:** Discounts
**Condition:** SUM(discount credits for ChargeCode) > SUM(original debits for ChargeCode) on folio
**Action:** FLAG
**Issue Type:** `DiscountExceedsCharge`
**Severity:** HIGH
**Description:** Discounting more than the original charge creates a credit balance for that line item.

---

## RULE SET 8 — REBATES

### RULE-RB-001
**Name:** Rebate Must Have a Reason Code
**Applies To:** Rebates
**Condition:** Rebate line in FolioDetails has no ReasonCodeId or Remarks populated
**Action:** FLAG
**Issue Type:** `RebateWithNoReason`
**Severity:** MEDIUM
**Description:** Rebates without reason codes cannot be audited or categorized.

---

### RULE-RB-002
**Name:** Rebate Must Reference an Original Posting
**Applies To:** Rebates
**Condition:** Rebate charge code line has no matching original charge in ExtraPostingDetails or FolioDetails
**Action:** FLAG
**Issue Type:** `RebateWithNoOriginalPosting`
**Severity:** HIGH
**Description:** A rebate that does not offset an existing charge is an unexplained credit.

---

### RULE-RB-003
**Name:** Rebate Must Not Exceed Original Posting
**Applies To:** Rebates
**Condition:** Rebate amount > original posting amount it references
**Action:** FLAG
**Issue Type:** `RebateExceedsOriginalPosting`
**Severity:** HIGH

---

## RULE SET 9 — REFUNDS

### RULE-RF-001
**Name:** Refund Must Reference an Original Charge
**Applies To:** Refunds
**Condition:** Refund entry in FolioDetails has no RefDocNo linking to original charge
**Action:** FLAG
**Issue Type:** `RefundWithNoOriginalCharge`
**Severity:** HIGH
**Description:** Refunds must trace back to a specific charge. Untraceable refunds indicate data quality issues.

---

### RULE-RF-002
**Name:** Refund Must Not Exceed Original Charge
**Applies To:** Refunds
**Condition:** Refund amount > original charge amount from RefDocNo
**Action:** FLAG
**Issue Type:** `RefundExceedsOriginalCharge`
**Severity:** HIGH
**Description:** Refunding more than was charged creates an unexplained credit on the folio.

---

### RULE-RF-003
**Name:** Refund Must Be Authorized
**Applies To:** Refunds
**Condition:** Refund posting has no UserId or authorization record
**Action:** FLAG
**Issue Type:** `RefundUnauthorized`
**Severity:** HIGH

---

## RULE SET 10 — TAX REMOVALS

### RULE-TR-001
**Name:** Tax Removal Must Have Exemption Record
**Applies To:** Tax Removals
**Condition:** Tax removal entry exists in FolioDetails but no linked tax exemption certificate or guest profile flag
**Action:** FLAG
**Issue Type:** `TaxRemovalWithNoExemption`
**Severity:** HIGH
**Description:** Tax can only be removed for diplomatic guests, embassies, or tax-exempt organizations.
A tax removal without a valid exemption record is incorrect.

---

### RULE-TR-002
**Name:** Tax Removal Must Not Exceed Tax Originally Posted
**Applies To:** Tax Removals
**Condition:** Tax removal amount > tax amount originally posted for that posting date
**Action:** FLAG
**Issue Type:** `TaxRemovalExceedsTaxPosted`
**Severity:** HIGH
**Description:** Removing more tax than was posted creates an unexplained credit.

---

### RULE-TR-003
**Name:** Tax Removal Must Be Linked to the Correct Charge
**Applies To:** Tax Removals
**Condition:** Tax removal ChargeCodeId does not match any tax charge code applied on that PostingDate for that folio
**Action:** FLAG
**Issue Type:** `TaxRemovalChargeCodeMismatch`
**Severity:** MEDIUM

---

## RULE SET 11 — GROUP SETTLEMENTS

### RULE-GS-001
**Name:** Group Settlement Must Match Sum of All Folios
**Applies To:** Group Settlements
**Condition:** Group settlement amount ≠ SUM of all individual folio outstanding balances in the group
**Action:** FLAG
**Issue Type:** `GroupSettlementAmountMismatch`
**Severity:** CRITICAL
**Description:** A group settlement that doesn't match the total of all sub-folios leaves balances open or creates over-payment.

---

### RULE-GS-002
**Name:** All Folios in Group Must Be Settled Together
**Applies To:** Group Settlements
**Condition:** Group settlement recorded but one or more folios in the group have non-zero balance after settlement
**Action:** FLAG
**Issue Type:** `GroupFolioNotFullySettled`
**Severity:** HIGH
**Description:** Group checkout requires all folios settled. Any unsettled folio is an outstanding balance.

---

### RULE-GS-003
**Name:** Group Settlement Must Have Master Folio Reference
**Applies To:** Group Settlements
**Condition:** Group settlement line in FolioDetails has no MasterFolioId or GroupId reference
**Action:** FLAG
**Issue Type:** `GroupSettlementNoMasterFolio`
**Severity:** MEDIUM

---

## RULE SET 7 — PACKAGE BREAKUP

### RULE-PK-001
**Name:** Package Rate Must Have Component Breakup
**Applies To:** Package Rates / Room Revenue
**Condition:** Rate plan includes a package (e.g., MAP, AP) but FolioWisePostingBreakUp
only has a room charge with no F&B component
**Action:** FLAG
**Issue Type:** `MissingPackageBreakup`
**Severity:** MEDIUM
**Description:** Package revenue must be split between Room and F&B, not all posted as Room.

---

## PROCESSING PIPELINE — STEP BY STEP

For each processing run (date range):

```
STEP 1: Load all in-house reservations for the date range
        → ReservationHeaders WHERE CheckIn <= DateTo AND CheckOut >= DateFrom
        → AND ReservationStatus IN ('InHouse', 'CheckedOut')

STEP 2: For each reservation, for each night in stay:
        a. Load FolioWisePostingBreakUp rows
        b. Apply RULE-RR-001 (missing breakup)
        c. Apply RULE-RR-002 (duplicate breakup) → AUTO-CORRECT if found
        d. Apply RULE-RR-003 (rate mismatch) → FLAG if found
        e. Apply RULE-RR-004 (missing tax) → AUTO-CORRECT or FLAG
        f. Apply RULE-RR-005 (invalid charge code) → FLAG if found
        g. Apply RULE-RR-006 (room change reallocation) → AUTO-CORRECT if found

STEP 3: For each reservation, load ExtraPostingDetails:
        a. Apply RULE-EP-001 (unclassified charge code) → FLAG
        b. Apply RULE-EP-002 (wrong DR/CR sign) → AUTO-CORRECT
        c. Apply RULE-EP-003 (unbalanced void) → FLAG
        d. Apply RULE-EP-004 (admin corrections) → AUTO-CORRECT
        e. Apply RULE-EP-005 (posting date out of stay) → FLAG

STEP 4: Load advances:
        a. Apply RULE-AD-001 (orphaned advance) → FLAG
        b. Apply RULE-AD-002 (advance not in balance) → AUTO-CORRECT
        c. Apply RULE-AD-003 (refund > paid amount) → FLAG
        d. Apply RULE-AD-004 (advance currency ≠ folio currency) → FLAG
        e. Apply RULE-AD-005 (advance > total charges) → FLAG
        f. Apply RULE-AD-006 (double application) → AUTO-CORRECT
        g. Apply RULE-AD-007 (FC advance, no FX rate recorded) → FLAG

STEP 5: Load settlements:
        a. Apply RULE-ST-001 (over-settlement) → FLAG
        b. Apply RULE-ST-002 (checkout with balance) → FLAG

STEP 5b: Load discounts:
        a. Apply RULE-DC-001 (unauthorized discount) → FLAG
        b. Apply RULE-DC-002 (no original charge) → FLAG
        c. Apply RULE-DC-003 (exceeds original charge) → FLAG

STEP 5c: Load rebates:
        a. Apply RULE-RB-001 (no reason code) → FLAG
        b. Apply RULE-RB-002 (no original posting) → FLAG
        c. Apply RULE-RB-003 (exceeds original) → FLAG

STEP 5d: Load refunds:
        a. Apply RULE-RF-001 (no original charge reference) → FLAG
        b. Apply RULE-RF-002 (exceeds original charge) → FLAG
        c. Apply RULE-RF-003 (unauthorized) → FLAG

STEP 5e: Load tax removals:
        a. Apply RULE-TR-001 (no exemption record) → FLAG
        b. Apply RULE-TR-002 (exceeds tax posted) → FLAG
        c. Apply RULE-TR-003 (charge code mismatch) → FLAG

STEP 5f: Load group settlements (if applicable):
        a. Apply RULE-GS-001 (amount mismatch) → FLAG
        b. Apply RULE-GS-002 (folio not settled) → FLAG
        c. Apply RULE-GS-003 (no master folio) → FLAG

STEP 6: Calculate running balance per day:
        Apply RULE-CO-001, RULE-CO-002

STEP 7: Write to GuestLedger DB:
        INSERT/UPDATE GL_Entries
        INSERT/UPDATE GL_Balance
        INSERT GL_IssueLog (for each FLAG)
        INSERT GL_Corrections (for each AUTO-CORRECT)
        UPDATE GL_ProcessingLog (reservation done)

STEP 8: Mark processing run complete:
        UPDATE GL_ProcessingRun SET Status='Completed'
```

---

## RULE REFERENCE TABLE

| Rule ID | Area | Action | Severity |
|---------|------|--------|----------|
| RULE-RR-001 | Room Revenue | FLAG | HIGH |
| RULE-RR-002 | Room Revenue | AUTO-CORRECT | — |
| RULE-RR-003 | Room Revenue | FLAG | HIGH |
| RULE-RR-004 | Tax | AUTO-CORRECT / FLAG | HIGH |
| RULE-RR-005 | Charge Code | FLAG | MEDIUM |
| RULE-RR-006 | Room Change | AUTO-CORRECT | — |
| RULE-EP-001 | Extra Posting | FLAG | MEDIUM |
| RULE-EP-002 | Extra Posting | AUTO-CORRECT | — |
| RULE-EP-003 | Void | FLAG | HIGH |
| RULE-EP-004 | Admin Fix | AUTO-CORRECT | — |
| RULE-EP-005 | Extra Posting | FLAG | MEDIUM |
| RULE-AD-001 | Advance | FLAG | HIGH |
| RULE-AD-002 | Advance | AUTO-CORRECT | — |
| RULE-AD-003 | Advance Refund | FLAG | HIGH |
| RULE-AD-004 | Advance Currency | FLAG | HIGH |
| RULE-AD-005 | Advance Excess | FLAG | MEDIUM |
| RULE-AD-006 | Advance Duplicate | AUTO-CORRECT | — |
| RULE-AD-007 | Advance FX Rate | FLAG | MEDIUM |
| RULE-ST-001 | Settlement | FLAG | HIGH |
| RULE-ST-002 | Settlement | FLAG | CRITICAL |
| RULE-CO-001 | Checkout | FLAG | CRITICAL |
| RULE-CO-002 | Balance | AUTO-CORRECT | — |
| RULE-FT-001 | Transfer | FLAG | MEDIUM |
| RULE-FT-002 | Folio Split | FLAG | HIGH |
| RULE-DC-001 | Discount | FLAG | HIGH |
| RULE-DC-002 | Discount | FLAG | HIGH |
| RULE-DC-003 | Discount | FLAG | HIGH |
| RULE-RB-001 | Rebate | FLAG | MEDIUM |
| RULE-RB-002 | Rebate | FLAG | HIGH |
| RULE-RB-003 | Rebate | FLAG | HIGH |
| RULE-RF-001 | Refund | FLAG | HIGH |
| RULE-RF-002 | Refund | FLAG | HIGH |
| RULE-RF-003 | Refund | FLAG | HIGH |
| RULE-TR-001 | Tax Removal | FLAG | HIGH |
| RULE-TR-002 | Tax Removal | FLAG | HIGH |
| RULE-TR-003 | Tax Removal | FLAG | MEDIUM |
| RULE-GS-001 | Group Settlement | FLAG | CRITICAL |
| RULE-GS-002 | Group Settlement | FLAG | HIGH |
| RULE-GS-003 | Group Settlement | FLAG | MEDIUM |
| RULE-PK-001 | Package | FLAG | MEDIUM |
