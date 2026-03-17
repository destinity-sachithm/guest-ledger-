# 23 — Settlement, Checkout Flow, and City Ledger Transfer

> Continuing from File 22: the reservation has charges posted, tax removed.
> Now the guest checks out. Two paths: Cash/Card settlement OR City Ledger (defer to company).
> Government client scenario: balance moves from Transient Ledger → City Ledger.

---

## Part 1: What Happens at Checkout — The Full Sequence

```
CHECKOUT FLOW — FOUR STAGES
═══════════════════════════════════════════════════════════════════════════════

STAGE 1: FRONT DESK OPENS FOLIO
  → FolioHeader.IsLocked = 1  (prevent concurrent edits during settlement)
  → Load FolioTransaction rows for display (running balance shown to guest)
  → Guest reviews charges

STAGE 2: FINAL NIGHT CHARGE (if checking out same day)
  → Night audit may not have run yet (early checkout)
  → System posts last night's room charge NOW if BusinessDate changed since
    last posting
  → Room charge posted with BusinessDate = last night
  → Tax rows posted as children

STAGE 3: SETTLEMENT DECISION
  → Path A: Cash / Card — guest pays now, folio closes, DONE
  → Path B: City Ledger — balance deferred to company account, invoice printed

STAGE 4: STATUS UPDATE
  → FolioHeader.Status = 'S'  (Settled)
  → ReservationHeader.Status = 'CHECKEDOUT'
  → ReservationHeader.ActualDepartureDate = NOW
  → Room.Status = 'CHECKEDOUT' (available for housekeeping)
  → FolioBalance.CurrentBalance reset to 0  (or transferred to City Ledger)
  → FolioHeader.InvoiceNo = generated invoice number
  → FolioHeader.IsLocked = 0  (unlocked after settlement)
```

---

## Part 2: Path A — Direct Settlement (Cash or Card)

### The SP Logic

```sql
-- SP: Folio_Settlement_Post
-- Called when guest pays full balance at checkout

CREATE PROCEDURE Folio_Settlement_Post
    @FolioHeaderId   INT,
    @PaymentMethod   VARCHAR(20),   -- 'CASH', 'VISA', 'MASTERCARD', 'AMEX'
    @PaymentAmount   DECIMAL(18,2),
    @BusinessDate    DATE,
    @SettledByUserId INT
AS
BEGIN
    SET NOCOUNT ON;
    BEGIN TRANSACTION;

    -- 1. Lock the folio
    UPDATE FolioHeader SET IsLocked = 1 WHERE FolioHeaderId = @FolioHeaderId;

    -- 2. Get current balance
    DECLARE @CurrentBalance DECIMAL(18,2);
    SELECT @CurrentBalance = CurrentBalance
    FROM FolioBalance
    WHERE FolioHeaderId = @FolioHeaderId;

    -- 3. Validate: payment must equal balance (for full settlement)
    IF @PaymentAmount <> @CurrentBalance
    BEGIN
        ROLLBACK;
        RAISERROR('Payment amount does not match outstanding balance.', 16, 1);
        RETURN;
    END

    -- 4. Post the payment transaction
    DECLARE @NewTxnId INT;
    INSERT INTO FolioTransaction (
        FolioHeaderId, BusinessDate, TransactionDate,
        ChargeCodeId, ChargeCodeCategory,
        DRCR, Amount, Description,
        PaymentMethod,
        IsNightAuditPosting, IsVoided,
        ParentTransactionId, RootTransactionId,
        PostedByUserId, PostedOn
    )
    VALUES (
        @FolioHeaderId, @BusinessDate, GETDATE(),
        NULL,          -- payments don't have a charge code
        'P',           -- P = Payment
        'C',           -- Credit — reduces guest's balance (they owe less)
        @PaymentAmount,
        'Settlement — ' + @PaymentMethod,
        @PaymentMethod,
        0, 0,
        NULL, NULL,    -- payments don't chain to a parent
        @SettledByUserId, GETDATE()
    );
    SET @NewTxnId = SCOPE_IDENTITY();

    -- 5. Update FolioBalance to zero
    UPDATE FolioBalance
    SET CurrentBalance = 0,
        LastUpdatedOn = GETDATE(),
        LastTransactionId = @NewTxnId
    WHERE FolioHeaderId = @FolioHeaderId;

    -- 6. Close the folio
    UPDATE FolioHeader
    SET Status = 'S',
        IsLocked = 0,
        InvoiceNo = dbo.GenerateInvoiceNo(@FolioHeaderId),
        SettledOn = GETDATE(),
        SettledByUserId = @SettledByUserId
    WHERE FolioHeaderId = @FolioHeaderId;

    -- 7. Update reservation status
    UPDATE ReservationHeader
    SET Status = 'CHECKEDOUT',
        ActualDepartureDate = GETDATE()
    WHERE ReservationId = (
        SELECT ReservationId FROM FolioHeader WHERE FolioHeaderId = @FolioHeaderId
    );

    -- 8. Post GL entry
    -- DR  A/R In-House Guests   @PaymentAmount  (reduce what guest owes)
    -- CR  Cash / Bank Account   @PaymentAmount  (cash received)
    EXEC GL_Post_Settlement
        @FolioHeaderId   = @FolioHeaderId,
        @Amount          = @PaymentAmount,
        @PaymentMethod   = @PaymentMethod,
        @BusinessDate    = @BusinessDate,
        @InvoiceNo       = (SELECT InvoiceNo FROM FolioHeader WHERE FolioHeaderId = @FolioHeaderId);

    COMMIT TRANSACTION;
END
```

### What Happens in the GL (Path A)

```
GUEST BALANCE BEFORE CHECKOUT (from File 22 scenario):
  Room Charge March 10:    DR 1,000  → A/R In-House Guests
  Service Charge March 10: DR   100  → A/R In-House Guests
  Tax Removal March 11:    CR   100  → A/R In-House Guests
  NET A/R In-House:              1,000  ← what guest owes

SETTLEMENT ENTRY:
  DR  A/R In-House Guests   1,000   (eliminates what guest owed)
  CR  Cash / Bank Account   1,000   (cash received into hotel bank)

AFTER SETTLEMENT:
  A/R In-House Guests = 0   ← this folio no longer contributes to Transient Ledger
  Revenue accounts unchanged
  Cash/Bank account up by 1,000
```

---

## Part 3: Path B — City Ledger Transfer (Government / Corporate)

### What Is City Ledger?

```
CITY LEDGER = Accounts Receivable from COMPANIES (not individual guests)

When a guest checks out and their company pays LATER:
  → Balance moves from "Transient Ledger" (in-house) to "City Ledger" (post-checkout)
  → Hotel still has an A/R, but now it's against the company, not the room
  → Invoice sent to company, payment comes within 30/60/90 days

The Government client scenario from File 22:
  → Ministry of Tourism checks out Room 010
  → Balance after tax removal: LKR 1,000
  → Ministry doesn't pay cash — they send a payment voucher / LPO
  → Hotel transfers balance to City Ledger
  → Ministry pays within 30 days by bank transfer
```

### The Three Ledgers — How They Move

```
TRANSIENT LEDGER          ADVANCE DEPOSIT LEDGER        CITY LEDGER
(in-house guests)         (future arrivals)             (checked-out, unpaid)
─────────────────         ──────────────────────        ────────────────────

Guest arrives             Deposit received              Guest checks out
  → balance starts        → shows as CREDIT             → if not paid:
    from zero               (liability, hotel               balance transfers
                            owes if cancelled)               here

Charges posted daily      Applied at check-in           Invoice sent to company
  → balance grows           → moves from Adv.Dep
                              to Transient

At checkout:
  → Option A: Pay now       Applied deposit              Company pays:
    → Transient to 0          reduces balance            → City Ledger to 0
  → Option B: City Ledger                                → GL: Cash DR
    → Transient to 0                                         City Ledger A/R CR
    → City Ledger up
```

### City Ledger Transfer SP

```sql
-- SP: Folio_CityLedger_Transfer
-- Called at checkout when balance goes to company account

CREATE PROCEDURE Folio_CityLedger_Transfer
    @FolioHeaderId   INT,
    @CompanyId       INT,
    @TransferAmount  DECIMAL(18,2),
    @BusinessDate    DATE,
    @TransferredByUserId INT,
    @PurchaseOrderNo VARCHAR(50) = NULL,    -- govt LPO / company PO reference
    @PaymentTermDays INT = 30              -- due in 30 days
AS
BEGIN
    SET NOCOUNT ON;
    BEGIN TRANSACTION;

    DECLARE @CurrentBalance DECIMAL(18,2);
    SELECT @CurrentBalance = CurrentBalance
    FROM FolioBalance
    WHERE FolioHeaderId = @FolioHeaderId;

    -- 1. Post Transfer-Out on FolioTransaction (Transient side)
    --    This is a CREDIT on the folio — reduces A/R In-House by the amount
    DECLARE @TransferOutId INT;
    INSERT INTO FolioTransaction (
        FolioHeaderId, BusinessDate, TransactionDate,
        ChargeCodeId, ChargeCodeCategory,
        DRCR, Amount, Description,
        IsNightAuditPosting, IsVoided,
        PostedByUserId, PostedOn
    )
    VALUES (
        @FolioHeaderId, @BusinessDate, GETDATE(),
        NULL, 'X',     -- X = Transfer
        'C',           -- Credit — moves balance OUT of transient
        @TransferAmount,
        'City Ledger Transfer — ' + (SELECT CompanyName FROM Company WHERE CompanyId = @CompanyId),
        0, 0,
        @TransferredByUserId, GETDATE()
    );
    SET @TransferOutId = SCOPE_IDENTITY();

    -- 2. Create CityLedgerAccount record (the company's ledger)
    DECLARE @CityLedgerAccountId INT;
    INSERT INTO CityLedgerAccount (
        CompanyId, FolioHeaderId,
        InvoiceNo, InvoiceDate,
        Amount, OutstandingAmount,
        PurchaseOrderNo,
        DueDate,
        Status,            -- OPEN, PARTIAL, PAID
        CreatedByUserId, CreatedOn
    )
    VALUES (
        @CompanyId, @FolioHeaderId,
        dbo.GenerateInvoiceNo(@FolioHeaderId), @BusinessDate,
        @TransferAmount, @TransferAmount,
        @PurchaseOrderNo,
        DATEADD(DAY, @PaymentTermDays, @BusinessDate),
        'OPEN',
        @TransferredByUserId, GETDATE()
    );
    SET @CityLedgerAccountId = SCOPE_IDENTITY();

    -- 3. Update FolioBalance to zero (balance now lives in CityLedgerAccount)
    UPDATE FolioBalance
    SET CurrentBalance = 0,
        LastUpdatedOn = GETDATE(),
        LastTransactionId = @TransferOutId
    WHERE FolioHeaderId = @FolioHeaderId;

    -- 4. Close the folio (status = Settled)
    UPDATE FolioHeader
    SET Status = 'S',
        IsLocked = 0,
        InvoiceNo = dbo.GenerateInvoiceNo(@FolioHeaderId),
        SettledOn = GETDATE(),
        SettledByUserId = @TransferredByUserId
    WHERE FolioHeaderId = @FolioHeaderId;

    -- 5. Update reservation to checked out
    UPDATE ReservationHeader
    SET Status = 'CHECKEDOUT',
        ActualDepartureDate = GETDATE()
    WHERE ReservationId = (
        SELECT ReservationId FROM FolioHeader WHERE FolioHeaderId = @FolioHeaderId
    );

    -- 6. Post GL entries
    -- DR  City Ledger A/R         @TransferAmount   (now owed by company)
    -- CR  A/R In-House Guests     @TransferAmount   (no longer in-house A/R)
    EXEC GL_Post_CityLedger_Transfer
        @FolioHeaderId        = @FolioHeaderId,
        @CityLedgerAccountId  = @CityLedgerAccountId,
        @CompanyId            = @CompanyId,
        @Amount               = @TransferAmount,
        @BusinessDate         = @BusinessDate;

    COMMIT TRANSACTION;
END
```

### GL Entries for City Ledger Transfer

```
BEFORE TRANSFER (end of stay, after tax removal):
───────────────────────────────────────────────────────
A/R In-House Guests:     LKR 1,000  (in Transient Ledger)

AT TRANSFER (checkout):
───────────────────────────────────────────────────────
  DR  City Ledger A/R (Company)   1,000   ← company now owes hotel
  CR  A/R In-House Guests         1,000   ← removed from in-house

AFTER TRANSFER:
───────────────────────────────────────────────────────
A/R In-House Guests:     LKR     0   ← room 010 no longer in-house
City Ledger A/R:         LKR 1,000   ← Ministry of Tourism owes 1,000

WHEN COMPANY PAYS (30 days later):
───────────────────────────────────────────────────────
  DR  Bank Account (Cash)         1,000   ← money received
  CR  City Ledger A/R             1,000   ← company debt cleared

FINAL RESULT:
───────────────────────────────────────────────────────
Room Revenue:            LKR 1,000   ← earned (unchanged throughout)
Service Charge Payable:  LKR     0   ← removed by tax exemption (File 22)
Cash/Bank:               LKR 1,000   ← received from company
City Ledger A/R:         LKR     0   ← fully settled
```

---

## Part 4: The CityLedgerAccount Table Design

```sql
-- City Ledger — company invoices pending payment

CREATE TABLE CityLedgerAccount (
    CityLedgerAccountId    INT            IDENTITY(1,1) PRIMARY KEY,
    PropertyId             INT            NOT NULL,
    CompanyId              INT            NOT NULL   REFERENCES Company(CompanyId),
    FolioHeaderId          INT            NOT NULL   REFERENCES FolioHeader(FolioHeaderId),
    GuestProfileId         INT            NULL       REFERENCES GuestProfile(GuestProfileId),

    -- Invoice details
    InvoiceNo              VARCHAR(30)    NOT NULL,
    InvoiceDate            DATE           NOT NULL,
    DueDate                DATE           NOT NULL,
    PurchaseOrderNo        VARCHAR(50)    NULL,      -- company's LPO or PO reference

    -- Amounts
    Amount                 DECIMAL(18,2)  NOT NULL,  -- original invoice amount
    OutstandingAmount      DECIMAL(18,2)  NOT NULL,  -- remaining (decreases as paid)
    TotalPaid              DECIMAL(18,2)  NOT NULL   DEFAULT 0,

    -- Status
    Status                 CHAR(1)        NOT NULL   DEFAULT 'O',
                                          -- O=Open, P=Partial, S=Settled, W=WriteOff

    -- Audit
    CreatedByUserId        INT            NOT NULL,
    CreatedOn              DATETIME       NOT NULL   DEFAULT GETDATE(),
    LastUpdatedOn          DATETIME       NULL
);

-- City Ledger payments (company pays off invoices)
CREATE TABLE CityLedgerPayment (
    CityLedgerPaymentId    INT            IDENTITY(1,1) PRIMARY KEY,
    CityLedgerAccountId    INT            NOT NULL   REFERENCES CityLedgerAccount(CityLedgerAccountId),
    PropertyId             INT            NOT NULL,
    CompanyId              INT            NOT NULL,

    PaymentDate            DATE           NOT NULL,
    PaymentAmount          DECIMAL(18,2)  NOT NULL,
    PaymentMethod          VARCHAR(20)    NOT NULL,  -- BANK_TRANSFER, CHEQUE, CASH
    ReferenceNo            VARCHAR(50)    NULL,      -- bank reference / cheque number

    -- GL posting
    GLPosted               BIT            NOT NULL   DEFAULT 0,
    GLPostedOn             DATETIME       NULL,

    PostedByUserId         INT            NOT NULL,
    PostedOn               DATETIME       NOT NULL   DEFAULT GETDATE()
);
```

---

## Part 5: How This Flows Through the Night Audit Guest Ledger

### The Guest Ledger now has THREE sections per night:

```
GUEST LEDGER — Business Date: 12-Mar-2026
Property: Grand Ocean Hotel
═══════════════════════════════════════════════════════════════════════════════

SECTION 1: TRANSIENT LEDGER (in-house guests as of midnight)
─────────────────────────────────────────────────────────────
Opening Balance:         386,200
+ Room Revenue:          186,000
+ F&B Revenue:            52,400
+ Other Revenue:           8,200
+ Tax Posted:             24,660
- Rebates/Allowances:     -3,200
- Tax Removals:             -100   ← Ministry of Tourism tax removal
- Settlements:          -238,960   ← guests who paid cash/card at checkout
─────────────────────────────────────────────────────────────
Closing Balance:         415,200
Transfer to City Ledger:  -1,000   ← Ministry of Tourism checkout
─────────────────────────────────────────────────────────────
NET TRANSIENT CLOSING:   414,200

GL: A/R In-House Guests (INH):  414,200  ✓ BALANCED
─────────────────────────────────────────────────────────────

SECTION 2: ADVANCE DEPOSIT LEDGER (future arrivals with deposit)
─────────────────────────────────────────────────────────────
Opening Balance:         -82,000
+ Deposits Received:     -25,000   ← new advance deposits today
- Deposits Applied:        8,000   ← applied to checked-in guests
─────────────────────────────────────────────────────────────
Closing Balance:         -99,000

GL: Advance Deposits Liability:  -99,000  ✓ BALANCED
─────────────────────────────────────────────────────────────

SECTION 3: CITY LEDGER (companies with outstanding invoices)
─────────────────────────────────────────────────────────────
Opening Balance:          38,400
+ Transfers In:            1,000   ← Ministry of Tourism checkout today
- Payments Received:     -14,200   ← companies paid invoices today
─────────────────────────────────────────────────────────────
Closing Balance:          25,200

GL: City Ledger A/R (CL):        25,200  ✓ BALANCED
─────────────────────────────────────────────────────────────

GRAND TOTAL CLOSING:     340,400
STATUS: ✓ ALL THREE LEDGERS BALANCED — Date rolled to 13-Mar-2026
═══════════════════════════════════════════════════════════════════════════════
```

### The DayEndSummaryGuestLedger columns for this

```
The current DayEndSummaryGuestLedger table needs one more column:
  TransferToCityLedger   DECIMAL(18,2)   ← new: amount moved out to city ledger today

Existing columns already capture:
  OpeningBalance         ← Section 1 opening
  RoomRev                ← Room Revenue
  FnB                    ← F&B Revenue
  ExtraRev               ← Other Revenue
  TaxRemoval             ← Tax Removals (negative value)
  Rebates                ← Rebates/Allowances (negative)
  Deposits               ← Advance Deposits (Section 2)
  DepositRefund          ← Deposit refunds
  Settlements            ← Cash/Card payments (negative)
  ClosingBalance         ← Net closing

MISSING for complete three-bucket view:
  TaxPosted              ← Tax charged (currently hidden inside RoomRev/FnB)
  TransferToCityLedger   ← Move from Transient to City today
  CityLedgerOpening      ← City Ledger Section 3 opening
  CityLedgerTransferIn   ← received from in-house today
  CityLedgerPayments     ← companies paid today
  CityLedgerClosing      ← City Ledger closing (reconciles to GL CL account)
```

---

## Part 6: Partial Settlement (Split Payment or Partial City Ledger)

Sometimes a guest pays part cash, part city ledger:

```
Example: Bill = 50,000
  Guest pays cash now:       10,000  (Path A)
  Company pays later:        40,000  (Path B)

What happens:
  FolioTransaction:
    CR  10,000  Category='P' PaymentMethod='CASH'   ← cash payment
    CR  40,000  Category='X'                        ← transfer to city ledger

  FolioBalance.CurrentBalance → 0  (fully settled from folio perspective)

  CityLedgerAccount:
    Amount = 40,000, OutstandingAmount = 40,000, Status = 'O'

  GL:
    DR  A/R In-House Guests   50,000  CR   (removes from in-house)
    CR  Cash / Bank           10,000  DR   (cash received)
    CR  City Ledger A/R       40,000  DR   (company owes this)

In the Guest Ledger:
  Settlements = -10,000    ← cash portion
  TransferToCityLedger = -40,000  ← deferred portion
  Both reduce the Transient Closing Balance by 50,000 total
```

---

## Part 7: What the In-House List Screen Shows

The In-House List uses `FolioBalance` for fast loading — no need to recalculate from all FolioTransaction rows on every page load.

```
IN-HOUSE LIST — 12-Mar-2026 23:15
Property: Grand Ocean Hotel   In-House: 42 guests   GL Match: ✓
┌────┬───────────────────────┬───────────┬───────────┬──────────────┬─────────────────┐
│ Rm │ Guest                 │ Arrival   │ Departure │ Balance (LKR)│ Flag            │
├────┼───────────────────────┼───────────┼───────────┼──────────────┼─────────────────┤
│032 │ Peter Shepherd        │ 25-Feb    │ 14-Mar    │  1,253,906   │ ⚠ HIGH BALANCE  │
│030 │ Hallavainio Sisko     │ 01-Mar    │ 15-Mar    │    573,992   │ ⚠ HIGH BALANCE  │
│018 │ Jenny Kloeppel        │ 08-Mar    │ 14-Mar    │   -163,701   │ ⚠ CREDIT BALANCE│
│009 │ Larsen Morten         │ 12-Mar    │ 15-Mar    │     70,580   │ Normal          │
│010 │ Ministry of Tourism   │ 10-Mar    │ 12-Mar    │      1,000   │ ✈ Departing     │
│... │                       │           │           │              │                 │
├────┴───────────────────────┴───────────┴───────────┴──────────────┴─────────────────┤
│  Total In-House Balance: LKR 414,200  │  GL A/R In-House: LKR 414,200  ✓ BALANCED  │
└───────────────────────────────────────────────────────────────────────────────────────┘

Flags:
  ⚠ HIGH BALANCE  = CurrentBalance > HighBalanceThreshold (configurable per property)
  ⚠ CREDIT BALANCE = CurrentBalance < 0  (hotel owes guest a refund)
  ✈ DEPARTING     = DepartureDate = TODAY
  🏢 CITY LEDGER   = CompanyId IS NOT NULL AND IsCityLedger = 1
```

### The Query Behind This Screen

```sql
-- Fast in-house list — uses pre-calculated FolioBalance, no recalculation
SELECT
    r.RoomNo,
    rh.ReservationNo,
    COALESCE(g.GuestName, rh.GuestName)    AS GuestName,
    c.CompanyName,
    rh.ArrivalDate,
    rh.DepartureDate,
    fb.CurrentBalance,
    CASE
        WHEN fb.CurrentBalance > p.HighBalanceThreshold THEN 'HIGH'
        WHEN fb.CurrentBalance < 0                       THEN 'CREDIT'
        WHEN rh.DepartureDate = @BusinessDate            THEN 'DEPARTING'
        WHEN c.IsCityLedger = 1                          THEN 'CITYLEDGER'
        ELSE 'NORMAL'
    END AS BalanceFlag
FROM ReservationHeader rh
JOIN Rooms              r   ON rh.RoomId = r.RoomId
JOIN FolioHeader        fh  ON rh.ReservationId = fh.ReservationId
JOIN FolioBalance       fb  ON fh.FolioHeaderId = fb.FolioHeaderId
LEFT JOIN GuestProfile  g   ON rh.GuestProfileId = g.GuestProfileId
LEFT JOIN Company       c   ON rh.CompanyId = c.CompanyId
JOIN Property           p   ON rh.PropertyId = p.PropertyId
WHERE rh.PropertyId = @PropertyId
  AND rh.Status = 'INHOUSE'
  AND fh.Status = 'O'
ORDER BY
    CASE WHEN fb.CurrentBalance > p.HighBalanceThreshold THEN 0
         WHEN fb.CurrentBalance < 0 THEN 1
         WHEN rh.DepartureDate = @BusinessDate THEN 2
         ELSE 3
    END,
    fb.CurrentBalance DESC;
```

---

## Part 8: The Complete Lifecycle of the Ministry of Tourism Reservation

Putting everything together from Files 22 + 23:

```
DATE        EVENT                           FOLIO TRANSACTION                 GL ENTRY
──────────  ─────────────────────────────   ──────────────────────────────    ────────────────────────────────────
10-Mar      Check-in                        (no charge yet)                   (none)

10-Mar      Night Audit runs                FT#101: Room Charge DR 1,000 R   DR A/R In-House    1,100
  23:59     Night charges posted            FT#102: Service Charge DR 100 T  CR Room Revenue    1,000
                                                                               CR SvcChg Payable   100

10-Mar      Day closes                      FolioNightlySnapshot written:     (GL already posted)
  00:00     FolioNightlySnapshot saved        TxnDate=10-Mar, Closing=1,100
                                             DayEndSummaryGuestLedger saved:
                                               RoomRev=1000, TaxRemoval=0

11-Mar      Manager removes service charge  FT#201: Tax Removal CR 100 M     DR SvcChg Payable   100
  10:00     (tax exemption for ministry)     ParentId=102, BusinessDate=11-Mar CR A/R In-House     100

11-Mar      Night Audit runs                FolioNightlySnapshot:             (no new charges)
  23:59     (no room charge — checking out    Closing remains 1,000
             tomorrow, last night already     DayEndSummaryGuestLedger:
             posted on 10-Mar)                 TaxRemoval=100 for Mar 11

12-Mar      Early checkout at 11:00         (no partial-day room charge       (none for room charge)
             (no charge for 12-Mar            per hotel policy)
             per hotel policy)

12-Mar      City Ledger Transfer            FT#301: CityLedger Transfer CR    DR City Ledger A/R  1,000
  11:00     Ministry doesn't pay cash         1,000 X                         CR A/R In-House     1,000
                                             FolioBalance → 0
                                             FolioHeader.Status = 'S'
                                             ReservationHeader.Status = 'CHECKEDOUT'
                                             CityLedgerAccount.Amount = 1,000

12-Mar      Night Audit                     DayEndSummaryGuestLedger:         (included in batch)
  23:59                                      TransferToCityLedger = 1,000

15-Apr      Ministry pays invoice           CityLedgerPayment.Amount = 1,000  DR Bank Account     1,000
            (within 30-day terms)           CityLedgerAccount.Status = 'S'   CR City Ledger A/R  1,000

FINAL STATE:
  Revenue Account:       LKR 1,000  ← earned, stays forever
  SvcChg Payable:        LKR     0  ← exempted, reversed
  A/R In-House Guests:   LKR     0  ← no longer in-house
  City Ledger A/R:       LKR     0  ← company paid
  Bank Account:         +LKR 1,000  ← money received
```

---

## Part 9: What to Build — Priority Order

```
IMMEDIATE (data already exists, format only):
  ① Guest Ledger Summary Report from DayEndSummaryGuestLedger
     → Add TransferToCityLedger + CityLedger section columns
     → Format as one page with three-bucket GL reconciliation footer

SHORT TERM (new columns, existing tables):
  ② Add TaxPosted column to FolioTransaction + DayEndSummaryGuestLedger
     → Currently TaxPosted is invisible (buried in RoomRev)
  ③ Add TransferToCityLedger to DayEndSummaryGuestLedger
     → Already tracked in FolioTransaction as Category='X', but not summed

MEDIUM TERM (new tables):
  ④ Create CityLedgerAccount + CityLedgerPayment tables
     → Connect to FolioHeader and Company
     → City Ledger Aging Report (0-30, 31-60, 61-90 days)
  ⑤ Automate GL reconciliation check at night audit
     → Block DayEnd_CompleteDayEnd if any of the three GL accounts don't match
```

---

*File: 23_Settlement_Checkout_Flow_And_City_Ledger_Transfer.md*
*Created: 2026-03-13*
*Project: Scienter Hotel ERP — Guest Ledger Module*
*Continues from: 22_Complete_Reservation_Folio_Posting_Model_And_Tax_Removal.md*
