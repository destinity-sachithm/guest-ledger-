# Revenue Types Overview
## All Transaction Categories in the Front Office System

Every amount that flows through the guest ledger belongs to one of these categories.
Each has its own posting path, DB table, and GL account mapping.

---

## 1. Room Revenue

**What it is:** Nightly room charge posted automatically during night audit.

**How it posts:**
- Posted by `DayEnd_CompleteDayEnd` stored procedure
- Applied to every in-house reservation for that hotel date
- Based on the rate code attached to the reservation (verified in `DayEndRoomRateVerify` table)
- Written to `FolioChargers` as a debit entry with ChargeCode = Room Rate code

**DR/CR:** DEBIT Guest Folio | CREDIT Room Revenue GL Account

---

## 2. Extra Postings (Food & Beverage, Laundry, Misc)

**What it is:** Charges posted manually or from POS (restaurant/bar/laundry) during the day.

**How it posts:**
- Manually: Staff enters via `PostingController.SaveInHouse()` → SP `Posting_InHouse_T_Save`
- From POS: POS system calls `PostingController` API endpoint → same SP
- Header record saved to `ExtraPostings` table
- Line items saved to `ExtraPostingDetails` table
- Amount reflected in guest's `FolioChargers`

**Types include:**
- Restaurant bills
- Laundry charges (`LaundryWisePosting` table)
- Telephone / minibar / spa
- Any miscellaneous charge by charge code

**DR/CR:** DEBIT Guest Folio | CREDIT F&B / Laundry / Misc Revenue GL Account

---

## 3. Advance Payments

**What it is:** Payment collected before check-in or at check-in as a deposit.

**How it posts:**
- Managed via `AdvancedPaymentController`
- Stored in `AdvanceRequestHeaders` and `AdvanceRequestDetails` tables
- Linked to the reservation by `ReservationNo`
- At settlement, advance is applied against the folio balance

**DR/CR:** DEBIT Cash/Bank GL Account | CREDIT Advance Liability GL Account
*(At checkout: DEBIT Advance Liability | CREDIT Guest Revenue — to clear the advance)*

---

## 4. Settlements (Bill Payments)

**What it is:** Payment collected when the guest checks out or pays a bill.

**How it posts:**
- `FolioEntry.SaveBill()` → SP `Save_Folio`
- Payment types (Cash, Card, City Ledger, etc.) stored in `BillPaymentView`
- Settled folio record written to `SettledFolios` table
- For extra posting settlements: `ExtraPostingSettlements` table

**Payment modes:** Cash, Credit Card, Company Account (City Ledger), Bank Transfer, Voucher

**DR/CR:** DEBIT Cash / Card / City Ledger | CREDIT Guest Folio (clears the balance)

---

## 5. Discounts

**What it is:** A reduction applied to a specific line item on the folio.

**How it posts:**
- Item-level: `FolioEntry.SaveDiscount()` → SP `FolioChargers_T_Save_Discount`
- Folio-level total discount: `FolioEntry.FolioDiscount()` → SP `FolioDiscount_T_Update`
- The discount amount is stored against the `FolioDetail` record
- To remove: `FolioChargers_T_Cancel_Discount`

**DR/CR:** DEBIT Discount Expense GL Account | CREDIT Guest Folio (reduces balance)

---

## 6. Rebates

**What it is:** A credit posted back to the guest folio to correct an overcharge or as a goodwill gesture.

**How it posts:**
- `PostingController.RebatePosting()` → same SP as normal posting but with DRCR = 'C' (Credit)
- Direct rebate: `PostingEntry.DirectRebateBill()` → SP `DirectRebate`
- Creates a negative charge line on the folio

**DR/CR:** DEBIT Revenue GL Account | CREDIT Guest Folio (reduces what guest owes)

---

## 7. Refunds

**What it is:** Cash/card returned to the guest (reversal of a payment already received).

**How it posts:**
- Handled via `CreditOrDebitNotesController` / `DebitAndCreditNotesEntry`
- Creates a reverse settlement entry
- Affects the payment mode ledger (cash decreases)

**DR/CR:** DEBIT Guest Folio | CREDIT Cash / Card (money goes back to guest)

---

## 8. Tax Removals

**What it is:** Removal of tax from a folio item (e.g., for diplomats, NGOs, tax-exempt entities).

**How it posts:**
- `FolioEntry.ApplyTaxRemoval()` → SP `Save_TaxRemoval`
- Tax group / tax type marked as removed on the `FolioChargers` record
- Tax amount reversed from the folio

**DR/CR:** DEBIT Tax Liability GL Account | CREDIT Guest Folio (removes tax charge)

---

## 9. Room-to-Room Transfers

**What it is:** Moving folio charges from one room/reservation to another.

**How it posts:**
- Full folio transfer: `FolioEntry.RoomToRoomTransfer()` → SP `Folio_T_RoomToRoomTransfer`
- Line-item transfer: `FolioEntry.LineItemRoomToRoomTransferSave()` → SP `Folio_T_LineItemRoomToRoomTransfer`
- Source folio records marked with `TransferRefFolioDetailID`
- Target folio receives new records
- Tracked so balance reconciliation can follow the movement

**DR/CR:** No new money — just moves existing debit from Room A folio to Room B folio

---

## 10. Folio Splits

**What it is:** Dividing a folio into multiple sub-folios by charge type (e.g., Room on Folio 1, F&B on Folio 2).

**How it posts:**
- `FolioEntry.SplitFolios()` → SP `FolioSplit_T_Update`
- `FolioEntry.ItemSplit()` → SP `Folio_T_ItemSplit` (splits a single line item by amount)
- Folio number exchange: SP `FolioNoExchange_T_Update`
- Each folio can then be settled independently (e.g., company pays room, guest pays F&B)

---

## 11. Void Postings

**What it is:** Cancellation of an already-posted charge.

**How it posts:**
- By document number: `PostingEntry.VoidInHousePosting()` → SP `ExtraPosting_T_Void_ByDocumentNo`
- By extra posting ID: `PostingEntry.VoidPosting()` → SP `ExtraPostings_T_Void`
- Voided settled folios: `FolioEntry.VoidSettledFolios()` → SP `VoidSettledFolios_T_Update`
- The original record is marked VOID — a reversal entry is created, not a delete

---

## 12. Group / Merged Folio Settlements

**What it is:** Settling multiple rooms under one combined bill (e.g., conference group).

**How it posts:**
- Merge: `FolioEntry.GroupMerge()` → SP `Merge_MultipleFolio`
- Settle merged: `FolioEntry.GroupSettlementSave()` → SP `Save_Merged_MultipleFolio`
- Settle without merge: SP `Save_MultipleFolio`

---

## Summary Table

| Revenue Type | DRCR | Key Table | Key SP |
|-------------|------|-----------|--------|
| Room Revenue | DR Folio | `FolioChargers` | `DayEnd_CompleteDayEnd` |
| Extra Postings | DR Folio | `ExtraPostings` + `ExtraPostingDetails` | `Posting_InHouse_T_Save` |
| Advance Payment | DR Cash | `AdvanceRequestHeaders` | AdvancePayment SPs |
| Settlement | DR Cash/Card | `SettledFolios` + `ExtraPostingSettlements` | `Save_Folio` |
| Discount | DR Discount | `FolioChargers` (discount flag) | `FolioChargers_T_Save_Discount` |
| Rebate | CR Folio | `FolioChargers` (DRCR='C') | `DirectRebate` |
| Refund | DR Folio | Credit/Debit Notes | `CreditOrDebitNotes` SPs |
| Tax Removal | DR Tax Liability | `FolioChargers` (tax removed) | `Save_TaxRemoval` |
| Room Transfer | N/A (move) | `FolioChargers` (TransferRef) | `Folio_T_RoomToRoomTransfer` |
| Folio Split | N/A (split) | `FolioChargers` | `FolioSplit_T_Update` |
| Void | Reversal | `ExtraPostings` (VOID status) | `ExtraPostings_T_Void` |
| Group Settlement | DR Cash/Card | `SettledFolios` | `Save_Merged_MultipleFolio` |
