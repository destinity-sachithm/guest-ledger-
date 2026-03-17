# Front Office Complete Operations Guide
## Everything Simply Explained — Transactions · Tables · Guest Ledger · Restrictions

---

# PART A — THE BIG PICTURE (Read This First)

## What Is the Front Office System Doing?

Think of the front office system as a **running tab system for a hotel**.

```
Just like a bar tab:
  - Guest arrives        → tab is opened
  - Guest orders drinks  → charges added to tab
  - Guest pays and leaves → tab is closed

In a hotel:
  - Guest checks in      → FOLIO is opened
  - Charges accumulate   → Room, food, laundry etc. posted
  - Guest checks out     → FOLIO is settled and closed
```

Every cent that comes in or goes out passes through **ONE central record called the FOLIO**.
The collection of all open folios for all in-house guests = **THE GUEST LEDGER**.

---

## The Three Ledgers You Must Know

```
┌─────────────────────────────────────────────────────────────┐
│  1. GUEST LEDGER                                            │
│     What in-house guests currently owe RIGHT NOW            │
│     Updated every time a charge is posted                   │
│     Example: "Room 205 owes LKR 45,000"                    │
└─────────────────────────────────────────────────────────────┘

┌─────────────────────────────────────────────────────────────┐
│  2. CITY LEDGER (Accounts Receivable)                       │
│     What COMPANIES owe after their guests check out         │
│     Guest is gone but company hasn't paid yet               │
│     Example: "ABC Corp owes LKR 250,000 for October stays"  │
└─────────────────────────────────────────────────────────────┘

┌─────────────────────────────────────────────────────────────┐
│  3. GENERAL LEDGER (Accounting)                             │
│     The official accounting record — posted once per day    │
│     Feeds the P&L, Balance Sheet, Tax reports               │
│     Example: "Room Revenue Oct = LKR 2,450,000"             │
└─────────────────────────────────────────────────────────────┘
```

---

# PART B — ALL TRANSACTION TYPES SIMPLY EXPLAINED

## How to Read These Entries

Every transaction is either:
- **DR (Debit)** = guest owes MORE to the hotel → balance goes UP
- **CR (Credit)** = guest owes LESS to the hotel → balance goes DOWN

```
Simple rule:
  Charge posted to guest  → DR  (adds to what they owe)
  Payment received        → CR  (reduces what they owe)
  Discount / Advance      → CR  (reduces what they owe)
  Rebate                  → CR  (reduces what they owe)
```

---

## TRANSACTION 1 — Room Revenue (Nightly Charge)

**What it is:** The room rate charged every night automatically during night audit.

**Who does it:** The system — automatically. No human posts this.

**When:** During the night audit (midnight), for every room that is occupied that night.

**Simple flow:**
```
Night Audit runs
  → System reads every in-house room
  → Checks the verified room rate for that reservation
  → Posts the charge to the guest's folio
  → Guest's balance increases by the room rate
```

**Guest Ledger appearance:**
```
Room 201 — Mr. John Smith
────────────────────────────────────────────────────────
Date        Description              DR          CR
────────────────────────────────────────────────────────
15 Oct      Room Charge - Superior   15,000
16 Oct      Room Charge - Superior   15,000
17 Oct      Room Charge - Superior   15,000
────────────────────────────────────────────────────────
                        BALANCE:     45,000
```

**Tables used:**
```
FolioChargers  ← one record inserted per night per room
  ChargeCodeId = room rate charge code
  DRCR = 'D'
  ChargeDate = hotel date
  ChargeAmount = room rate
```

**Stored procedure:** `DayEnd_CompleteDayEnd`

**Restrictions:**
- Cannot post manually — only the night audit SP does this
- Rate must be verified in `DayEndRoomRateVerify` before audit runs
- If room rate is wrong: fix in `DayEndRoomRateVerify` BEFORE running audit

---

## TRANSACTION 2 — Extra Postings (Food, Laundry, Spa, Minibar, Etc.)

**What it is:** Any charge other than room rate — posted during the day by staff or external systems.

**Who does it:** Cashier / POS system / external system (Spa, Laundry, Phone).

**When:** Anytime during the day.

**Simple flow:**
```
Staff posts a charge (or POS sends it automatically)
  → System creates an ExtraPostings header record (document number assigned)
  → System creates ExtraPostingDetails line items
  → System creates FolioChargers record (links to guest folio)
  → Guest's balance increases
```

**Guest Ledger appearance:**
```
Room 201 — Mr. John Smith
────────────────────────────────────────────────────────
Date        Description              DR          CR
────────────────────────────────────────────────────────
15 Oct      Room Charge              15,000
15 Oct      Dinner - Restaurant       4,500
15 Oct      Laundry                   1,200
15 Oct      Minibar Consumption         850
────────────────────────────────────────────────────────
                        BALANCE:     21,550
```

**Tables used:**
```
ExtraPostings        ← header (one per bill/transaction)
  DocumentNo = EP-2024-001
  Status = ACTIVE
  PostingCategoryId = Food & Beverage / Laundry / etc.

ExtraPostingDetails  ← line items (one per item on the bill)
  ItemDescription, Quantity, UnitPrice, Amount

FolioChargers        ← connects to the guest folio
  DRCR = 'D'
  ChargeAmount = total amount
```

**Stored procedure:** `Posting_InHouse_T_Save`

**Restrictions:**
- Must provide a valid `ChargeCodeId` — determines which revenue account it goes to
- Must provide a valid `TaxGroupId` — determines how much tax is added
- `ConvertionRate` must be greater than 0 if paying in foreign currency
- Cannot post to a checked-out reservation
- Cannot post a future date (only current hotel date or within allowed backdate window)

---

## TRANSACTION 3 — Advance Payment

**What it is:** Money collected from the guest BEFORE the stay or at check-in as a deposit.

**Who does it:** Reservation agent (at booking) or front desk (at check-in).

**When:** Before or at check-in.

**Simple flow:**
```
Guest pays deposit
  → System records the advance payment
  → A CREDIT entry is posted to the guest's folio
  → Guest's balance is REDUCED by the advance amount
  → This credit stays on the folio until checkout

At checkout:
  → Room charges + extras = total debits
  → Advance = credit already on folio
  → Balance due = Debits - Credits (advance)
  → Guest only pays the difference
```

**Guest Ledger appearance:**
```
Room 105 — Ms. Priya Perera
────────────────────────────────────────────────────────
Date        Description              DR          CR
────────────────────────────────────────────────────────
10 Oct      Advance Payment                      20,000   ← deposit paid at booking
15 Oct      Room Charge              15,000
16 Oct      Room Charge              15,000
16 Oct      Breakfast                 2,400
────────────────────────────────────────────────────────
                  TOTAL:             32,400      20,000
                  BALANCE DUE:       12,400               ← only this to pay at checkout
```

**Tables used:**
```
ExtraPostings
  DocumentNo = ADV-2024-001
  DRCR = 'C'   ← Credit — reduces what guest owes
  ChargeCodeId = Advance Deposit charge code
  Status = ADVANCE

FolioChargers
  DRCR = 'C'
  ChargeAmount = advance amount
```

**Stored procedure:** `Advance_Payment_T_Save`

**Restrictions:**
- Advance is a LIABILITY — money received but service not yet delivered
- Cannot apply an advance from one reservation to a different reservation's folio
- Advance must be linked to a specific `ReservationHeaderId`
- If guest cancels: advance must be refunded or transferred to cancellation fee
- Online advances (IBE/website) go through `OnlineAdvancePayment_Insert` SP

---

## TRANSACTION 4 — Discount

**What it is:** A reduction in the price of a specific charge on the guest's folio.

**Who does it:** Cashier or manager (depending on discount percentage).

**When:** During the stay or at checkout.

**Two types:**
```
TYPE A — Line item discount
  Applied to one specific charge on the folio
  Example: 10% off on the restaurant bill

TYPE B — Total folio discount
  Applied to the entire folio balance
  Example: VIP guest gets 20% off entire stay
```

**Guest Ledger appearance:**
```
Room 301 — Mr. David Lee
────────────────────────────────────────────────────────
Date        Description              DR          CR
────────────────────────────────────────────────────────
15 Oct      Room Charge              15,000
15 Oct      Dinner                    5,000
15 Oct      Discount on Dinner (10%)              500    ← CR reduces balance
────────────────────────────────────────────────────────
                        BALANCE:     19,500
```

**Tables used:**
```
FolioChargers
  DiscountPercentage = 10
  DiscountAmount = 500
  ChargeAmount updated to reflect discounted amount
```

**Stored procedures:**
- Line item: `FolioChargers_T_Save_Discount`
- Full folio: `FolioDiscount_T_Update`
- Remove discount: `FolioChargers_T_Cancel_Discount`

**Restrictions:**
- Discount can only be applied to an OPEN (unsettled) folio
- Cannot discount a line item that is already voided
- Once folio is settled, discount cannot be added retroactively (need credit note instead)

---

## TRANSACTION 5 — Rebate

**What it is:** A credit posted to make up for a complaint, error, or goodwill gesture.

**Who does it:** Manager (requires authorization as it reduces revenue).

**When:** During stay or at checkout, after an error or complaint.

**Difference from discount:**
```
DISCOUNT = agreed price reduction BEFORE service (VIP rate, promo)
REBATE   = credit given AFTER service due to problem/complaint/error
```

**Guest Ledger appearance:**
```
Room 402 — Mrs. Sarah Brown
────────────────────────────────────────────────────────
Date        Description              DR          CR
────────────────────────────────────────────────────────
15 Oct      Room Charge              15,000
15 Oct      Air Con not working —
            Manager Rebate                       3,000   ← CR for complaint
────────────────────────────────────────────────────────
                        BALANCE:     12,000
```

**Tables used:**
```
FolioChargers
  DRCR = 'C'   ← Credit entry
  ChargeCodeId = Rebate charge code
  Remarks = reason for rebate
```

**Stored procedure:** `Posting_InHouse_T_Save` (with DRCR='C') or `DirectRebate`

**Restrictions:**
- Rebate reduces revenue — manager approval should be required
- Must have a reason documented in the Remarks field
- A rebate cannot exceed the original charge amount on the folio

---

## TRANSACTION 6 — Settlement (Guest Pays the Bill)

**What it is:** The guest pays their outstanding folio balance.

**Who does it:** Cashier at checkout (or during stay for partial payment).

**When:** At checkout, or for extra postings paid immediately (walk-in billing).

**Payment methods:**
```
CASH          → DR Cash Account    / CR Guest Folio
CREDIT CARD   → DR Card Receivable / CR Guest Folio
COMPANY       → DR City Ledger A/R / CR Guest Folio (company pays later)
BANK TRANSFER → DR Bank Account    / CR Guest Folio
VOUCHER       → DR Voucher Account / CR Guest Folio
ADVANCE USED  → DR Advance Liability → CR Guest Folio (advance already on folio)
```

**Guest Ledger appearance AFTER settlement:**
```
Room 201 — Mr. John Smith
────────────────────────────────────────────────────────
Date        Description              DR          CR
────────────────────────────────────────────────────────
15 Oct      Room Charge              15,000
16 Oct      Room Charge              15,000
16 Oct      F&B                       5,500
17 Oct      Cash Settlement                      35,500  ← full payment
────────────────────────────────────────────────────────
                        BALANCE:      0.00  ✓ SETTLED
```

**Tables used:**
```
SettledFolios
  FolioNo, ReservationHeaderId
  TotalAmount = amount paid
  InvoiceNo = generated invoice number
  SettlementDate = today

ExtraPostingSettlements
  ExtraPostingId, PaymentTypeId, Amount
  (one record per payment type if split payment)
```

**Stored procedure:** `Save_Folio`

**Restrictions:**
- Cannot settle a folio that has already been settled
- Cannot close a folio with a balance remaining (must collect payment first)
- If balance is negative (hotel owes guest) — must issue refund before closing
- Invoice number is generated by system — cannot be manually assigned
- Settled folio cannot have new charges added — must void and reopen

---

## TRANSACTION 7 — Tax Removal

**What it is:** Removing tax from a charge for guests who are legally exempt (diplomats, NGOs, etc.).

**Who does it:** Manager or authorized front desk staff.

**When:** During stay or at checkout, after verifying tax exemption certificate.

**Guest Ledger appearance:**
```
Room 501 — Ambassador Wilson (Diplomatic Guest)
────────────────────────────────────────────────────────
Date        Description              DR          CR
────────────────────────────────────────────────────────
15 Oct      Room Charge              15,000
15 Oct      VAT on Room Charge        2,250
15 Oct      TAX REMOVED — Diplomatic             2,250   ← tax reversed
16 Oct      F&B                       5,000
16 Oct      VAT on F&B                  750
16 Oct      TAX REMOVED — Diplomatic               750
────────────────────────────────────────────────────────
                        BALANCE:     17,750  (no tax)
```

**Tables used:**
```
FolioChargers
  IsTaxRemoved = true
  Tax reversal entries added as CR lines
```

**Stored procedure:** `Save_TaxRemoval`

**Restrictions:**
- Tax exemption certificate must be verified before removing tax
- Tax removal is permanent — once removed, re-adding tax requires a new posting
- Tax removal affects the hotel's VAT/GST filing — must be tracked for tax authority

---

## TRANSACTION 8 — Room-to-Room Transfer

**What it is:** Moving charges from one room's folio to another room's folio.

**Who does it:** Front desk / cashier.

**When:** When a charge was posted to the wrong room, or guest requests charges moved.

**Guest Ledger appearance:**
```
BEFORE TRANSFER:
Room 201 Folio: Room Charge 15,000 + F&B 5,000 = 20,000  ← F&B was wrong room
Room 205 Folio: Room Charge 15,000              = 15,000

AFTER TRANSFER (F&B 5,000 moved from 201 to 205):
Room 201 Folio: Room Charge 15,000              = 15,000  ✓ corrected
Room 205 Folio: Room Charge 15,000 + F&B 5,000 = 20,000  ✓ corrected

HOTEL TOTAL: 35,000 — unchanged (no revenue created or destroyed)
```

**Tables used:**
```
FolioChargers (Source room)
  IsTransferred = true
  TransferRefFolioDetailID = points to new record

FolioChargers (Target room)
  New record created with same amount
  TransferRefFolioDetailID = points to original source record
```

**Stored procedures:**
- Full folio: `Folio_T_RoomToRoomTransfer`
- Line items: `Folio_T_LineItemRoomToRoomTransfer`
- Undo transfer: `Folio_T_RemovePostingInRecords`

**Restrictions:**
- Can only transfer between in-house reservations
- Cannot transfer to a checked-out room
- Both rooms must be in the same property
- The original record is NEVER deleted — it stays with a transfer flag for audit trail

---

## TRANSACTION 9 — Folio Split

**What it is:** Dividing one folio into two or more separate folios for the same guest.

**Who does it:** Front desk / cashier.

**When:** Guest requests separate bills, or company pays room while guest pays extras.

**Guest Ledger appearance:**
```
BEFORE SPLIT — One folio for Room 303:
  Room Charge   15,000   DR
  F&B            5,000   DR
  Laundry        1,200   DR
  Balance:      21,200

AFTER SPLIT — Two folios:
  FOLIO 1 (Room only — Company pays):      FOLIO 2 (Extras — Guest pays):
    Room Charge  15,000 DR                   F&B        5,000 DR
    Balance:     15,000                      Laundry    1,200 DR
                                             Balance:   6,200
```

**Tables used:**
```
FolioHeader      ← new FolioHeader created (FolioNo = 2)
FolioChargers    ← existing records updated to new FolioNo
```

**Stored procedures:**
- `FolioSplit_T_Update` (split by posting category)
- `Folio_T_ItemSplit` (split one line item by amount)
- `FolioNoExchange_T_Update` (swap folio numbers)

**Restrictions:**
- Folio split only works while reservation is in-house (not checked out)
- Once a folio is SETTLED it cannot be split
- Each split folio can be settled independently by different payment methods

---

## TRANSACTION 10 — Void Posting

**What it is:** Cancelling a charge that was already posted (because it was wrong).

**Who does it:** Cashier or manager.

**When:** Error discovered — wrong amount, wrong room, duplicate posting.

**Important:** A void does NOT delete the original record. It adds a REVERSAL entry.

**Guest Ledger appearance:**
```
Room 201 — Mr. John Smith
────────────────────────────────────────────────────────
Date        Description              DR          CR
────────────────────────────────────────────────────────
15 Oct      Dinner posted in error    5,000
15 Oct      VOID — Dinner (EP-001)                5,000  ← exact reversal
────────────────────────────────────────────────────────
Net effect on balance: ZERO (as if it never happened)
But BOTH records remain in the database for audit trail
```

**Tables used:**
```
ExtraPostings
  Status = 'VOID'
  VoidedBy, VoidedOn set

FolioChargers
  IsVoided = true (original record)
  New reversal record added (DRCR flipped)
```

**Stored procedures:**
- By document number: `ExtraPosting_T_Void_ByDocumentNo`
- By extra posting ID: `ExtraPostings_T_Void`
- Void settled folio: `VoidSettledFolios_T_Update`

**Restrictions:**
- Voided records CANNOT be deleted — they remain for audit
- Cannot void a charge that was part of a settled folio (need credit note instead)
- Void should require manager authorization for amounts above a threshold
- Both the original and reversal entry stay in the database permanently

---

## TRANSACTION 11 — Reservation Cancellation

**What it is:** Guest cancels their booking before arriving.

**Who does it:** Reservation team.

**When:** Before check-in date.

**Three scenarios:**

```
SCENARIO A — No advance was paid:
  → Reservation status = CANCELLED
  → No financial impact on guest ledger
  → Room freed for new booking

SCENARIO B — Advance paid, full refund allowed:
  → Advance cancellation posted (reversal of advance)
  → Advance credit removed from folio
  → Physical refund given to guest
  → Folio closed with zero balance

SCENARIO C — Advance paid, cancellation fee applies:
  → Cancellation fee posted as DEBIT to folio
  → Advance applied against the fee
  → If advance > fee: refund the difference
  → If advance = fee: zero balance, nothing to refund
  → If advance < fee: guest pays remaining fee
```

**Guest Ledger appearance (Scenario C):**
```
Reservation RES-1001 — CANCELLED
────────────────────────────────────────────────────────
Date        Description              DR          CR
────────────────────────────────────────────────────────
01 Oct      Advance Payment                      20,000  ← deposit
14 Oct      Cancellation Fee          5,000              ← penalty
14 Oct      Advance Refund           15,000              ← net refund
────────────────────────────────────────────────────────
                        BALANCE:      0.00  ✓
```

**Stored procedures:**
- `CancelReservation_M_Save`
- `Advance_Payment_Cancellation_T_Save`

**Restrictions:**
- Cancellation policy is property-configured — not hardcoded
- Cancellation fee cannot exceed the advance paid
- A cancelled reservation CANNOT be re-opened — must create a new reservation
- API cancellations go through `RateTiger_Reservation_API_Cancel`

---

## TRANSACTION 12 — Early Departure

**What it is:** Guest checks out before their original departure date.

**Who does it:** Front desk.

**When:** During the stay.

**Impact:**
```
1. Night audit will NOT charge room for unconsumed nights
   (reservation is departed, so no charge posted)

2. Early departure fee may apply (property decision)

3. If night audit ALREADY ran for a night before early departure:
   → That night's charge stays on the folio
   → Cashier must decide: keep it, void it, or rebate it
```

**Guest Ledger appearance:**
```
Room 204 — Mr. Raj Patel (Booked 15-18 Oct, left 16 Oct)
────────────────────────────────────────────────────────
Date        Description              DR          CR
────────────────────────────────────────────────────────
15 Oct      Room Charge (Night 1)    15,000
16 Oct      Early Departure Fee       5,000
16 Oct      Cash Settlement                      20,000
────────────────────────────────────────────────────────
            BALANCE:                  0.00  ✓ SETTLED
Night 2 and 3 = NOT charged (guest already departed)
```

**Restrictions:**
- Departure date must be updated in the system immediately on early departure
- If night audit runs BEFORE early departure is processed → room charge will post → must be voided
- All pending charges (laundry, room service) must be settled before checkout

---

## TRANSACTION 13 — Credit / Debit Notes

**What it is:** A formal accounting document to correct a settled folio.

**Who does it:** Accounts or front office manager.

**When:** Error discovered AFTER a folio is already settled and invoiced.

```
You CANNOT change a settled folio.
Instead: issue a Credit Note (reduces what was billed) or Debit Note (increases it).

Example:
  Guest checked out — Invoice #INV-500 issued for 45,000
  Later discovered: one room night was billed at wrong rate (15,000 instead of 12,000)
  → Issue Credit Note for 3,000 (difference)
  → Guest account credited, revenue corrected in GL
```

**Stored procedure:** `CreditOrDebitNotesNew_Save_FolioDetails`

---

## TRANSACTION 14 — Group / Merged Folio Settlement

**What it is:** Multiple rooms in a group settled under one master invoice.

**Who does it:** Cashier.

**When:** Conference group, tour group, wedding block checkout.

**Flow:**
```
Group of 10 rooms → Merge all folios → One master invoice → Company pays one bill

Room 201: 45,000
Room 202: 38,000
Room 203: 52,000
         ───────
Total:   135,000 → ONE INVOICE to ABC Tours
```

**Stored procedures:**
- Merge folios: `Merge_MultipleFolio`
- Settle merged: `Save_Merged_MultipleFolio`
- Settle without merge: `Save_MultipleFolio`

---

# PART C — THE COMPLETE DATABASE TABLES MAP

## What Each Table Does — Simply

```
TABLE NAME                  WHAT IT STORES                              WHEN WRITTEN
────────────────────────────────────────────────────────────────────────────────────────
ReservationHeaders          Master reservation record                   At booking
GuestProfiles               Guest personal information                  When guest created
FolioHeader                 The folio bill header                       At check-in
FolioChargers               EVERY SINGLE CHARGE LINE on any folio       At every posting
ExtraPostings               Header for F&B/Laundry/Misc charges         When charge posted
ExtraPostingDetails         Individual items within an extra posting     When charge posted
ExtraPostingSettlements     How an extra posting was paid                At settlement
SettledFolios               Record that a folio is paid and closed       At checkout
AdvanceRequestHeaders       Advance payment request header               When advance taken
AdvanceRequestDetails       Advance payment breakdown                    When advance taken
AdvancePaymentLinks         Links advance to online booking              For online advances
DayEndStepCompletion        Night audit progress tracking                During night audit
DayEndRoomRateVerify        Room rates verified before audit             Before night audit
DayEndFrontOfficeCheck      Pending arrivals blocking night audit        During pre-check
ChargeCode                  Chart of accounts (what each charge IS)      Setup / config
PostingCategory             Grouping of charge types                     Setup / config
PostingType                 Sub-types within a category                  Setup / config
TaxGroups                   Tax configuration                            Setup / config
Currency                    Currency list                                Setup / config
CurrencyConversion          Exchange rates                               Setup / config
PaymentMode                 Payment types (Cash, Card, etc.)             Setup / config
```

## Which Table Stores Which Transaction

```
TRANSACTION              TABLES WRITTEN TO
─────────────────────────────────────────────────────────────────────
Room Revenue             FolioChargers
F&B / Laundry / Misc     ExtraPostings + ExtraPostingDetails + FolioChargers
Advance Payment          ExtraPostings + FolioChargers (as CR)
Advance Cancellation     ExtraPostings (new reversal) + FolioChargers
Discount                 FolioChargers (discount fields updated)
Rebate                   FolioChargers (new CR record)
Tax Removal              FolioChargers (tax reversal CR record)
Settlement               SettledFolios + ExtraPostingSettlements
Void                     ExtraPostings (Status=VOID) + FolioChargers (reversal)
Room Transfer            FolioChargers (both rooms — source flagged, target new record)
Folio Split              FolioHeader (new) + FolioChargers (moved to new FolioNo)
Cancellation             ReservationHeaders (Status=CANCELLED) + advance reversal if needed
Early Departure          ReservationHeaders (DepartureDate updated) + FolioChargers (fee)
Credit/Debit Note        CreditOrDebitNotes tables
Group Settlement         SettledFolios (multiple) + ExtraPostingSettlements
```

---

# PART D — HOW EVERY TRANSACTION APPEARS IN THE GUEST LEDGER

## The Guest Ledger Report — Full Example

```
════════════════════════════════════════════════════════════════════════════════
                    GUEST LEDGER IN-HOUSE REPORT
         Property: Grand Hotel Lanka    Date: 17 October 2024
════════════════════════════════════════════════════════════════════════════════

ROOM 101 — Reservation: RES-5001
Guest: Mr. Amal Perera         Arrival: 15 Oct    Departure: 20 Oct
─────────────────────────────────────────────────────────────────────────
Date    Ref         Description               DR (Owed)    CR (Paid)
─────────────────────────────────────────────────────────────────────────
10 Oct  ADV-001     Advance Payment                          15,000.00
15 Oct  RC-1001     Room Charge - Deluxe       18,000.00
15 Oct  EP-0881     Dinner - Restaurant         4,500.00
15 Oct  EP-0881     VAT 15% on Dinner             675.00
16 Oct  RC-1002     Room Charge - Deluxe       18,000.00
16 Oct  EP-0920     Breakfast                   1,800.00
16 Oct  DISC-010    Discount on Breakfast (10%)                 180.00
16 Oct  EP-0945     Laundry                     2,400.00
─────────────────────────────────────────────────────────────────────────
                    TOTALS:                    45,375.00    15,180.00
                    BALANCE DUE:               30,195.00
─────────────────────────────────────────────────────────────────────────

ROOM 102 — Reservation: RES-5002
Guest: Ms. Kamini Silva        Arrival: 16 Oct    Departure: 18 Oct
─────────────────────────────────────────────────────────────────────────
Date    Ref         Description               DR (Owed)    CR (Paid)
─────────────────────────────────────────────────────────────────────────
16 Oct  RC-1003     Room Charge - Superior     15,000.00
16 Oct  EP-0891     Lunch                       2,200.00
16 Oct  EP-0891     [VOID — wrong room]                      2,200.00
17 Oct  RC-1004     Room Charge - Superior     15,000.00
17 Oct  EP-0960     Room Service               1,500.00
─────────────────────────────────────────────────────────────────────────
                    TOTALS:                    33,700.00     2,200.00
                    BALANCE DUE:               31,500.00
─────────────────────────────────────────────────────────────────────────

ROOM 103 — Reservation: RES-5003
Guest: Mr. James White         Arrival: 17 Oct    Departure: 21 Oct
Company: ABC Corporation (City Ledger)
─────────────────────────────────────────────────────────────────────────
Date    Ref         Description               DR (Owed)    CR (Paid)
─────────────────────────────────────────────────────────────────────────
17 Oct  RC-1005     Room Charge - Suite        35,000.00
17 Oct  TAX-REM     TAX REMOVED (Diplomatic)                 5,250.00
─────────────────────────────────────────────────────────────────────────
                    TOTALS:                    35,000.00     5,250.00
                    BALANCE DUE:               29,750.00
                    [COMPANY BILLING — to City Ledger]
─────────────────────────────────────────────────────────────────────────

════════════════════════════════════════════════════════════════════════════════
HOTEL SUMMARY:
  Total In-House Balance:        91,445.00
  By Category:
    Room Revenue:                101,000.00
    Food & Beverage:               8,500.00
    Laundry:                       2,400.00
    Advance Credits:             (15,000.00)
    Discounts:                      (180.00)
    Voids:                        (2,200.00)
    Tax Removals:                 (5,250.00)
    ─────────────────────────────
    NET BALANCE:                  89,270.00  (after adjustments)
════════════════════════════════════════════════════════════════════════════════
```

---

# PART E — OPERATIONAL RESTRICTIONS (WHAT THE SYSTEM PREVENTS)

These are the rules the system enforces. Understanding them prevents errors.

## Restriction 1 — Cannot Post to a Checked-Out Room
```
If ReservationHeaders.StatusId = CHECKED_OUT:
  → System rejects posting
  → Error: "Reservation is not in-house"
  → Fix: Create a new reservation or use a credit note
```

## Restriction 2 — Cannot Post Zero or Negative Amount
```
Amount must be > 0
ConvertionRate must be > 0 (if foreign currency)
  → System rejects posting
  → Error: "Invalid amount"
```

## Restriction 3 — Cannot Settle an Already-Settled Folio
```
If SettledFolios record already exists for this FolioNo:
  → System rejects settlement
  → Must void the settled folio first (if error) or use credit/debit note
```

## Restriction 4 — Night Audit Blocked by Pending Arrivals
```
If DayEnd_FrontOffice_Check returns any records:
  → Audit CANNOT proceed
  → Error: "Expected arrivals pending"
  → Fix: Check in the guests OR mark them as no-show
```

## Restriction 5 — Night Audit Blocked by Unsigned POS Terminals
```
If POS_spValidateDayEnd returns:
  NotSignOffList    → cashiers haven't signed off their POS terminals
  NotUploadedList   → POS orders not uploaded to hotel system
  UnSettledOrders   → open restaurant bills not settled
  → Audit CANNOT proceed
  → Fix: All POS terminals must be closed and signed off
```

## Restriction 6 — Room Rate Must Be Verified Before Audit
```
DayEndRoomRateVerify must have a record for every in-house reservation
  → Without verification, wrong rate may be posted
  → Fix: Run room rate check, verify or override each rate
```

## Restriction 7 — Cannot Delete Posted Transactions
```
Every posting is permanent in the database
No DELETE operation on FolioChargers or ExtraPostings
  → Must use VOID (reversal entry) to cancel a posted charge
  → Both original and reversal remain in database forever
  → This is for audit and legal compliance
```

## Restriction 8 — Cannot Post to a Future Date
```
ChargeDate must be ≤ current hotel date
  → System prevents future-dated postings
  → Backdating may be restricted to authorized users only
```

## Restriction 9 — Folio Cannot Close with Outstanding Balance
```
Save_Folio SP validates:
  Payment amount must equal outstanding balance
  If short payment → folio remains open
  If over payment → hotel owes refund (credit balance)
  → Must collect correct amount or record reason for write-off
```

## Restriction 10 — Advance Cannot Exceed Room Revenue Forecast
```
Best practice (not always enforced in code):
  Advance collected should not exceed total expected billing
  Over-advance = hotel liability → must refund at checkout
```

## Restriction 11 — Transfer Only Between In-House Rooms
```
Folio_T_RoomToRoomTransfer validates:
  Target reservation must exist and be IN-HOUSE
  Cannot transfer to a checked-out or cancelled reservation
```

## Restriction 12 — Day Cannot Roll Twice
```
DayEnd_UpdateHotelDate increments hotel date by 1
  → Cannot run twice on same day
  → If run in error: requires DBA to manually correct the hotel date
```

## Restriction 13 — Invoice Number is System-Generated
```
InvoiceNo_T_Select SP assigns the next invoice number
  → Cannot manually enter an invoice number
  → Invoice numbering is sequential and property-specific
  → Gap in invoice numbers triggers audit investigation
```

## Restriction 14 — GL Posting Is Property-Specific
```
GL_POSTING_COMMON_SP requires @PropertyID
  → Each property's revenue goes to its own GL cost center
  → Cross-property postings require intercompany journal entries
```

---

# PART F — THE COMPLETE FLOW FROM ARRIVAL TO GL (ONE DIAGRAM)

```mermaid
flowchart TD
    A([RESERVATION MADE]) --> B[ReservationHeaders record\nStatus = RESERVED]
    B --> C{Advance Required?}
    C -->|Yes| D[Advance_Payment_T_Save\nExtraPostings CR + FolioChargers CR\nDR Cash / CR Advance Liability in GL]
    C -->|No| E

    D --> E([GUEST CHECKS IN])
    E --> F[FolioHeader created\nFolio 1 opened\nStatus = IN-HOUSE\nGuest appears in Guest Ledger]

    F --> G{DURING STAY}

    G --> G1[Night Audit — Daily\nDayEnd_CompleteDayEnd\nRoom Charge posted → FolioChargers DR]
    G --> G2[POS / SAP / External\nPosting_InHouse_T_Save\nExtraPostings + FolioChargers DR]
    G --> G3[Discount\nFolioChargers discount fields\nCR reduces balance]
    G --> G4[Rebate\nFolioChargers DRCR=C\nCR reduces balance]
    G --> G5[Tax Removal\nSave_TaxRemoval\nTax CR added]
    G --> G6[Room Transfer\nFolio_T_RoomToRoomTransfer\nMove between rooms]
    G --> G7[Void Posting\nExtraPostings_T_Void\nReversal CR added]
    G --> G8[Folio Split\nFolioSplit_T_Update\nNew FolioHeader created]

    G1 & G2 & G3 & G4 & G5 & G6 & G7 & G8 --> GL_STEP

    GL_STEP[Every night after Day End:\nDayEnd_SummaryGuestLedger_M_Save\nGL_POSTING_COMMON_SP\nJournal entries created in GL]

    GL_STEP --> H([GUEST CHECKS OUT])
    H --> I[CalculateFolioChargersToBill\nFinal balance calculated]
    I --> J{How does guest pay?}

    J -->|Cash / Card| K[Save_Folio SP\nSettledFolios record\nBalance = 0]
    J -->|Company account| L[City Ledger\nA/R created\nCompany invoiced later]
    J -->|Early departure| M[Early departure fee posted\nActual checkout date updated]
    J -->|Cancellation| N[CancelReservation_M_Save\nAdvance refunded if applicable]

    K & L & M & N --> O([FOLIO CLOSED\nGuest Ledger balance = 0\nInvoice issued])

    O --> P[GL_POSTING_COMMON_SP\nFinal settlement entries\nDR Cash/Card/City Ledger\nCR Guest Ledger Control]
    P --> Q([ACCOUNTING COMPLETE\nRevenue recognized\nP&L updated])
```

---

# QUICK REFERENCE CARD

## What to Do When...

| Situation | Action | SP Called |
|-----------|--------|-----------|
| Wrong charge posted to correct room | Void it | `ExtraPostings_T_Void` |
| Charge posted to wrong room | Room transfer | `Folio_T_LineItemRoomToRoomTransfer` |
| Guest wants separate bills | Folio split | `FolioSplit_T_Update` |
| Guest complains — needs goodwill credit | Rebate | `Posting_InHouse_T_Save` (DRCR=C) |
| Price was wrong — need to reduce it | Discount | `FolioChargers_T_Save_Discount` |
| Guest is tax exempt | Tax removal | `Save_TaxRemoval` |
| Guest cancels with advance paid | Cancel advance | `Advance_Payment_Cancellation_T_Save` |
| Invoice error after checkout | Credit/Debit note | `CreditOrDebitNotesNew_Save_FolioDetails` |
| Guest leaves early | Update departure + settle | `DayEnd_UpdateHotelDate` after |
| Multiple rooms, one company bill | Group merge + settle | `Merge_MultipleFolio` + `Save_Merged_MultipleFolio` |
| Night audit blocked — pending arrivals | Check in or mark no-show | `Reservations_T_UpdateNoShow` |
| Night audit blocked — POS not closed | Close all POS terminals | Cashier action in POS |
