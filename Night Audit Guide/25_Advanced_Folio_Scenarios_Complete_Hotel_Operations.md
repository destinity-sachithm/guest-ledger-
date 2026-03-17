# 25 — Advanced Folio Scenarios: Every Complex Hotel Operation Explained

> Clean modern design — no dependency on current system.
> Every scenario: advance folio, room moves, charge transfers, edits after night audit,
> stay amendments, tax handling, voids, refunds, dummy rooms, packages, FX payments.
> Each scenario: table rows shown, DR/CR shown, GL shown.

---

## Master Table: All Scenarios Covered

```
#   SCENARIO                              TYPE
──  ────────────────────────────────────  ──────────────────────────
01  Advance Folio (Pro-forma Invoice)     Pre-arrival billing
02  Room Move (Physical Room Change)      Operational change
03  Folio Split (One Guest, Two Folios)   Billing separation
04  Folio-to-Folio Charge Transfer        Move specific charge
05  Room Charge Discount / Negotiation    Rate adjustment
06  Edit a Folio Charge (same day)        Correction before audit
07  Edit a Night Charge (after day end)   Correction after closed date
08  Stay Amendment — Early Departure      Shortens stay
09  Stay Amendment — Extension            Lengthens stay
10  Stay Amendment — Room Upgrade         Better room mid-stay
11  Tax Removal / Exemption               Government / NGO clients
12  Void an Entire Folio                  Cancel all charges
13  Refund to Guest                       Money back to guest
14  Group Booking + Master Folio          Conference / tour groups
15  Dummy Room (Revenue Parking)          Charges without a room guest
16  Package Rate Handling                 Inclusive F&B / spa
17  Split Payment (Multiple Methods)      Cash + Card + City Ledger
18  Foreign Currency Payment              FX rate, gain/loss
19  Inclusive Tax vs Exclusive Tax        Extract vs Add-on tax
20  Complimentary Room                    Zero-rate stay, revenue impact
```

---

## The FolioTransaction Category Master Reference

```
CATEGORY  NAME                 DR/CR   DESCRIPTION
────────  ───────────────────  ──────  ────────────────────────────────────────────────
R         Room Revenue         D       Nightly room charge
F         F&B Revenue          D       Restaurant, bar, room service
O         Other Revenue        D       Laundry, spa, minibar, telephone, activities
T         Tax                  D       Government tax (VAT, service charge, levy)
J         Rebate/Allowance     C       Service recovery, management comp, adjustment
K         Discount             C       Rate discount (percentage or fixed amount)
P         Payment              C       Cash, card, bank transfer at settlement
A         Advance Deposit      C       Pre-arrival deposit (reduces balance owed)
M         Tax Removal          C       Tax exemption reversal
X         Transfer Out         C       Charge leaving this folio
Y         Transfer In          D       Charge arriving on this folio
N         Package Credit       C       Offset for included-in-package items
Q         Refund               D       Money returned to guest (reverses payment)
Z         Complimentary        C       Zero-rate offset (comp room revenue reversal)
```

---

## Scenario 01: Advance Folio (Pro-forma Invoice / Pre-payment)

### What Is It?

A company books 10 rooms for a conference. They want ONE invoice BEFORE the event so they can raise a purchase order and pay in advance. The charges haven't happened yet.

```
TIMELINE:
  March 01  — Reservation made for March 20–22 (2 nights, 10 rooms)
  March 05  — Company requests pro-forma invoice for LKR 500,000
  March 05  — Company pays LKR 500,000 by bank transfer (ADVANCE)
  March 20  — Group arrives, actual charges posted
  March 22  — Group checks out, actual charges reconciled against advance
```

### Tables Involved

```
NEW TABLE NEEDED: AdvanceInvoice
────────────────────────────────────────────────────────────────────────
AdvanceInvoiceId    INT PK
PropertyId          INT FK
GroupId             INT FK      (or ReservationId for single reservation)
CompanyId           INT FK
InvoiceNo           VARCHAR     e.g. "PI-2026-00145"
InvoiceDate         DATE
EstimatedAmount     DECIMAL(18,2)
PaidAmount          DECIMAL(18,2)
Status              CHAR(1)     P=Pending, PA=PartiallyPaid, F=FullyPaid,
                                R=Reconciled, X=Cancelled
CreatedByUserId     INT FK
```

```
NEW TABLE NEEDED: AdvanceInvoicePayment
────────────────────────────────────────────────────────────────────────
AdvanceInvoicePaymentId  INT PK
AdvanceInvoiceId         INT FK
PaymentDate              DATE
Amount                   DECIMAL(18,2)
PaymentMethod            VARCHAR
ReferenceNo              VARCHAR     (bank wire ref, cheque no)
GLPosted                 BIT
```

### Transaction Flow

```
MARCH 05 — Pro-forma invoice created, payment received:

  AdvanceInvoice row: Amount=500,000, Status=F (fully paid)
  AdvanceInvoicePayment row: 500,000 BANK_TRANSFER

  GL Entry:
    DR  Bank / Cash Account       500,000  (money received)
    CR  Advance Billing Liability  500,000  (we owe delivery of service)

MARCH 20-22 — Actual charges posted during stay:

  FolioTransaction rows posted normally (room charges, F&B, tax)

  FolioBalance grows as charges accumulate

MARCH 22 — Checkout: reconcile advance against actual charges

  Actual total: 487,500
  Advance paid: 500,000
  Overpayment:   12,500  ← refund OR credit note to company

  FolioTransaction CR 487,500 Category='A' (Advance applied to folio)
  FolioTransaction DR  12,500 Category='Q' (Refund of excess to company)

  GL Entry at reconciliation:
    DR  Advance Billing Liability  500,000  (liability fulfilled)
    CR  A/R In-House Guests        487,500  (charges settled)
    CR  Bank Account                12,500  (excess refunded)

  AdvanceInvoice.Status = 'R' (Reconciled)
```

---

## Scenario 02: Room Move (Physical Room Change Mid-Stay)

### What Is It?

Guest in Room 101 complains about noise. Manager moves them to Room 205 on Day 3.

```
RULE: The FOLIO stays the same. Only the Room pointer changes.
      All historical transactions remain on the same FolioHeader.
      Future night charges post to same folio but reference new room.
```

### What Changes in the Tables

```
FolioHeader:
  BEFORE: RoomId = 101  OriginalRoomId = 101
  AFTER:  RoomId = 205  OriginalRoomId = 101  ← OriginalRoomId NEVER changes

ReservationHeader:
  BEFORE: RoomId = 101
  AFTER:  RoomId = 205

Room (both rooms need status update):
  Room 101: Status = 'DIRTY' → housekeeping cleans
  Room 205: Status = 'OCCUPIED'

ReservationRoomRate (if room type changes → rate changes):
  Existing rows for dates 1-2: keep old rate (Room 101 rate)
  New/updated rows for dates 3+: new rate (Room 205 rate if different type)

RoomMoveLog (NEW TABLE — audit trail):
  RoomMoveLogId   INT PK
  ReservationId   INT FK
  FolioHeaderId   INT FK
  FromRoomId      INT FK
  ToRoomId        INT FK
  MoveDate        DATE
  MoveTime        DATETIME
  Reason          VARCHAR      (GUEST_REQUEST, MAINTENANCE, UPGRADE, DOWNGRADE)
  ApprovedByUserId INT FK
  MovedByUserId   INT FK
```

### FolioTransaction — Nothing Changes

```
Night 1 charges:  BusinessDate=Mar-10, RoomId reference=101 (via FolioHeader at that time)
Night 2 charges:  BusinessDate=Mar-11, RoomId reference=101
Night 3 charges:  BusinessDate=Mar-12, RoomId reference=205  ← new room

The transaction rows carry their own snapshot of what was true when posted.
Query uses: FolioTransaction.PostedOn to determine which room was current.
Or: JOIN RoomMoveLog to know which room was assigned on which date.
```

---

## Scenario 03: Folio Split (One Guest, Multiple Folios)

### What Is It?

A guest wants personal charges (minibar, telephone) on Folio 1 and room charge on Folio 2 (to bill to company).

```
ONE RESERVATION → MULTIPLE FolioHeader rows

FolioHeader #1: FolioNo=1, Status=O  ← personal charges go here
FolioHeader #2: FolioNo=2, Status=O, CompanyId=XYZ  ← room + F&B go here

Each folio settled independently:
  Folio 1: Guest pays cash
  Folio 2: Goes to City Ledger (company pays)

FolioBalance: ONE ROW PER FOLIO (not per reservation)
```

### SP Logic for Split

```sql
-- At check-in, system creates Folio 1 by default
-- When guest requests split:

CREATE PROCEDURE Folio_Split_Create
    @OriginalFolioHeaderId  INT,
    @NewFolioGuestName      VARCHAR(100),
    @NewFolioCompanyId      INT = NULL
AS
BEGIN
    -- Create the new folio
    INSERT INTO FolioHeader (ReservationId, PropertyId, RoomId, FolioNo,
                              FolioGuestName, CompanyId, Status, IsLocked)
    SELECT ReservationId, PropertyId, RoomId,
           (SELECT MAX(FolioNo)+1 FROM FolioHeader WHERE ReservationId = fh.ReservationId),
           @NewFolioGuestName, @NewFolioCompanyId, 'O', 0
    FROM FolioHeader fh WHERE FolioHeaderId = @OriginalFolioHeaderId;

    -- Create FolioBalance for new folio (starts at 0)
    INSERT INTO FolioBalance (FolioHeaderId, CurrentBalance, LastUpdatedOn)
    VALUES (SCOPE_IDENTITY(), 0, GETDATE());
END
```

---

## Scenario 04: Folio-to-Folio Charge Transfer

### What Is It?

After posting, a restaurant charge needs to move from Folio 1 (guest personal) to Folio 2 (company folio). Or: a charge from Room 101 needs to move to Room 102 (group transfer).

```
RULE: Two rows created. Linked via LinkedTransactionId.
  Source folio: Transfer OUT (Category='X', DRCR='C') — reduces source balance
  Target folio: Transfer IN  (Category='Y', DRCR='D') — increases target balance
```

### FolioTransaction Rows

```
BEFORE TRANSFER:
  FolioHeader #1 (personal):  Balance = 45,000  (includes F&B charge of 8,500)
  FolioHeader #2 (company):   Balance = 75,000

POST TRANSFER of 8,500 F&B charge:

  INSERT FolioTransaction (Transfer OUT on Folio 1):
    FolioHeaderId = 1
    Category = 'X'
    DRCR = 'C'
    Amount = 8,500
    Description = 'Transfer to Folio 2 — F&B charge'
    LinkedTransactionId = NULL  ← filled in after both rows inserted

  INSERT FolioTransaction (Transfer IN on Folio 2):
    FolioHeaderId = 2
    Category = 'Y'
    DRCR = 'D'
    Amount = 8,500
    Description = 'Transfer from Folio 1 — F&B charge'
    LinkedTransactionId = NULL  ← filled in after both rows inserted

  UPDATE both rows: set LinkedTransactionId to point to each other
    OUT row: LinkedTransactionId = IN row ID
    IN row:  LinkedTransactionId = OUT row ID

AFTER TRANSFER:
  FolioHeader #1 (personal):  Balance = 36,500  (8,500 moved out)
  FolioHeader #2 (company):   Balance = 83,500  (8,500 moved in)

GL EFFECT:
  No GL entry! Transfer is within the same GL control account (A/R In-House Guests).
  Only the subsidiary ledger (folio) changes.
  Total A/R In-House Guests remains the same.
```

---

## Scenario 05: Room Charge Discount / Rate Negotiation

### Types of Discount

```
TYPE                    EXAMPLE                   HOW POSTED
──────────────────────  ────────────────────────  ────────────────────────────────
Rate Override           Rack 10,000 → Corp 7,500  Never show in folio — rate stored
                                                  as 7,500 in ReservationRoomRate.
                                                  No discount row in FolioTransaction.

Percentage Discount     10% off total stay        CR row Category='K', linked to each
on top of rate                                    room charge via ParentTransactionId

Fixed Amount Discount   LKR 500 off tonight       CR row Category='K', Amount=500,
                                                  ParentTransactionId = room charge ID

Complimentary Night     Manager comps one night   CR row Category='Z', Amount=full rate,
                                                  ParentTransactionId = room charge ID
                                                  (revenue POSTED but then OFFSET)
                                                  GL: Revenue still shows, Comp offset shown
                                                  separately in P&L

Management Allowance    Service recovery 2,000    CR row Category='J', Amount=2,000
(after complaint)                                 Reason code required (from lookup table)
```

### FolioTransaction Rows for Percentage Discount

```
SETUP: Room charge 10,000 + tax 1,500. Manager gives 15% room discount.

Row #101: DR  10,000  Category='R'   Room Charge
Row #102: DR   1,500  Category='T'   Service Tax 15%  ParentId=#101
Row #103: CR   1,500  Category='K'   Discount 15%     ParentId=#101
           (discount is on the ROOM amount only, not on the tax)

Net Room Charge = 10,000 - 1,500 = 8,500
Tax remains on original 10,000 (tax is on gross rate, not discounted rate)
  → This depends on tax law. Some jurisdictions tax the DISCOUNTED rate.
  → If tax on discounted: also post Tax Adjustment CR linking to #102

FolioBalance = 10,000 + 1,500 - 1,500 = 10,000

NEW TABLE: DiscountReason (lookup)
  DiscountReasonId, ReasonCode, ReasonText, RequiresApproval, MaxAmountPerNight
```

---

## Scenario 06: Edit a Folio Charge (Same Business Day — Before Night Audit)

### Rule

```
NEVER update the original row.
NEVER delete rows.
Pattern: Void original → Post reversal (CR) → Post corrected (DR)
```

### FolioTransaction Rows

```
ORIGINAL POSTING (wrong amount — spa posted as 5,000 instead of 3,500):

  Row #200: DR 5,000  Category='O'  Spa Treatment  (WRONG AMOUNT)

CORRECTION:

  Step 1: Void original
    UPDATE FolioTransaction SET IsVoided=1, VoidedByUserId=@UserId
    WHERE FolioTransactionId = 200

  Step 2: Insert reversal
    Row #201: CR 5,000  Category='O'  VOID: Spa Treatment  IsVoided=0
              ParentTransactionId=200, RootTransactionId=200

  Step 3: Insert corrected amount
    Row #202: DR 3,500  Category='O'  Spa Treatment (Corrected)
              ParentTransactionId=200, RootTransactionId=200

RESULT:
  Row #200: DR 5,000  IsVoided=1  ← excluded from balance calc
  Row #201: CR 5,000  IsVoided=0  ← reversal (nets to zero for #200)
  Row #202: DR 3,500  IsVoided=0  ← corrected amount

  Net = -5,000 + 3,500 = -1,500  (but #200 is voided so excluded)
  Actual net = -5,000(reversal) + 3,500(corrected) = -1,500 correction
  FolioBalance before: 5,000
  FolioBalance after: 3,500  ✓

CLEAN FOLIO VIEW (what guest sees):
  Shows only #202: Spa Treatment 3,500

AUDIT VIEW (what accountant sees):
  Shows #200 (struck through), #201, #202 — full trail
```

---

## Scenario 07: Edit a Night Charge After Day End (Closed Date)

### Why Is This Different?

```
The night audit has already run. FolioNightlySnapshot for March 10 is FROZEN.
DayEndSummaryGuestLedger for March 10 is FROZEN.
GL entries for March 10 are already in eFinancials.

RULE: Cannot change the past. Adjustment posts on CURRENT date (March 11).
      The snapshot for March 10 shows the original posted amount — CORRECT
      (it shows what was reported that night, which is the truth at that time).
      The adjustment appears on March 11's snapshot and summary.
```

### Adjustment for Wrong Room Rate (Posted 10,000, Should Be 8,500)

```
ORIGINAL on March 10 (closed, cannot touch):
  Row #101: DR 10,000  Category='R'  Room Charge  BusinessDate=Mar-10  ← LOCKED

ADJUSTMENT posted on March 11 (current date):

  Step 1: Post reversal of original amount
    Row #301: CR 10,000  Category='R'  Rate Adjustment — Reversal  BusinessDate=Mar-11
              ParentTransactionId=#101, RootTransactionId=#101

  Step 2: Post correct amount
    Row #302: DR  8,500  Category='R'  Rate Adjustment — Corrected  BusinessDate=Mar-11
              ParentTransactionId=#101, RootTransactionId=#101

  Net effect on FOLIO:  -10,000 + 8,500 = -1,500  (balance reduced by 1,500)
  FolioBalance: updated immediately

EFFECT ON GUEST LEDGER:
  March 10 snapshot: shows RoomRevenue = 10,000  ← FROZEN, historical truth
  March 11 snapshot: shows RoomRevenue = 8,500 - 10,000 = -1,500  ← net adjustment

  DayEndSummaryGuestLedger March 11: RoomRevenue includes the -1,500 adjustment

EFFECT ON GL:
  March 10 GL entries: unchanged (posted 10,000)
  March 11 GL adjustment:
    DR  Room Revenue Account   10,000  (reversal of over-posted revenue)
    CR  Room Revenue Account    8,500  (correct revenue)
    Net: DR 1,500 — reduces room revenue
    And: DR A/R In-House        8,500  CR A/R In-House 10,000
    Net: CR 1,500 — reduces what guest owes

AUDIT TABLE: PostDateAdjustmentLog (new — track all backdated adjustments)
  AdjustmentLogId, PropertyId, AdjustedBusinessDate, PostedOnDate,
  OriginalTransactionId, ReversalTransactionId, CorrectionTransactionId,
  AdjustmentReason, ApprovedByUserId, PostedByUserId
```

---

## Scenario 08: Stay Amendment — Early Departure

### What Happens

```
Guest booked March 10–17 (7 nights). Checks out March 14 (4 nights).
Early departure fee: 1 night penalty per hotel policy.

CHANGES:
  ReservationHeader.DepartureDate: Mar-17 → Mar-14
  ReservationHeader.NoOfNights: 7 → 4

  ReservationRoomRate rows:
    Mar-10, Mar-11, Mar-12, Mar-13 → KEEP (stay happened)
    Mar-14, Mar-15, Mar-16 → DELETE (cancelled nights — soft delete, IsActive=0)

  Early departure fee:
    FolioTransaction DR — Category='O', Amount=1 night rate
    Description = 'Early Departure Fee — Policy'

  If future night charges already posted (system posted tomorrow's charge early):
    Void those rows
    GL reversal for over-posted revenue

CHECKOUT:
  Normal settlement flow (Scenario 17 or City Ledger)
```

---

## Scenario 09: Stay Amendment — Extension / Late Checkout

```
EXTENSION (extra nights):
  ReservationHeader.DepartureDate extended
  ReservationHeader.NoOfNights updated
  NEW ReservationRoomRate rows added for extra nights
  Night audit will pick them up automatically

LATE CHECKOUT:
  Guest checks out at 3pm instead of 11am.
  Late checkout fee (half day rate) charged.
  FolioTransaction DR — Category='O', Amount=half-day rate
  No changes to ReservationRoomRate (same night already posted)
  ReservationHeader.ActualDepartureDate = 3pm timestamp

OVERSTAY (not agreed, just didn't leave):
  Night audit picks up reservation still INHOUSE
  Posts room charge for extra night automatically
  Front desk notified — high priority flag
```

---

## Scenario 10: Room Upgrade Mid-Stay

```
Guest in Standard (Room 101, rate 8,000/night) upgraded to Deluxe (Room 205, rate 12,000/night)
on Night 3 of a 5-night stay.

WHAT CHANGES:
  FolioHeader.RoomId: 101 → 205
  ReservationHeader.RoomId: 101 → 205
  ReservationHeader.RoomTypeId: STD → DLX
  RoomMoveLog: new row recording the move

  ReservationRoomRate:
    Nights 1-2 (already posted): keep at 8,000 — DO NOT CHANGE HISTORY
    Nights 3-5 (future/current): update or replace rows with 12,000

  If Upgrade is complimentary:
    ReservationRoomRate for nights 3-5: rate stays at 8,000
    (guest pays standard rate even though in deluxe room)
    RoomMoveLog.Reason = 'COMPLIMENTARY_UPGRADE'

  If Upgrade is charged at new rate:
    ReservationRoomRate for nights 3-5: rate = 12,000
    Night audit posts 12,000 from Night 3 onward

UPGRADE DIFFERENTIAL (partial charge):
  Some hotels charge only the difference.
  ReservationRoomRate for nights 3-5: rate = 4,000 (differential only)
  Description in FolioTransaction: 'Upgrade Supplement — Standard to Deluxe'
```

---

## Scenario 11: Tax Removal / Exemption (Deep Dive)

### Four Types of Tax Exemption

```
TYPE                        TIMING              HOW HANDLED
──────────────────────────  ──────────────────  ────────────────────────────────────────
1. Pre-arrival exemption    Before check-in     Set GuestProfile.TaxExempt=1 or
   (known govt client)                          Company.TaxExempt=1
                                                Night audit skips tax posting for this folio
                                                No tax rows created at all

2. At check-in              Day of arrival      Mark FolioHeader.IsTaxExempt=1
   (exemption letter shown)                     Night audit checks this flag

3. Same-day exemption       During stay,        Category='M' CR row posted same day
   (day not yet closed)     before night audit  Links via ParentTransactionId to tax row
                                                FolioBalance reduced same day

4. After day end            Closed date's tax   Category='M' CR row on CURRENT date
   (retroactive)            must be reversed    FolioNightlySnapshot for past date: UNCHANGED
                                                Adjustment visible on current date only
```

### Pre-Arrival Exemption Flow

```sql
-- FolioHeader has exemption flag
ALTER TABLE FolioHeader ADD
    IsTaxExempt        BIT         NOT NULL DEFAULT 0,
    TaxExemptionRef    VARCHAR(50) NULL,    -- govt letter number
    TaxExemptionType   VARCHAR(20) NULL,    -- GOVERNMENT, NGO, DIPLOMATIC, HOTEL_COMP
    TaxExemptApprovedBy INT        NULL REFERENCES Users(UserId);

-- Night audit SP checks flag:
IF EXISTS (SELECT 1 FROM FolioHeader WHERE FolioHeaderId = @FolioHeaderId AND IsTaxExempt = 1)
BEGIN
    -- Post room charge only — NO TAX ROWS
    INSERT FolioTransaction (Category='R', DRCR='D', Amount=@RoomRate, ...)
    -- TaxProfileId ignored for this folio
END
ELSE
BEGIN
    -- Normal posting: room charge + tax rows
    INSERT FolioTransaction (Category='R', ...)
    -- Then loop through TaxProfileDetail and post each tax
    INSERT FolioTransaction (Category='T', ParentTransactionId=@RoomChargeId, ...)
END
```

### Retroactive Tax Removal (Multiple Tax Types)

```
SCENARIO: Guest had both VAT (12%) and Service Charge (9%) posted on March 10.
          March 11 — exemption letter presented, both taxes must be removed.

ORIGINAL ROWS (March 10, closed):
  #101: DR 10,000  Category='R'  Room Charge
  #102: DR  1,200  Category='T'  VAT 12%          ParentId=#101
  #103: DR    900  Category='T'  Service Charge 9% ParentId=#101

TAX REMOVAL ON MARCH 11:
  #201: CR  1,200  Category='M'  Tax Removal — VAT         ParentId=#102  BusinessDate=Mar-11
  #202: CR    900  Category='M'  Tax Removal — Srv Charge  ParentId=#103  BusinessDate=Mar-11

FolioTransactionTax rows for #201 and #202:
  TaxTypeId=VAT,  TaxAmount=1,200, DRCR='C'
  TaxTypeId=SVC,  TaxAmount=900,   DRCR='C'

FolioBalance: 10,000 + 1,200 + 900 - 1,200 - 900 = 10,000  ✓

DayEndSummaryGuestLedger March 11:
  TaxRemoval = 2,100  (total tax reversed today)

GL March 11:
  DR  VAT Payable          1,200  (reduce govt liability)
  DR  Svc Charge Payable     900  (reduce govt liability)
  CR  A/R In-House Guests  2,100  (reduce what guest owes)
```

---

## Scenario 12: Void an Entire Folio

### When Does This Happen?

```
- Duplicate folio created by mistake
- No-show reservation that got a folio opened
- Test reservation in production
- Entire stay cancelled after check-in (rare — medical emergency etc.)
```

### SP Logic

```sql
CREATE PROCEDURE Folio_Void_Complete
    @FolioHeaderId   INT,
    @VoidReason      VARCHAR(200),
    @ApprovedByUserId INT
AS
BEGIN
    SET NOCOUNT ON;
    BEGIN TRANSACTION;

    -- 1. Check folio has no settled transactions
    IF EXISTS (
        SELECT 1 FROM FolioTransaction
        WHERE FolioHeaderId = @FolioHeaderId
          AND ChargeCodeCategory = 'P'  -- real payment already received
          AND IsVoided = 0
    )
    BEGIN
        ROLLBACK;
        RAISERROR('Cannot void folio with settled payments. Refund first.', 16, 1);
        RETURN;
    END

    -- 2. For every unvoided DR transaction, post a matching CR reversal
    INSERT INTO FolioTransaction (
        FolioHeaderId, BusinessDate, TransactionDate,
        ChargeCodeId, ChargeCodeCategory,
        DRCR, Amount, Description,
        IsVoided, ParentTransactionId, RootTransactionId,
        PostedByUserId, PostedOn
    )
    SELECT
        FolioHeaderId, CAST(GETDATE() AS DATE), GETDATE(),
        ChargeCodeId, ChargeCodeCategory,
        'C',           -- reverse direction
        Amount,
        'VOID FOLIO: ' + Description,
        0,
        FolioTransactionId,  -- ParentId = the row being reversed
        COALESCE(RootTransactionId, FolioTransactionId),
        @ApprovedByUserId, GETDATE()
    FROM FolioTransaction
    WHERE FolioHeaderId = @FolioHeaderId
      AND DRCR = 'D'           -- only reverse DR rows (charges)
      AND IsVoided = 0;

    -- 3. Mark all original transactions as voided
    UPDATE FolioTransaction
    SET IsVoided = 1, VoidedByUserId = @ApprovedByUserId
    WHERE FolioHeaderId = @FolioHeaderId
      AND DRCR = 'D'
      AND IsVoided = 0;

    -- 4. Zero out FolioBalance
    UPDATE FolioBalance SET CurrentBalance = 0 WHERE FolioHeaderId = @FolioHeaderId;

    -- 5. Close folio as Voided
    UPDATE FolioHeader
    SET Status = 'V',
        VoidReason = @VoidReason,
        VoidedByUserId = @ApprovedByUserId,
        VoidedOn = GETDATE()
    WHERE FolioHeaderId = @FolioHeaderId;

    -- 6. GL reversal entries posted (reverse all revenue)
    -- [GL_Post_FolioVoid SP called here]

    COMMIT TRANSACTION;
END
```

---

## Scenario 13: Refund to Guest

### Types of Refund

```
TYPE                        EXAMPLE                         HOW POSTED
──────────────────────────  ──────────────────────────────  ────────────────────────────────
Credit Balance Refund       Guest paid 50,000, bill 45,000  FolioTransaction DR Category='Q'
                            Return 5,000 overpayment        Amount=5,000, PaymentMethod=CASH

Cancelled Stay Refund       Guest cancels, advance paid     CancelAdvanceDeposit SP:
                            100,000 — refund per policy       AdvanceDeposit.Status=REFUNDED
                                                              FolioTransaction DR 80,000 Q
                                                              (if 20% cancellation fee kept)
                                                              GL: DR Adv.Dep.Liability 100,000
                                                                  CR Cash 80,000
                                                                  CR Cancellation Revenue 20,000

Service Issue Refund        Guest demands money back for    Management Allowance CR Category='J'
                            bad experience                  (reduces bill, not a cash payment)
                            OR actual cash back             If actual cash: FolioTransaction DR Q
```

### FolioTransaction for Refund (Cash Back)

```
DRCR = 'D'  (Debit — refund INCREASES the balance, i.e. hotel owes guest money)
Category = 'Q'
Amount = refund amount
PaymentMethod = CASH / BANK_TRANSFER

After posting refund:
  FolioBalance = original balance + refund amount = NEGATIVE
  (negative means hotel owes guest — credit balance)

This triggers the CREDIT BALANCE flag on In-House List ⚠
Front desk must physically return the money and record it.

GL:
  DR  A/R In-House Guests    (increases A/R — hotel now "owes" through ledger)
  CR  Cash / Bank Account    (money leaves hotel)
```

---

## Scenario 14: Group Booking and Master Folio

### Structure

```mermaid
flowchart TD
    GR["GroupReservation\n'ABC Conference'\nGroupCode: GRP-001\nCompanyId: Ministry"]

    R1["Reservation\nRoom 101\nGuest: Smith"]
    R2["Reservation\nRoom 102\nGuest: Jones"]
    R3["Reservation\nRoom 103\nGuest: Brown"]
    RM["Reservation\nDUMMY ROOM (Master)\nGroup Master Folio"]

    F1["Folio 1A\nPersonal charges\n(Smith pays cash)"]
    F1B["Folio 1B\nRoom + F&B\n→ Master Folio"]
    F2["Folio 2A\nAll charges\n→ Master Folio"]
    F3["Folio 3A\nAll charges\n→ Master Folio"]
    FM["MASTER FOLIO\nAll group charges\nCompany = Ministry\nCity Ledger at checkout"]

    GR --> R1 & R2 & R3 & RM
    R1 --> F1 & F1B
    R2 --> F2
    R3 --> F3
    RM --> FM
    F1B & F2 & F3 -->|"Folio-to-Folio\nTransfer at checkout"| FM
```

### Master Folio Flow

```
1. Night audit posts room charges to individual folios (101, 102, 103)
2. At each guest's checkout: charges transferred to Master Folio
   → FolioTransaction CR (Transfer Out) on individual folio
   → FolioTransaction DR (Transfer In) on Master Folio
   → Individual folio Balance → 0, Status → 'S'
3. Master folio accumulates ALL group charges
4. Group master checks out last — Master Folio settled to City Ledger
5. Ministry of Finance pays one invoice for the whole group

TABLES:
  GroupReservation.MasterFolioHeaderId → points to the Master Folio
  FolioHeader.IsGroupMaster = 1 for the master folio
  FolioHeader.GroupId = GroupReservation.GroupId for all folios in group
```

---

## Scenario 15: Dummy Room (Revenue Parking / Virtual Folio)

### What Is a Dummy Room?

```
A dummy room is a VIRTUAL room — it doesn't physically exist.
It has a Room record but is never assigned to a real guest for sleeping.

USES:
  DM01  GROUP MASTER    Group charges consolidated before company settles
  DM02  ADVANCE BILLING Pre-arrival folio for advance invoice
  DM03  HOUSE USE       Hotel's own consumption (staff meals, events)
  DM04  COMPLIMENTARY   Comp rooms tracked for revenue reporting
  DM05  OWNER'S ROOM    Owner's suite — revenue tracked but not collected
  DM06  CITY LEDGER HUB Overflow for complex corporate billing

Room table:
  RoomNo = 'DM01'
  IsDummy = 1
  DummyRoomType = 'GROUP_MASTER' / 'ADVANCE_BILLING' / 'HOUSE_USE' / 'COMP'
```

### House Use Example

```
Hotel hosts staff party in ballroom. F&B charged to hotel's own account.

FolioHeader: RoomId = DM03 (House Use dummy)
             GuestName = 'HOUSE USE — Staff Party March 2026'
             CompanyId = NULL

FolioTransaction:
  DR 45,000  Category='F'  F&B — Staff Party
  DR  5,400  Category='T'  VAT 12%
  DR  4,050  Category='T'  Service Charge 9%

Settlement:
  CR 54,450  Category='P'  House Use Write-off
  PaymentMethod = 'INTERNAL_WRITEOFF'

GL:
  DR  House Use Expense Account  45,000  (P&L hit — hotel's own cost)
  DR  Tax Expense                 9,450  (if taxes still payable)
  CR  A/R In-House Guests        54,450  (removes from A/R)
```

---

## Scenario 16: Package Rate Handling

### What Is a Package?

```
Guest pays "All-Inclusive" rate of 25,000/night.
Included in this: Room (15,000) + Breakfast (3,500) + Dinner (4,500) + Tax (2,000)

PROBLEM: Revenue must be split correctly for P&L:
  Room Revenue account:  15,000
  F&B Revenue account:   8,000
  Tax accounts:          2,000

SOLUTION: Package Posting = Gross rate posted + individual credits to component accounts
```

### Package FolioTransaction Rows

```
NIGHT AUDIT POSTS FOR PACKAGE GUEST:

Row #101: DR 25,000  Category='R'   Package Rate (gross)
Row #102: CR  8,000  Category='N'   Package Credit — F&B Included  ParentId=#101
Row #103: CR  2,000  Category='N'   Package Credit — Tax Included   ParentId=#101
Row #104: DR  3,500  Category='F'   Breakfast (F&B interface posts actual consumption)
Row #105: DR  4,500  Category='F'   Dinner    (F&B interface posts actual consumption)
Row #106: DR  2,000  Category='T'   Tax on package

EFFECT ON FolioBalance:
  +25,000 - 8,000 - 2,000 + 3,500 + 4,500 + 2,000 = 25,000  ✓ (guest pays package rate)

EFFECT ON DayEndSummaryGuestLedger:
  RoomRevenue: 25,000 - 8,000 - 2,000 + corrections = 15,000 (net room)
  Wait — this is complex. Better approach:

BETTER APPROACH (what modern systems do):
  ReservationRoomRate.RoomRate = 15,000 (net room only)
  PackageRate table stores component breakdown:
    RoomComp = 15,000
    FnBComp = 8,000
    TaxComp = 2,000
  Night audit posts:
    DR 15,000  Category='R'  Room Revenue
    DR  8,000  Category='F'  F&B Revenue (package F&B)
    DR  2,000  Category='T'  Tax
  Total DR = 25,000 = what guest pays

NEW TABLE: PackageRateDetail
  PackageRateDetailId
  RatePlanId          FK
  BusinessDate
  ReservationId       FK
  ComponentType       (ROOM, FNB, SPA, TAX, OTHER)
  ComponentAmount     DECIMAL(18,2)
  ChargeCodeId        FK
```

---

## Scenario 17: Split Payment (Multiple Methods)

```
Bill: LKR 245,000
Guest pays:
  Cash:        50,000
  VISA:        80,000
  Amex:        65,000
  City Ledger: 50,000  (remaining to company)

FolioTransaction rows (all CR, Category='P' or 'X'):

  #501: CR  50,000  P  CASH
  #502: CR  80,000  P  VISA       AuthCode=TXN-489201
  #503: CR  65,000  P  AMEX       AuthCode=TXN-489202
  #504: CR  50,000  X  CITY_LEDGER → CityLedgerAccount created

FolioBalance: 245,000 - 50,000 - 80,000 - 65,000 - 50,000 = 0  ✓

NEW TABLE: CardAuthorizationLog
  CardAuthLogId, FolioTransactionId FK,
  CardType, MaskedCardNo, AuthorizationCode,
  BankResponseCode, TerminalId, MerchantId,
  AuthorizedAmount, SettledAmount,
  AuthorizedAt, SettledAt
  (PCI-DSS compliance: never store full card number)

GL:
  DR  A/R In-House Guests    245,000  CR  (total guest A/R removed)
  CR  Cash/Safe Account       50,000  DR
  CR  VISA Merchant Account   80,000  DR
  CR  Amex Merchant Account   65,000  DR
  CR  City Ledger A/R         50,000  DR
```

---

## Scenario 18: Foreign Currency Payment

```
Guest: LKR bill = 245,000
Guest pays: USD 800 (exchange rate: 1 USD = 305 LKR)
USD 800 × 305 = LKR 244,000

Exchange rate difference: LKR 1,000 loss (hotel received less in LKR)

FolioTransaction rows:
  #601: CR 244,000  Category='P'  USD PAYMENT  PaymentMethod='USD'
  #602: DR   1,000  Category='O'  FX Rate Loss  (hotel absorbs the loss)
  OR
  #602: CR   1,000  Category='J'  FX Allowance  (written off as management allowance)

FolioBalance: 245,000 - 244,000 = 1,000 → adjust with #602 → 0

NEW FIELDS on FolioTransaction:
  PaymentCurrencyCode    CHAR(3)         e.g. 'USD'
  PaymentCurrencyAmount  DECIMAL(18,2)   e.g. 800.00
  ExchangeRate           DECIMAL(10,6)   e.g. 305.000000
  ExchangeGainLoss       DECIMAL(18,2)   e.g. -1000.00  (negative = loss)

NEW TABLE: ExchangeRateMaster
  ExchangeRateMasterId, PropertyId FK,
  CurrencyCode, RateDate, BuyRate, SellRate, MidRate,
  Source (CENTRAL_BANK / HOTEL_RATE), ValidFrom, ValidTo

GL:
  CR  A/R In-House Guests    245,000  (full amount removed)
  DR  USD Cash Drawer        244,000  (physical USD converted to LKR)
  DR  FX Rate Loss Account     1,000  (P&L loss on currency)
```

---

## Scenario 19: Inclusive Tax vs Exclusive Tax

```
EXCLUSIVE TAX (most common — tax added ON TOP of rate):
  Room rate: 10,000
  VAT 12%:   1,200  (12% of 10,000)
  Service Charge 9%:  900  (9% of 10,000)
  TOTAL: 12,100

  TaxType.CalculationMethod = 'EXCLUSIVE'
  FolioTransaction posts: 10,000 Room + 1,200 VAT + 900 SvcChg

INCLUSIVE TAX (tax is INSIDE the rate — must extract):
  Quoted rate: 10,000 (all inclusive)
  Extract VAT: 10,000 / 1.12 = 8,928.57 base → VAT = 1,071.43
  Extract SvcChg: 8,928.57 / 1.09 = 8,191.35 base → SvcChg = 737.22
  Net room: 8,191.35
  TOTAL: 8,191.35 + 737.22 + 1,071.43 = 10,000.00 ✓

  TaxType.CalculationMethod = 'INCLUSIVE'
  TaxType has formula: TaxAmount = Amount - (Amount / (1 + Rate))

  FolioTransaction posts:
    DR 8,191.35  Category='R'  Room Revenue (net extracted)
    DR   737.22  Category='T'  Service Charge (extracted from inclusive)
    DR 1,071.43  Category='T'  VAT (extracted from inclusive)
  TOTAL = 10,000.00 ✓

COMPOUND TAX (tax on tax — some jurisdictions):
  Room rate: 10,000
  SvcChg 9%: 900  (on room rate)
  VAT 12%: 1,308  (on room + service charge = 10,900 × 12%)

  TaxProfileDetail has: ApplyOnBase = 'RATE' or 'RATE_PLUS_PRIOR_TAX'
  System calculates in sequence: SvcChg first, then VAT on (room + SvcChg)
```

---

## Scenario 20: Complimentary Room

### Two Ways Hotels Handle Comp Rooms

```
METHOD A — ZERO RATE (Rate = 0):
  ReservationRoomRate.RoomRate = 0
  Night audit posts: DR 0  (no revenue, nothing posted)

  PROBLEM: Revenue reports look like the room was empty.
           Occupancy is correct but RevPAR is understated.
           No visibility into "cost of complimentary stays."

METHOD B — FULL RATE + COMP OFFSET (preferred by accountants):
  ReservationRoomRate.RoomRate = 10,000 (normal rate)
  Night audit posts:
    DR 10,000  Category='R'  Room Revenue  (shows as revenue)
    CR 10,000  Category='Z'  Complimentary Offset  (cancels revenue)

  Net to guest's balance = 0  (guest pays nothing)

  Revenue report shows:
    Total Room Revenue:      186,000  ← includes 10,000 comp
    Complimentary Offsets:   -10,000  ← shows comp separately
    Net Room Revenue:        176,000

  Management report shows:
    Total Comp Nights: 3
    Total Comp Value: 30,000  ← what was "given away"

  GL:
    DR A/R In-House Guests  10,000  (guest theoretically owes)
    CR Room Revenue          10,000  (revenue recognized)
    DR Complimentary Expense 10,000  (cost of comp)
    CR A/R In-House Guests   10,000  (offset — guest owes nothing)
    Net A/R: 0  ✓, Revenue: 10,000, Comp Expense: 10,000

NEW TABLE: CompRoomApproval
  CompApprovalId, ReservationId FK, PropertyId FK,
  ApprovedByUserId FK, CompReason, CompCategory
  (LOYALTY / MANAGEMENT_DECISION / SERVICE_RECOVERY / OWNER / MEDIA)
  ApprovalDate, NightsComped, EstimatedValue
```

---

## The Complete Additional Tables Reference

```
TABLE                       FILE/SCENARIO    PURPOSE
──────────────────────────  ───────────────  ────────────────────────────────────────
AdvanceInvoice              Scenario 01      Pro-forma invoice before stay
AdvanceInvoicePayment       Scenario 01      Payment against pro-forma
RoomMoveLog                 Scenario 02      Audit trail of all room changes
PostDateAdjustmentLog       Scenario 07      Track all backdated adjustments
DiscountReason              Scenario 05      Lookup table for discount reason codes
PackageRateDetail           Scenario 16      Component breakdown of package rates
CardAuthorizationLog        Scenario 17      PCI-DSS card payment audit trail
ExchangeRateMaster          Scenario 18      Daily FX rates per currency
CompRoomApproval            Scenario 20      Comp room approval and tracking
```

---

## The Complete Updated ER — Additional Tables

```mermaid
erDiagram

    FolioHeader ||--o{ AdvanceInvoice : "pre-billed via"
    AdvanceInvoice ||--o{ AdvanceInvoicePayment : "paid by"
    GroupReservation ||--|| FolioHeader : "has master folio"
    ReservationHeader ||--o{ RoomMoveLog : "room moves logged"
    FolioTransaction ||--o{ PostDateAdjustmentLog : "adjusted by"
    FolioTransaction ||--o{ CardAuthorizationLog : "authorized via"
    RatePlan ||--o{ PackageRateDetail : "has components"
    Property ||--o{ ExchangeRateMaster : "has FX rates"
    ReservationHeader ||--o{ CompRoomApproval : "comp approved"
    ChargeCode ||--o{ DiscountReason : "discount coded by"

    AdvanceInvoice {
        int   AdvanceInvoiceId   PK
        int   PropertyId         FK
        int   GroupId            FK
        int   CompanyId          FK
        string InvoiceNo
        date  InvoiceDate
        decimal EstimatedAmount
        decimal PaidAmount
        char  Status
    }

    RoomMoveLog {
        int   RoomMoveLogId     PK
        int   ReservationId     FK
        int   FolioHeaderId     FK
        int   FromRoomId        FK
        int   ToRoomId          FK
        date  MoveDate
        string Reason
        int   ApprovedByUserId  FK
    }

    PostDateAdjustmentLog {
        int   AdjustmentLogId          PK
        int   PropertyId               FK
        date  AdjustedBusinessDate
        date  PostedOnDate
        int   OriginalTransactionId    FK
        int   ReversalTransactionId    FK
        int   CorrectionTransactionId  FK
        string AdjustmentReason
        int   ApprovedByUserId         FK
    }

    CardAuthorizationLog {
        int    CardAuthLogId        PK
        int    FolioTransactionId   FK
        string CardType
        string MaskedCardNo
        string AuthorizationCode
        decimal AuthorizedAmount
        datetime AuthorizedAt
    }

    ExchangeRateMaster {
        int     ExchangeRateMasterId PK
        int     PropertyId           FK
        string  CurrencyCode
        date    RateDate
        decimal BuyRate
        decimal SellRate
        string  Source
    }

    PackageRateDetail {
        int     PackageRateDetailId PK
        int     RatePlanId          FK
        int     ReservationId       FK
        date    BusinessDate
        string  ComponentType
        decimal ComponentAmount
        int     ChargeCodeId        FK
    }

    CompRoomApproval {
        int    CompApprovalId    PK
        int    ReservationId     FK
        int    ApprovedByUserId  FK
        string CompReason
        string CompCategory
        int    NightsComped
        decimal EstimatedValue
    }
```

---

## The Golden Rules — Consolidated

```
#   RULE                              WHY / CONSEQUENCE IF BROKEN
──  ──────────────────────────────    ──────────────────────────────────────────────────────
1   Amount always positive            Broken → SUM queries give wrong results
    DRCR carries the direction        Mixed signs = accountant nightmare

2   Never UPDATE a posted charge      Broken → audit trail lost, legal liability
    Void + Reverse + Repost           Always three rows for one correction

3   Never backdate to closed date     Broken → historical reports change silently
    Post adjustment on current date   Night Audit snapshots are the official record

4   FolioBalance = cache only         Broken → if corrupted, can always rebuild from
    FolioTransaction = source          FolioTransaction rows
    Never trust only FolioBalance     Balance = SUM(D) - SUM(C) WHERE IsVoided=0

5   FolioNightlySnapshot = immutable  Broken → what was reported that night changes
    Written once, never updated        This is what the accountant signed off on

6   Transfer doesn't hit GL           Broken → GL double-counts A/R
    (within same hotel's ledger)      Transfer is subsidiary ledger internal move
    Only crossing the ledger hits GL   City Ledger transfer DOES hit GL (different A/R)

7   Comp rooms: use full rate + offset Broken (zero rate) → RevPAR understated
    Category='Z' for comp offset       comp cost invisible in P&L

8   Package: post at gross, not net   Broken → room revenue and F&B revenue wrong
    Component credits offset included  Each revenue type must be visible separately

9   Tax exemption: post first, remove  Broken (never post) → revenue understated
    Category='M' for removal           Tax removal visible and auditable in DayEnd

10  FX: store both currencies          Broken → cannot reconcile FX position
    ExchangeRate field on transaction   FX gain/loss must post to separate P&L account
```

---

*File: 25_Advanced_Folio_Scenarios_Complete_Hotel_Operations.md*
*Created: 2026-03-13*
*Project: Scienter Hotel ERP — Guest Ledger Module*
*20 scenarios. All table links. All DR/CR flows. All GL entries.*
