# 22 — Complete Reservation → Folio → Posting Model + Tax Removal After Day End

> Full data model, all links, all modification scenarios.
> Specific example: Room Charge 1,000 + Service Charge 100 on March 10.
> Government client removes tax AFTER day end. How it flows through GL.

---

## Part 1: The Complete Data Model

### The Full Entity Structure

```
RESERVATION SYSTEM — ALL ENTITIES AND LINKS
═══════════════════════════════════════════════════════════════════════════════

  ┌─────────────────┐        ┌─────────────────┐
  │  GuestProfile   │        │  Company        │
  │  ─────────────  │        │  ─────────────  │
  │  GuestProfileId │        │  CompanyId      │
  │  GuestName      │        │  CompanyName    │
  │  Nationality    │        │  CreditLimit    │
  │  PassportNo     │        │  PaymentTerms   │
  │  Email, Phone   │        │  IsCityLedger   │
  └────────┬────────┘        └────────┬────────┘
           │ 1                        │ 1
           │ created for              │ billing to
           │                          │
           │ N                        │ N
  ┌────────▼──────────────────────────▼────────┐
  │              ReservationHeader              │
  │  ─────────────────────────────────────────  │
  │  ReservationId (PK)                         │
  │  ReservationNo  (human readable: RES-1001)  │
  │  PropertyId                                 │
  │  GuestProfileId    → GuestProfile           │
  │  CompanyId         → Company (nullable)     │
  │  RoomId            → Rooms                  │
  │  RoomTypeId        → RoomTypes              │
  │  RatePlanId        → RatePlans              │
  │  MealPlanId        → MealPlans              │
  │  ArrivalDate                                │
  │  DepartureDate                              │
  │  ActualArrivalDate  (set at check-in)       │
  │  ActualDepartureDate (set at check-out)     │
  │  NoOfNights                                 │
  │  NoOfAdults, NoOfChildren                   │
  │  Status:                                    │
  │    RESERVED → INHOUSE → CHECKEDOUT          │
  │    NOSHOW / CANCELLED / WAITLIST            │
  │  BookingSource (Walk-in/OTA/Direct/Group)   │
  │  ConfirmationNo                             │
  │  GroupReservationId (nullable)              │
  │  CreatedByUserId                            │
  │  CreatedOn                                  │
  └────────────────────┬────────────────────────┘
                       │ 1 reservation
                       │ has 1 or more folios
                       │
                       │ 1..N
  ┌────────────────────▼────────────────────────┐
  │              FolioHeader                     │
  │  ─────────────────────────────────────────   │
  │  FolioHeaderId (PK)                          │
  │  ReservationId     → ReservationHeader       │
  │  PropertyId                                  │
  │  RoomId            → Rooms (current room)   │
  │  OriginalRoomId    → Rooms (at check-in)    │
  │  FolioNo           (1, 2, 3... per res)     │
  │  FolioGuestName    (may differ from guest)  │
  │  FolioCompanyName  (for corporate billing)  │
  │  FolioAddress                               │
  │  InvoiceNo         (set when settled)       │
  │  Status:  O=Open, S=Settled, V=Voided       │
  │  IsLocked          (during settlement)      │
  │  CreatedByUserId                            │
  │  CreatedOn                                  │
  └────────────────────┬────────────────────────┘
                       │ 1 folio
                       │ has many transactions
                       │
                       │ 1..N
  ┌────────────────────▼────────────────────────┐
  │              FolioTransaction                │
  │  ─────────────────────────────────────────   │
  │  FolioTransactionId (PK)                     │
  │  FolioHeaderId     → FolioHeader             │
  │  PropertyId                                  │
  │                                              │
  │  -- WHAT                                     │
  │  PostingTypeId     → PostingTypes            │
  │  ChargeCodeId      → ChargeCodes             │
  │  ChargeCodeCategory CHAR(1):                 │
  │    R = Room Revenue                          │
  │    F = F&B / Restaurant                      │
  │    O = Other / Extra (Laundry, Spa, etc)     │
  │    T = Tax (Service Charge, VAT, etc)        │
  │    P = Payment (Cash / Card)                 │
  │    A = Advance Deposit                       │
  │    X = Transfer (internal move)             │
  │    M = Tax Removal / Adjustment              │
  │    J = Rebate / Allowance                    │
  │    N = Night Audit System Auto-Posting       │
  │                                              │
  │  -- AMOUNT (ALWAYS POSITIVE)                 │
  │  DRCR               CHAR(1) D or C           │
  │  Amount             DECIMAL(18,4) >= 0       │
  │  BaseAmount         DECIMAL(18,4)            │
  │  CurrencyId         → Currencies             │
  │  ConversionRate     DECIMAL(18,6)            │
  │                                              │
  │  -- WHEN                                     │
  │  BusinessDate       DATE  (hotel date)       │
  │  ChargeDate         DATE  (actual date)      │
  │  PostedOn           DATETIME                 │
  │                                              │
  │  -- DESCRIPTION                              │
  │  Narration          NVARCHAR(500)            │
  │                                              │
  │  -- LINKING (key for complex scenarios)      │
  │  LinkedTransactionId  BIGINT NULL            │
  │    → for transfers: links DR ↔ CR pair       │
  │  ParentTransactionId  BIGINT NULL            │
  │    → for voids/removals: original row        │
  │  RootTransactionId    BIGINT NULL            │
  │    → always the very first in the chain      │
  │                                              │
  │  -- STATUS                                   │
  │  IsVoided           BIT DEFAULT 0            │
  │  VoidedByUserId     INT NULL                 │
  │  VoidedOn           DATETIME NULL            │
  │  VoidReason         NVARCHAR(500) NULL       │
  │                                              │
  │  UserId             INT (who posted)         │
  └────────────────────┬────────────────────────┘
                       │ 1 transaction
                       │ may have tax breakdown
                       │
                       │ 0..N
  ┌────────────────────▼────────────────────────┐
  │              FolioTransactionTax             │
  │  ─────────────────────────────────────────   │
  │  Id (PK)                                     │
  │  FolioTransactionId → FolioTransaction       │
  │  TaxTypeId          → TaxTypes              │
  │  TaxTypeName                                 │
  │  TaxRate            DECIMAL(8,4)             │
  │  TaxAmount          DECIMAL(18,4)            │
  │  BaseAmount         DECIMAL(18,4)            │
  │  DRCR               CHAR(1)                  │
  │  BusinessDate       DATE                     │
  └─────────────────────────────────────────────┘

  SUPPORTING TABLES:
  ┌─────────────────┐  ┌─────────────────┐  ┌─────────────────┐
  │  FolioBalance   │  │FolioNightly     │  │ ReservationNote │
  │  ─────────────  │  │Snapshot         │  │ ─────────────── │
  │  FolioHeaderId  │  │ ─────────────── │  │ ReservationId   │
  │  CurrentBalance │  │ FolioHeaderId   │  │ NoteType        │
  │  LastUpdated    │  │ BusinessDate    │  │ NoteText        │
  └─────────────────┘  │ OpeningBalance  │  │ CreatedBy       │
                       │ RoomRevenue     │  └─────────────────┘
                       │ FBRevenue       │
                       │ OtherRevenue    │  ┌─────────────────┐
                       │ TaxCharged      │  │ AdvanceDeposit  │
                       │ Payments        │  │ ─────────────── │
                       │ ClosingBalance  │  │ ReservationId   │
                       └─────────────────┘  │ Amount          │
                                            │ ReceiptNo       │
                                            │ AppliedFolioTxnId│
                                            └─────────────────┘
```

---

## Part 2: How Folio Modifications Happen

### Modification 1: Split Folio

Guest wants Room charges on Folio 1 (company pays), F&B on Folio 2 (guest pays personally).

```
BEFORE SPLIT:
  FolioHeader #1001 — Folio 1 — All charges
    FolioTransaction: Room 1000 DR, Service Charge 100 DR, F&B 500 DR, etc.

AFTER SPLIT:
  FolioHeader #1001 — Folio 1 (Company billing)
    FolioTransaction: Room 1000 DR, Service Charge 100 DR  ← stays
    Transfer OUT: F&B 500 CR  ← moved out

  FolioHeader #1002 — Folio 2 (Guest personal)
    Transfer IN:  F&B 500 DR  ← moved in
    Payment: Cash 500 CR  ← guest pays this folio separately

LINK: LinkedTransactionId connects Transfer OUT ↔ Transfer IN
```

### Modification 2: Stay Extension

Guest was departing March 12, now staying until March 14.

```sql
-- No folio change needed for past postings.
-- Just update the reservation dates.

UPDATE ReservationHeader
SET DepartureDate = '2026-03-14',
    NoOfNights = NoOfNights + 2
WHERE ReservationId = @ReservationId

-- Night audit will automatically post room charges
-- for March 12 and March 13 nights.
-- No folio modification needed.
```

### Modification 3: Rate Change Mid-Stay

Room rate changes from 7,080 to 8,500 from March 11 onwards.

```
Past nights (March 9, 10): posted at 7,080 — these are FROZEN. Do not touch.
Future nights: night audit will post at 8,500 using new rate.

If manager needs to correct a PAST night rate:
  → Void the original room charge for that night
  → Post new room charge at correct rate
  → This creates an audit trail showing the correction
  → The GL adjustment follows automatically via the posting SP
```

### Modification 4: Company Change on Folio

Guest arrives as individual, then company wants to take the bill.

```
FolioHeader #1001:
  BEFORE: FolioGuestName = 'Arjun Mendis', FolioCompanyName = NULL
  AFTER:  FolioGuestName = 'Arjun Mendis', FolioCompanyName = 'Nestle Lanka Ltd'

This does NOT change any FolioTransaction rows.
It only changes who the invoice is addressed to.
Log the change in FolioHeaderChangeLog for audit trail.
```

---

## Part 3: The Specific Scenario — Tax Removal After Day End

### The Setup

```
Property: Grand Ocean Hotel
Guest: Government Client (Ministry of Finance)
Room: 305
Business Date: March 10, 2026

Night Audit posts on March 10:
  Room Charge (net):      LKR 1,000   DR   ChargeCodeCategory='R'
  Service Charge (10%):   LKR   100   DR   ChargeCodeCategory='T'

Day End completes on March 10 at 00:15 on March 11.
Business date rolls to March 11.

LATER (let's say March 11 afternoon):
  Government client requests: "Remove the Service Charge from March 10.
  Government entities are exempt from Service Charge."
```

---

### Step 1: What Exists in the Database After March 10 Day End

```
FolioTransaction table for this folio:
─────────────────────────────────────────────────────────────────────────
ID   | BizDate   | Category | DRCR | Amount | Narration
─────────────────────────────────────────────────────────────────────────
101  | 10-Mar-26 | R        | D    | 1000   | Room Charge - Night of 10-Mar
102  | 10-Mar-26 | T        | D    |  100   | Service Charge (10%) on Room Charge
     |           |          |      |        | [ParentId = 101, RootId = 101]
─────────────────────────────────────────────────────────────────────────

FolioBalance:
  CurrentBalance = 1,100  (both rows are DR)

FolioNightlySnapshot for 10-Mar:  ← FROZEN — written by night audit
  OpeningBalance = 0
  RoomRevenue    = 1,000
  TaxCharged     = 100
  ClosingBalance = 1,100

DayEndSummaryGuestLedger for 10-Mar:  ← FROZEN
  RoomRev  = 1,000
  (TaxCharged is embedded — in your current system it may be in RoomRev total)
  ClosingBalance = 1,100

GL entries in eFinancials_Accounting for 10-Mar:
  DR  A/R In-House Guests    1,100   (acccode INH, modname='H', Narration='Room Sale')
  CR  Room Revenue Account   1,000
  CR  Service Charge Payable   100   (acccode for service charge liability)
```

---

### Step 2: Performing the Tax Removal (March 11)

**The rule: You CANNOT backdate to March 10. That date is CLOSED.**
The removal is posted on the CURRENT business date (March 11).

```sql
-- Finding the original tax row
SELECT FolioTransactionId, Amount, BusinessDate
FROM FolioTransaction
WHERE FolioHeaderId = @FolioHeaderId
  AND ChargeCodeCategory = 'T'
  AND BusinessDate = '2026-03-10'
  AND IsVoided = 0
  AND PostingTypeId = @ServiceChargePostingTypeId
-- Returns: ID=102, Amount=100, BusinessDate=10-Mar-26

-- Insert the Tax Removal row (on CURRENT business date March 11)
INSERT INTO FolioTransaction VALUES (
    FolioTransactionId = 201,
    FolioHeaderId      = @FolioHeaderId,
    ChargeCodeCategory = 'M',           -- M = Tax Removal / Adjustment
    DRCR               = 'C',           -- CREDIT = reduces guest's balance
    Amount             = 100,           -- same as original tax
    BusinessDate       = '2026-03-11',  -- TODAY's business date (NOT March 10)
    ChargeDate         = GETDATE(),
    Narration          = 'Service Charge Removal — Govt Exemption'
                       + ' | Original: 10-Mar-26 | Ref: FT#102',
    ParentTransactionId = 102,          -- points to original tax row (FT#102)
    RootTransactionId   = 101,          -- points to original room charge (FT#101)
    UserId             = @ManagerUserId
)

-- Update FolioBalance
UPDATE FolioBalance
SET CurrentBalance = CurrentBalance - 100   -- was 1,100, now 1,000
WHERE FolioHeaderId = @FolioHeaderId
```

---

### Step 3: How It Looks in the Folio After Removal

```
FOLIO — Government Client — Room 305
══════════════════════════════════════════════════════════════════════
Date        Description                       Debit   Credit   Balance
──────────────────────────────────────────────────────────────────────
10-Mar-26   Room Charge                       1,000            1,000
10-Mar-26   Service Charge (10%)                100            1,100
11-Mar-26   Tax Removal — Service Charge               100     1,000
              [Govt Exemption | Ref: FT#102, 10-Mar]
──────────────────────────────────────────────────────────────────────
BALANCE DUE:                                                   1,000
══════════════════════════════════════════════════════════════════════
```

**The folio correctly shows:**
- The original charge on March 10 (untouched — permanent record)
- The removal on March 11 (new entry — clearly dated and referenced)
- Net balance: 1,000 (as if Service Charge was never applicable)

---

### Step 4: Effect on Guest Ledger (Day by Day)

```
BUSINESS DATE   OPENING   ROOM REV   F&B   TAX    PAYMENTS   CLOSING   NOTES
──────────────  ────────   ────────   ───   ────   ────────   ───────   ──────────────────
10-Mar-26          0       1,000       0    100        0       1,100    Normal night posting
                                                                         (frozen after day end)

11-Mar-26       1,100          0       0    -100       0       1,000    Tax removal appears HERE
                                           ↑                             as negative tax movement
                                    Tax Removal = -100
                                    (ChargeCodeCategory='M')

EFFECT:
  March 10 snapshot: UNCHANGED — 1,100 closing. Permanent record.
  March 11 snapshot: Opens at 1,100, tax removal -100, closes at 1,000.
  March 11 Guest Ledger Summary shows: TaxRemoval = 100 (as a separate line item)

DayEndSummaryGuestLedger for March 11:
  OpeningBalance = 1,100
  TaxRemoval     = 100      ← this is why the TaxRemoval column exists in your table!
  ClosingBalance = 1,000
```

**This is exactly why `DayEndSummaryGuestLedger` has a `TaxRemoval` column.**
It was designed to capture exactly this scenario — tax removed AFTER the night it was posted.

---

### Step 5: Effect on General Ledger (GL Journal Entries)

```
ORIGINAL GL ENTRIES — March 10 Night Audit:
─────────────────────────────────────────────────────────────────────
  DR  A/R In-House Guests      1,100    (guest owes us 1,100)
  CR  Room Revenue Account     1,000    (we earned 1,000)
  CR  Service Charge Payable     100    (we OWE government 100)

These are POSTED and CLOSED. Cannot change March 10 GL entries.

ADJUSTMENT GL ENTRIES — March 11 (Tax Removal):
─────────────────────────────────────────────────────────────────────
  DR  Service Charge Payable     100    (we no longer owe government this 100)
  CR  A/R In-House Guests        100    (guest owes us 100 less)

NET EFFECT ON GL ACCOUNTS:
  A/R In-House Guests:        1,100 - 100 = 1,000  ← correct, guest owes 1,000
  Room Revenue Account:       1,000               ← unchanged, revenue stands
  Service Charge Payable:       100 - 100 = 0     ← zero, not payable to govt

WHY ROOM REVENUE IS NOT TOUCHED:
  The room charge of 1,000 is REAL revenue — the room was occupied.
  Only the SERVICE CHARGE is being reversed — the government tax exemption.
  Revenue account stays at 1,000.
  Only the liability account (Service Charge Payable) is reversed.
```

---

### Step 6: How the GL Adjustment SP Gets Triggered

```
After Tax Removal is posted on FolioTransaction:
  → A GL Posting SP is called (DayEnd_GL_ pattern or a new TaxAdjustment_GL_Post SP)
  → This SP reads the FolioTransaction where ChargeCodeCategory = 'M' AND IsVoided = 0
    AND BusinessDate = @CurrentBusinessDate
  → Posts to eFinancials_Accounting:
      INSERT AccTxnDetails:
        Row 1: acccode = Service Charge Payable account, drcr = 'D', accamount = 100
               modname = 'H', narration = 'Tax Removal — Govt Exemption | Ref FT#102'
        Row 2: acccode = A/R In-House Guests (INH), drcr = 'C', accamount = 100
               modname = 'H', narration = 'Tax Removal — Govt Exemption | Ref FT#102'
```

**This narration pattern is what the reconciliation script will use to identify it.**
In your reference SQL, this would fall under the `Rebates` or potentially a new `TaxRemoval` category — depending on how the GL narration is written.

---

### Step 7: Reconciliation After Tax Removal

```
DayEndSummaryGuestLedger for March 11:
  TaxRemoval = 100

GL AccTxnDetails for March 11:
  Service Charge Payable DR 100  (via tax removal SP)
  A/R In-House Guests    CR 100  (reduces the INH account)

Reconciliation Script Result for March 11:
  GL Side  — INH account movement for March 11: -100  (CR reduces A/R)
  FO Side  — TaxRemoval in DayEndSummaryGuestLedger: -100
  DIFF = 0  ✓  BALANCED
```

**The reconciliation stays clean because:**
1. FolioTransaction has the tax removal as a 'C' (Credit) row
2. DayEndSummaryGuestLedger.TaxRemoval captures it on March 11
3. GL has a matching entry on March 11
4. The diff script compares GL vs FO for March 11 and finds 0 difference

---

## Part 4: Full Tracing Chain for the Scenario

```
TRACE: "What happened to the Service Charge from March 10?"

STEP 1: Find all transactions related to March 10 Service Charge
SELECT *
FROM FolioTransaction
WHERE RootTransactionId = 101  -- the original room charge
   OR FolioTransactionId = 101

Returns:
  #101  10-Mar  R  D  1000  Room Charge                     Root=NULL
  #102  10-Mar  T  D   100  Service Charge                  Root=101, Parent=101
  #201  11-Mar  M  C   100  Tax Removal [Govt Exemption]    Root=101, Parent=102

STEP 2: Understand the chain:
  #101 (Room Charge DR 1000)
    └─ #102 (Service Charge DR 100) ← posted BY night audit, linked TO #101
         └─ #201 (Tax Removal CR 100) ← reversed BY manager, linked TO #102

STEP 3: Net effect on balance:
  #101:  +1000 (DR)
  #102:  + 100 (DR)
  #201:  - 100 (CR)  ← cancels #102
  NET:   +1000

STEP 4: GL trace (what went to eFinancials_Accounting):
  March 10: Room Revenue CR 1000, Service Charge Payable CR 100, A/R DR 1100
  March 11: Service Charge Payable DR 100, A/R CR 100
  NET GL:   Room Revenue 1000, Service Charge Payable 0, A/R 1000  ✓
```

---

## Part 5: What Happens at Checkout (March 11 or 12)

```
Guest at front desk:
  Total due = 1,000 (room charge net of service charge)

Options:
  Option A: Cash payment
    INSERT FolioTransaction: DRCR='C', Amount=1000, Category='P'
    FolioBalance → 0
    FolioHeader.Status → 'S' (Settled)
    InvoiceNo → generated

  Option B: City Ledger (government direct billing)
    INSERT FolioTransaction: DRCR='C', Amount=1000, Category='P', PaymentMode='CityLedger'
    This transfers the balance to City Ledger (A/R Corporate)
    FolioBalance → 0
    Company account in City Ledger → + 1,000 (they now owe the hotel)

GL entry at checkout (Option B):
  DR  A/R City Ledger (Company)   1,000   (company owes us)
  CR  A/R In-House Guests         1,000   (guest is no longer in-house)
```

---

## Part 6: Summary — The Complete Rules for This Model

```
RESERVATION → FOLIO → TRANSACTION RULES:
─────────────────────────────────────────────────────────────────────────────
1. One Reservation can have multiple FolioHeaders (split billing)
2. FolioHeader follows the guest if room changes (RoomId updated, transactions stay)
3. FolioTransaction: Amount always positive, DRCR always 'D' or 'C'
4. TAX is always a separate FolioTransaction row (Category='T')
   with ParentTransactionId pointing to the charge it belongs to
5. Tax Removal is a new row (Category='M', DRCR='C') posted on CURRENT date
   Never backdate. The closed business date is immutable.
6. Transfer = two rows (Category='X'), LinkedTransactionId links them both ways
7. Edit/Void = never update. Void original + insert reversal + insert correction.
8. FolioBalance is always CurrentBalance = SUM(D) - SUM(C) where IsVoided=0
9. FolioNightlySnapshot is written ONCE at night audit. Never updated. Frozen.
10. DayEndSummaryGuestLedger.TaxRemoval captures all 'M' category postings for that date.
    This is what reconciles to the GL tax adjustment entry.

GL RECONCILIATION RULES:
─────────────────────────────────────────────────────────────────────────────
Original posting (night of charge):
  DR  A/R In-House (INH)
  CR  Revenue Account (Room/FnB/Other)
  CR  Tax Payable Account (per tax type)

Tax Removal (day it is removed):
  DR  Tax Payable Account (reversal)
  CR  A/R In-House (INH)

Result:
  A/R In-House = net of all DRs and CRs = matches FolioBalance total
  Revenue Account = net revenue (unchanged by tax removal)
  Tax Payable = only the tax actually owed to government (net of removals)
```

---

*File: 22_Complete_Reservation_Folio_Posting_Model_And_Tax_Removal.md*
*Created: 2026-03-13*
*Project: Scienter Hotel ERP — Guest Ledger Module*
