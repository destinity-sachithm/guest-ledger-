# 26 — Foreign Currency Reservations: How Modern Systems Handle FX Rates, Rate Changes, and Gain/Loss

> Reservation placed in USD. System works in LKR.
> Exchange rate changes during the stay.
> Do we change the folio? When? How?
> Realized vs unrealized FX gain/loss.
> Full design with tables, flows, and examples.

---

## The Core Problem — Three Different "Truths"

```
MOMENT                  WHAT IS TRUE
──────────────────────  ────────────────────────────────────────────────────────
Booking time            Guest agreed: USD 100/night
                        Exchange rate that day: 1 USD = 200 LKR
                        Hotel expects: LKR 20,000/night

Night audit runs        Exchange rate tonight: 1 USD = 300 LKR
                        If we use tonight's rate: LKR 30,000
                        WHO GETS THE BENEFIT — guest or hotel?

Settlement time         Guest pays USD 500
                        Exchange rate today: 1 USD = 290 LKR
                        Hotel receives: LKR 145,000
                        Original posted as: LKR 100,000 (5 nights × 200)
                        Difference: +LKR 45,000 ← is this revenue? gain?

QUESTION: Which rate governs? Booking? Nightly? Settlement?
ANSWER: Depends on the RATE LOCK POLICY the hotel chose.
```

---

## Part 1: The Four Rate Lock Policies

```
POLICY                  WHO BEARS FX RISK    WHEN RATE FIXED     USED BY
──────────────────────  ───────────────────  ──────────────────  ─────────────────────
1. BOOKING LOCK         Hotel bears all      At booking          Corporate agreements,
   Rate fixed forever   FX risk              (forever locked)    long-stay contracts

2. CHECK-IN LOCK        Hotel bears after    At check-in         Most independent hotels,
   Rate fixed at        check-in             (locked for stay)   FIT (free independent)

3. DAILY RATE           Hotel gets           Each night audit    Chains using Central Bank
   Transaction date     market rate          (rate changes daily) daily rate — most common
   rate each night      Guest amount         for accounting      in multinational chains
                        changes nightly

4. SETTLEMENT LOCK      Guest bears all      At payment          Rare — unpopular with
   Rate fixed at        FX risk until        (unknown until      guests (they don't know
   time of payment      they pay             they check out)     bill until last minute)
```

---

## Part 2: The User's Exact Scenario — Step by Step

```
SETUP:
  Reservation: USD 5 total (5 nights × USD 1/night — simplified for math)
  Day of booking exchange rate: 1 USD = 200 LKR
  Expected LKR total: 5 × 200 = LKR 1,000

  NIGHT BEFORE NIGHT AUDIT: rate changes from 200 → 300

QUESTION: Does the folio amount change?
ANSWER DEPENDS ON POLICY:
```

### Policy 1 — Booking Lock (Rate = 200 always)

```
Night 1: Post USD 1 × 200 = LKR 200   (rate locked at booking = 200)
Night 2: Post USD 1 × 200 = LKR 200
Night 3: Post USD 1 × 200 = LKR 200
Night 4: Post USD 1 × 200 = LKR 200
Night 5: Post USD 1 × 200 = LKR 200
                                 ─────
Total posted:                  LKR 1,000

Guest pays: USD 5
At settlement rate of 300: hotel receives LKR 1,500
But folio shows: LKR 1,000
Difference LKR 500 → posted as FX GAIN on settlement date

Guest's bill: always shows LKR 1,000 (predictable, guest loves this)
Hotel's book: LKR 1,000 revenue + LKR 500 FX gain
```

### Policy 2 — Check-in Lock (Rate = whatever it is on arrival day)

```
Guest arrives on a day when rate = 250 (between 200 and 300)

Night 1: Post USD 1 × 250 = LKR 250   (rate locked at check-in = 250)
Night 2: Post USD 1 × 250 = LKR 250
... all nights use 250 ...
Total posted: LKR 1,250

Guest pays USD 5 at LKR 250 (the locked rate) = LKR 1,250
No FX gain/loss at settlement (rate was locked, no surprise)

The "rate changed to 300" event has NO EFFECT on this folio.
The lock happened at check-in and cannot be changed mid-stay.
```

### Policy 3 — Daily Rate (EACH NIGHT uses that night's rate)

```
Night 1: rate = 200 → Post USD 1 × 200 = LKR 200
Night 2: rate = 220 → Post USD 1 × 220 = LKR 220
Night 3: rate = 250 → Post USD 1 × 250 = LKR 250
Night 4: rate changes to 300 before night audit runs
         rate = 300 → Post USD 1 × 300 = LKR 300
Night 5: rate = 290 → Post USD 1 × 290 = LKR 290
                                          ─────
Total posted in LKR:                    LKR 1,260

Guest's folio CHANGES EVERY NIGHT.
Each FolioTransaction has its own ExchangeRate stored.

At settlement:
  Guest pays USD 5 in cash
  Today's rate (settlement): 290
  LKR received from guest: USD 5 × 290 = LKR 1,450
  Already posted in folio: LKR 1,260
  Difference: LKR 190 → FX GAIN at settlement

  OR guest pays in LKR: folio shows LKR 1,260 → guest pays exactly LKR 1,260
  No gain/loss (hotel already has the LKR)
```

---

## Part 3: Do We CHANGE the Folio When Rate Changes?

```
RULE (universal in all modern systems):

  NEVER retroactively change a posted FolioTransaction.
  Once a row is in FolioTransaction, the Amount (LKR) and ExchangeRate are FROZEN.

  The rate change on Night 4 does NOT change Night 1, 2, 3 postings.
  Night 4's posting uses Night 4's rate.
  That is the TRANSACTION DATE RATE for that specific charge.

IS REVALUATION MANDATORY?
  → For OPEN FOLIOS during a stay: NO — most hotel systems do NOT revalue daily
  → For FINANCIAL YEAR-END reporting: YES in IFRS/GAAP — unrealized FX gain/loss
    must be recognized on open foreign currency receivables
  → For HOTEL OPERATIONS DAY-TO-DAY: No revaluation, just use today's rate for today's posting
```

### Revaluation (When It Does Happen — Month/Year End)

```
At financial year end, the accountant may run:

  "FX Revaluation" — mark all open FC balances to current rate

Example:
  Open folio: USD 5 outstanding
  Originally posted at: 200 → LKR 1,000
  Year-end rate: 300
  Revalued amount: USD 5 × 300 = LKR 1,500
  Unrealized FX Gain: LKR 500

  JOURNAL ENTRY (year end, not in hotel PMS — in GL/accounting system):
    DR  A/R In-House Guests — Revaluation   500
    CR  Unrealized FX Gain / Loss           500

  When guest actually settles:
    Reverse the revaluation journal
    Post actual settlement
    Recognize realized FX gain/loss

  This is handled in eFinancials (Destinity ERP) NOT in the hotel PMS folio tables.
  Hotel PMS folios use the transaction-date rate for each posting.
```

---

## Part 4: The FX Rate Flow — Mermaid Diagram

```mermaid
flowchart TD

    subgraph SETUP["Reservation Created"]
        R1["ReservationHeader\nReservationCurrencyCode = USD\nAgreedRateFC = 100.00 per night\nRateLockPolicy = CHECK_IN_LOCK"]
        R2["ExchangeRateMaster\n1 USD = 200 LKR\n(rate at booking time)"]
        R3["ReservationHeader\nLockedExchangeRate = NULL\n(not locked yet — happens at check-in)"]
    end

    subgraph CHECKIN["Check-In"]
        CI1["Rate lookup: ExchangeRateMaster\nToday's rate: 1 USD = 250 LKR"]
        CI2["FolioHeader created\nFCCurrencyCode = USD\nLockedExchangeRate = 250\n(locked for whole stay)"]
    end

    subgraph NIGHTAUDIT["Each Night Audit"]
        NA1{Rate lock policy?}
        NA1 -- BOOKING_LOCK --> NA2["Use ReservationHeader.LockedExchangeRate\n= rate at booking time"]
        NA1 -- CHECKIN_LOCK --> NA3["Use FolioHeader.LockedExchangeRate\n= rate at check-in"]
        NA1 -- DAILY_RATE --> NA4["Use ExchangeRateMaster\nfor tonight's date\n= tonight's current rate"]
        NA2 & NA3 & NA4 --> NA5["Post FolioTransaction\nAmountFC = 100.00 USD\nExchangeRate = chosen rate\nAmount = AmountFC × ExchangeRate\nBusinessDate = tonight"]
    end

    subgraph RATECHANGE["Rate Changes Overnight (200 → 300)"]
        RC1["ExchangeRateMaster updated\nRateDate = today, SellRate = 300"]
        RC2{Policy?}
        RC2 -- BOOKING_LOCK --> RC3["No effect on folio\nAll future postings still use\nReservationHeader.LockedExchangeRate = 200"]
        RC2 -- CHECKIN_LOCK --> RC4["No effect on folio\nAll future postings still use\nFolioHeader.LockedExchangeRate = 250"]
        RC2 -- DAILY_RATE --> RC5["NEXT night audit uses new rate (300)\nTonight's already-posted rows unchanged\nFuture posting: AmountFC × 300"]
    end

    subgraph SETTLEMENT["Checkout / Payment"]
        S1["Guest pays USD 5 cash\nToday's rate = 290 LKR"]
        S2["LKR received = 5 × 290 = 1,450"]
        S3["Folio posted total = varies by policy"]
        S4["Difference = Realized FX Gain/Loss"]
        S5["FolioTransaction: Category=P\nAmountFC=5, ExchangeRate=290\nAmount=1450\nFXGainLoss = 1450 - posted_total"]
    end

    SETUP --> CHECKIN --> NIGHTAUDIT --> RATECHANGE --> NIGHTAUDIT
    NIGHTAUDIT --> SETTLEMENT
```

---

## Part 5: The Table Design for FX

### FolioTransaction — New FX Fields

```sql
-- Additional FX columns on FolioTransaction
ALTER TABLE FolioTransaction ADD
    -- Foreign Currency fields (NULL if local currency transaction)
    FCCurrencyCode          CHAR(3)         NULL,     -- 'USD', 'EUR', 'GBP'
    AmountFC                DECIMAL(18,4)   NULL,     -- amount in foreign currency
    ExchangeRate            DECIMAL(12,6)   NULL,     -- rate used at posting time
    ExchangeRateSource      VARCHAR(20)     NULL,     -- 'BOOKING_LOCK'/'CHECKIN_LOCK'/'DAILY'/'MANUAL'
    Amount                  DECIMAL(18,2)   NOT NULL, -- local currency (always LKR)

    -- FX gain/loss fields (populated at settlement)
    FXGainLoss              DECIMAL(18,2)   NULL,     -- positive=gain, negative=loss
    FXSettlementRate        DECIMAL(12,6)   NULL,     -- rate at time of settlement payment
    FXGainLossGLPosted      BIT             NULL;
```

### FolioHeader — Rate Lock Fields

```sql
ALTER TABLE FolioHeader ADD
    FCCurrencyCode          CHAR(3)         NULL,     -- primary FC of this folio (if any)
    RateLockPolicy          VARCHAR(20)     NULL,     -- BOOKING_LOCK / CHECKIN_LOCK / DAILY_RATE
    LockedExchangeRate      DECIMAL(12,6)   NULL,     -- set at check-in (if CHECK_IN_LOCK)
    LockedExchangeRateDate  DATE            NULL;     -- when the lock was set
```

### ReservationHeader — FC Agreement Fields

```sql
ALTER TABLE ReservationHeader ADD
    ReservationCurrencyCode CHAR(3)         NULL,     -- 'USD' if booked in FC
    AgreedRateFC            DECIMAL(18,2)   NULL,     -- agreed rate in FC (e.g. USD 100)
    BookingExchangeRate     DECIMAL(12,6)   NULL,     -- rate at time of booking (informational)
    RateLockPolicy          VARCHAR(20)     NULL DEFAULT 'CHECKIN_LOCK';
                                            -- BOOKING_LOCK / CHECKIN_LOCK / DAILY_RATE
```

### ExchangeRateMaster — Daily Rate Table

```sql
CREATE TABLE ExchangeRateMaster (
    ExchangeRateMasterId    INT            IDENTITY(1,1) PRIMARY KEY,
    PropertyId              INT            NOT NULL REFERENCES Property(PropertyId),
    CurrencyCode            CHAR(3)        NOT NULL,    -- 'USD', 'EUR', 'GBP', 'AUD'
    CurrencyName            VARCHAR(50)    NOT NULL,
    RateDate                DATE           NOT NULL,

    -- Three rates — hotel uses different rates for buy vs sell
    BuyRate                 DECIMAL(12,6)  NOT NULL,  -- hotel buys FC from guest (guest pays FC)
    SellRate                DECIMAL(12,6)  NOT NULL,  -- hotel sells FC to guest (hotel pays FC)
    MidRate                 DECIMAL(12,6)  NOT NULL,  -- average, used for posting

    -- Source of the rate
    RateSource              VARCHAR(30)    NOT NULL,  -- CENTRAL_BANK / MANUAL / API_FEED
    IsActive                BIT            NOT NULL DEFAULT 1,
    EnteredByUserId         INT            NOT NULL,
    EnteredOn               DATETIME       NOT NULL DEFAULT GETDATE(),

    CONSTRAINT UQ_ExchangeRate UNIQUE (PropertyId, CurrencyCode, RateDate)
);

-- Lookup: get rate for a currency on a specific date
-- (if no rate for that exact date, use most recent available)
CREATE VIEW vw_ExchangeRateCurrent AS
SELECT
    e1.PropertyId,
    e1.CurrencyCode,
    e1.CurrencyName,
    e1.RateDate,
    e1.BuyRate,
    e1.SellRate,
    e1.MidRate,
    e1.RateSource
FROM ExchangeRateMaster e1
WHERE e1.RateDate = (
    SELECT MAX(e2.RateDate)
    FROM ExchangeRateMaster e2
    WHERE e2.PropertyId = e1.PropertyId
      AND e2.CurrencyCode = e1.CurrencyCode
      AND e2.RateDate <= CAST(GETDATE() AS DATE)
      AND e2.IsActive = 1
);
```

### FXGainLossLog — Tracks All FX Recognition Events

```sql
CREATE TABLE FXGainLossLog (
    FXGainLossLogId         INT            IDENTITY(1,1) PRIMARY KEY,
    PropertyId              INT            NOT NULL,
    FolioHeaderId           INT            NOT NULL REFERENCES FolioHeader(FolioHeaderId),
    FolioTransactionId      INT            NULL,       -- the settlement transaction
    EventType               VARCHAR(20)    NOT NULL,   -- SETTLEMENT / REVALUATION / REVERSAL
    EventDate               DATE           NOT NULL,

    -- The FC position being recognized
    FCCurrencyCode          CHAR(3)        NOT NULL,
    AmountFC                DECIMAL(18,4)  NOT NULL,   -- FC amount involved

    -- Rates involved
    OriginalRate            DECIMAL(12,6)  NOT NULL,   -- rate used at original posting
    SettlementRate          DECIMAL(12,6)  NOT NULL,   -- rate at time of recognition

    -- The gain/loss
    OriginalLKR             DECIMAL(18,2)  NOT NULL,   -- what was posted
    RevaluedLKR             DECIMAL(18,2)  NOT NULL,   -- what it's worth at new rate
    GainLossAmount          DECIMAL(18,2)  NOT NULL,   -- positive=gain, negative=loss
    GainLossType            CHAR(1)        NOT NULL,   -- R=Realized, U=Unrealized

    -- GL posting
    GLPosted                BIT            NOT NULL DEFAULT 0,
    GLPostedOn              DATETIME       NULL,
    GLGainAccountCode       VARCHAR(20)    NULL,
    GLLossAccountCode       VARCHAR(20)    NULL,

    CreatedOn               DATETIME       NOT NULL DEFAULT GETDATE()
);
```

---

## Part 6: The Exact Math — Your Scenario With All Three Policies

```
SCENARIO:
  Reservation: USD 5 total
  Booking rate: 1 USD = 200 LKR
  Rate before Night 4's audit: changes to 300 LKR
  Settlement rate: 290 LKR

═══════════════════════════════════════════════════════════════════════════
POLICY 1: BOOKING LOCK (rate frozen at 200)
═══════════════════════════════════════════════════════════════════════════

  FolioTransaction rows:
  ┌───────┬──────────┬────────┬──────────────┬────────────┬───────────┐
  │ Row   │ Cat  DRCR│ USD    │ Rate Used    │ LKR        │ Date      │
  ├───────┼──────────┼────────┼──────────────┼────────────┼───────────┤
  │ #101  │ R    D   │ 1.0000 │ 200 (locked) │  200.00    │ Mar-10    │
  │ #102  │ R    D   │ 1.0000 │ 200 (locked) │  200.00    │ Mar-11    │
  │ #103  │ R    D   │ 1.0000 │ 200 (locked) │  200.00    │ Mar-12    │
  │ #104  │ R    D   │ 1.0000 │ 200 (locked) │  200.00    │ Mar-13    │
  │ #105  │ R    D   │ 1.0000 │ 200 (locked) │  200.00    │ Mar-14    │
  ├───────┼──────────┼────────┼──────────────┼────────────┼───────────┤
  │       │ Total DR │ 5.0000 │              │ 1,000.00   │           │
  └───────┴──────────┴────────┴──────────────┴────────────┴───────────┘

  GUEST PAYS USD 5 at today's rate 290:
  ┌───────┬──────────┬────────┬──────────────┬────────────┬───────────┐
  │ #501  │ P    C   │ 5.0000 │ 290 (today)  │ 1,450.00   │ Mar-15    │
  │ #502  │ FX   C   │        │              │   450.00   │ Mar-15    │
  │       │ (FX Gain)│        │              │ (1450-1000)│ GAIN      │
  └───────┴──────────┴────────┴──────────────┴────────────┴───────────┘

  FolioBalance after:  1,000 - 1,450 = -450 (credit)
  FX Gain posted:      CR 450 on FolioTransaction (Category='FX')
  Final balance:       0

  GL Mar-15:
    DR  A/R In-House Guests   1,000  (removes the LKR folio balance)
    DR  Cash (USD received)   1,450  (USD 5 × 290 = 1,450 LKR value)
    CR  FX Gain on Exchange     450  (recognized in P&L)
    Net: A/R=0, Cash up 1,450, Revenue up 1,000, FX Gain 450  ✓

═══════════════════════════════════════════════════════════════════════════
POLICY 2: CHECK-IN LOCK (rate frozen at 250 — arrived when rate was 250)
═══════════════════════════════════════════════════════════════════════════

  FolioTransaction rows:
  ┌───────┬──────────┬────────┬──────────────┬────────────┬───────────┐
  │ #101  │ R    D   │ 1.0000 │ 250 (locked) │  250.00    │ Mar-10    │
  │ #102  │ R    D   │ 1.0000 │ 250 (locked) │  250.00    │ Mar-11    │
  │ #103  │ R    D   │ 1.0000 │ 250 (locked) │  250.00    │ Mar-12    │
  │ #104  │ R    D   │ 1.0000 │ 250 (locked) │  250.00    │ Mar-13    │
  │ #105  │ R    D   │ 1.0000 │ 250 (locked) │  250.00    │ Mar-14    │
  ├───────┼──────────┼────────┼──────────────┼────────────┼───────────┤
  │       │ Total DR │ 5.0000 │              │ 1,250.00   │           │
  └───────┴──────────┴────────┴──────────────┴────────────┴───────────┘

  Rate change to 300 on Night 4: NO EFFECT. Lock was at 250.
  Night 4 still posts at 250.

  GUEST PAYS: Two choices:
    (a) Pay USD 5 at LOCKED rate 250 = LKR 1,250 → no FX gain/loss
    (b) Pay LKR 1,250 directly → no FX gain/loss
    (c) Pay USD 5 at MARKET rate 290 = LKR 1,450 → FX gain of 200

  Standard for check-in lock: guest pays at locked rate → no surprise.
  FX gain/loss ONLY if guest pays at different rate than locked rate.

═══════════════════════════════════════════════════════════════════════════
POLICY 3: DAILY RATE (each night uses that night's rate)
═══════════════════════════════════════════════════════════════════════════

  FolioTransaction rows:
  ┌───────┬──────────┬────────┬──────────────┬────────────┬───────────┐
  │ #101  │ R    D   │ 1.0000 │ 200 (Mar-10) │  200.00    │ Mar-10    │
  │ #102  │ R    D   │ 1.0000 │ 220 (Mar-11) │  220.00    │ Mar-11    │
  │ #103  │ R    D   │ 1.0000 │ 250 (Mar-12) │  250.00    │ Mar-12    │
  │ #104  │ R    D   │ 1.0000 │ 300 (Mar-13) │  300.00    │ Mar-13    │  ← rate change
  │ #105  │ R    D   │ 1.0000 │ 290 (Mar-14) │  290.00    │ Mar-14    │
  ├───────┼──────────┼────────┼──────────────┼────────────┼───────────┤
  │       │ Total DR │ 5.0000 │ varies daily │ 1,260.00   │           │
  └───────┴──────────┴────────┴──────────────┴────────────┴───────────┘

  GUEST'S FOLIO SHOWS DIFFERENT AMOUNTS EACH NIGHT.
  This is correct — each night's charge reflects that night's FX rate.
  Guest may be surprised. Transparency required.

  GUEST PAYS USD 5 at today's rate 290:
    USD 5 × 290 = LKR 1,450
    Folio balance: LKR 1,260
    FX Gain: LKR 190 (hotel receives more LKR than posted)

  GUEST PAYS LKR DIRECTLY:
    Guest pays LKR 1,260 (folio amount)
    No FX transaction — all in local currency
    No gain/loss
```

---

## Part 7: Folio Display — What the Guest Sees

```
BOOKING LOCK policy — guest folio at checkout:

══════════════════════════════════════════════════════
GUEST FOLIO — Peter Hansen
Room 205 | Arrival: 10-Mar | Departure: 15-Mar
Currency: USD (Rate locked at booking: 1 USD = 200 LKR)
══════════════════════════════════════════════════════
Date      Description          USD       LKR
────────  ───────────────────  ────────  ──────────
10-Mar    Room Charge          1.00      200.00
10-Mar    Service Tax 9%       0.09       18.00
11-Mar    Room Charge          1.00      200.00
11-Mar    Service Tax 9%       0.09       18.00
12-Mar    Restaurant           2.50      500.00
...
──────────────────────────────────────────────────────
TOTAL OUTSTANDING              8.73     1,746.00
══════════════════════════════════════════════════════
You may pay in USD at rate: 200 LKR/USD
or equivalent in LKR: 1,746.00

IMPORTANT: Exchange rate used = 200 LKR/USD (booking rate)
Current market rate: 290 LKR/USD
You SAVE LKR 797.54 by paying at booking rate in USD.
══════════════════════════════════════════════════════
```

---

## Part 8: Night Audit FX Posting SP

```sql
-- Called for every in-house reservation that has FCCurrencyCode set
-- Determines which rate to use, posts night charge in both currencies

CREATE PROCEDURE NightAudit_Post_NightCharge_FC
    @FolioHeaderId      INT,
    @ReservationId      INT,
    @BusinessDate       DATE,
    @ChargeCodeId       INT,     -- Room Revenue charge code
    @PostedByUserId     INT
AS
BEGIN
    SET NOCOUNT ON;

    -- 1. Get reservation's FC details and rate lock policy
    DECLARE @FCCurrencyCode    CHAR(3),
            @AgreedRateFC      DECIMAL(18,2),
            @RateLockPolicy    VARCHAR(20),
            @LockedRate        DECIMAL(12,6);

    SELECT
        @FCCurrencyCode  = rh.ReservationCurrencyCode,
        @AgreedRateFC    = rh.AgreedRateFC,
        @RateLockPolicy  = rh.RateLockPolicy,
        @LockedRate      = CASE
                             WHEN rh.RateLockPolicy = 'BOOKING_LOCK'  THEN rh.BookingExchangeRate
                             WHEN rh.RateLockPolicy = 'CHECKIN_LOCK'  THEN fh.LockedExchangeRate
                             WHEN rh.RateLockPolicy = 'DAILY_RATE'    THEN NULL  -- resolved below
                           END
    FROM ReservationHeader rh
    JOIN FolioHeader fh ON rh.ReservationId = fh.ReservationId
    WHERE rh.ReservationId = @ReservationId
      AND fh.FolioHeaderId = @FolioHeaderId;

    -- 2. For DAILY_RATE: fetch tonight's rate from ExchangeRateMaster
    DECLARE @RateToUse DECIMAL(12,6);

    IF @RateLockPolicy = 'DAILY_RATE'
    BEGIN
        SELECT @RateToUse = MidRate
        FROM ExchangeRateMaster
        WHERE PropertyId = (SELECT PropertyId FROM FolioHeader WHERE FolioHeaderId = @FolioHeaderId)
          AND CurrencyCode = @FCCurrencyCode
          AND RateDate = (
              SELECT MAX(RateDate)
              FROM ExchangeRateMaster
              WHERE CurrencyCode = @FCCurrencyCode
                AND RateDate <= @BusinessDate
          );
    END
    ELSE
    BEGIN
        SET @RateToUse = @LockedRate;
    END

    -- 3. Get tonight's room rate in FC
    DECLARE @NightRateFC DECIMAL(18,2);
    SELECT @NightRateFC = COALESCE(OverrideRateFC, @AgreedRateFC)
    FROM ReservationRoomRate
    WHERE ReservationId = @ReservationId
      AND BusinessDate = @BusinessDate;

    -- 4. Calculate LKR amount
    DECLARE @LKRAmount DECIMAL(18,2);
    SET @LKRAmount = ROUND(@NightRateFC * @RateToUse, 2);

    -- 5. Insert FolioTransaction
    DECLARE @NewTxnId INT;
    INSERT INTO FolioTransaction (
        FolioHeaderId, BusinessDate, TransactionDate,
        ChargeCodeId, ChargeCodeCategory,
        DRCR, Amount,
        FCCurrencyCode, AmountFC, ExchangeRate, ExchangeRateSource,
        Description, IsNightAuditPosting, IsVoided,
        PostedByUserId, PostedOn
    )
    VALUES (
        @FolioHeaderId, @BusinessDate, GETDATE(),
        @ChargeCodeId, 'R',
        'D', @LKRAmount,
        @FCCurrencyCode, @NightRateFC, @RateToUse, @RateLockPolicy,
        'Room Charge — ' + @FCCurrencyCode + ' ' + CAST(@NightRateFC AS VARCHAR)
            + ' @ ' + CAST(@RateToUse AS VARCHAR),
        1, 0,
        @PostedByUserId, GETDATE()
    );
    SET @NewTxnId = SCOPE_IDENTITY();

    -- 6. Update FolioBalance (in LKR)
    UPDATE FolioBalance
    SET CurrentBalance = CurrentBalance + @LKRAmount,
        LastUpdatedOn = GETDATE(),
        LastTransactionId = @NewTxnId
    WHERE FolioHeaderId = @FolioHeaderId;

    -- 7. Post tax rows (each tax also carries the rate)
    EXEC NightAudit_Post_TaxRows_FC
        @ParentTransactionId = @NewTxnId,
        @FolioHeaderId = @FolioHeaderId,
        @TaxableAmountFC = @NightRateFC,
        @ExchangeRate = @RateToUse,
        @FCCurrencyCode = @FCCurrencyCode,
        @BusinessDate = @BusinessDate,
        @PostedByUserId = @PostedByUserId;
END
```

---

## Part 9: Settlement SP — FX Gain/Loss Recognition

```sql
CREATE PROCEDURE Folio_Settlement_FC
    @FolioHeaderId      INT,
    @PaymentAmountFC    DECIMAL(18,4),  -- amount guest is paying in FC
    @PaymentCurrencyCode CHAR(3),
    @SettlementRate     DECIMAL(12,6),  -- rate at time of payment
    @PaymentMethod      VARCHAR(20),
    @BusinessDate       DATE,
    @SettledByUserId    INT
AS
BEGIN
    SET NOCOUNT ON;
    BEGIN TRANSACTION;

    -- 1. Calculate LKR received
    DECLARE @LKRReceived DECIMAL(18,2);
    SET @LKRReceived = ROUND(@PaymentAmountFC * @SettlementRate, 2);

    -- 2. Get current folio balance (LKR)
    DECLARE @CurrentBalanceLKR DECIMAL(18,2);
    SELECT @CurrentBalanceLKR = CurrentBalance
    FROM FolioBalance WHERE FolioHeaderId = @FolioHeaderId;

    -- 3. Calculate FX gain/loss
    --    Gain: received more LKR than posted (rate went up)
    --    Loss: received less LKR than posted (rate went down)
    DECLARE @FXGainLoss DECIMAL(18,2);
    SET @FXGainLoss = @LKRReceived - @CurrentBalanceLKR;
    -- Positive = gain (hotel receives more LKR than folio balance)
    -- Negative = loss (hotel receives less LKR than folio balance)

    -- 4. Post payment transaction
    DECLARE @PaymentTxnId INT;
    INSERT INTO FolioTransaction (
        FolioHeaderId, BusinessDate, TransactionDate,
        ChargeCodeId, ChargeCodeCategory,
        DRCR, Amount,
        FCCurrencyCode, AmountFC, ExchangeRate, ExchangeRateSource,
        FXGainLoss, FXSettlementRate,
        PaymentMethod, Description,
        IsNightAuditPosting, IsVoided,
        PostedByUserId, PostedOn
    )
    VALUES (
        @FolioHeaderId, @BusinessDate, GETDATE(),
        NULL, 'P',
        'C', @LKRReceived,
        @PaymentCurrencyCode, @PaymentAmountFC, @SettlementRate, 'SETTLEMENT',
        @FXGainLoss, @SettlementRate,
        @PaymentMethod, 'Settlement — ' + @PaymentCurrencyCode + ' '
            + CAST(@PaymentAmountFC AS VARCHAR) + ' @ ' + CAST(@SettlementRate AS VARCHAR),
        0, 0,
        @SettledByUserId, GETDATE()
    );
    SET @PaymentTxnId = SCOPE_IDENTITY();

    -- 5. If FX Gain/Loss, post as separate adjustment to zero the balance
    IF ABS(@FXGainLoss) > 0
    BEGIN
        INSERT INTO FolioTransaction (
            FolioHeaderId, BusinessDate, TransactionDate,
            ChargeCodeId, ChargeCodeCategory,
            DRCR, Amount, Description,
            IsNightAuditPosting, IsVoided,
            ParentTransactionId,
            PostedByUserId, PostedOn
        )
        VALUES (
            @FolioHeaderId, @BusinessDate, GETDATE(),
            NULL,
            CASE WHEN @FXGainLoss > 0 THEN 'FG' ELSE 'FL' END,  -- FG=FX Gain, FL=FX Loss
            CASE WHEN @FXGainLoss > 0 THEN 'C'  ELSE 'D'  END,  -- Gain=CR (reduces balance), Loss=DR
            ABS(@FXGainLoss),
            CASE WHEN @FXGainLoss > 0
                 THEN 'FX Gain on Settlement — Rate moved ' + CAST(@SettlementRate AS VARCHAR)
                 ELSE 'FX Loss on Settlement — Rate moved ' + CAST(@SettlementRate AS VARCHAR)
            END,
            0, 0,
            @PaymentTxnId,
            @SettledByUserId, GETDATE()
        );

        -- Log the FX event
        INSERT INTO FXGainLossLog (
            PropertyId, FolioHeaderId, FolioTransactionId,
            EventType, EventDate,
            FCCurrencyCode, AmountFC,
            OriginalRate, SettlementRate,
            OriginalLKR, RevaluedLKR, GainLossAmount, GainLossType
        )
        SELECT
            PropertyId,
            @FolioHeaderId, @PaymentTxnId,
            'SETTLEMENT', @BusinessDate,
            @PaymentCurrencyCode, @PaymentAmountFC,
            (SELECT AVG(ExchangeRate) FROM FolioTransaction
             WHERE FolioHeaderId = @FolioHeaderId AND FCCurrencyCode = @PaymentCurrencyCode
               AND DRCR = 'D' AND IsVoided = 0),
            @SettlementRate,
            @CurrentBalanceLKR, @LKRReceived, @FXGainLoss, 'R'  -- R=Realized
        FROM FolioHeader WHERE FolioHeaderId = @FolioHeaderId;
    END

    -- 6. Zero FolioBalance and close folio
    UPDATE FolioBalance SET CurrentBalance = 0 WHERE FolioHeaderId = @FolioHeaderId;
    UPDATE FolioHeader SET Status = 'S', SettledOn = GETDATE(), SettledByUserId = @SettledByUserId
    WHERE FolioHeaderId = @FolioHeaderId;

    -- 7. Post GL entries
    EXEC GL_Post_FCSettlement
        @FolioHeaderId = @FolioHeaderId,
        @LKRAmount = @CurrentBalanceLKR,
        @LKRReceived = @LKRReceived,
        @FXGainLoss = @FXGainLoss,
        @PaymentMethod = @PaymentMethod,
        @BusinessDate = @BusinessDate;

    COMMIT TRANSACTION;
END
```

---

## Part 10: The Complete GL Picture for FX

```
SCENARIO: 5 nights, BOOKING LOCK at 200
  Posted: LKR 1,000 (5 × 200)
  Received: USD 5 @ 300 = LKR 1,500
  FX Gain: LKR 500

GL ENTRIES ACROSS THE STAY:
──────────────────────────────────────────────────────────────────────────
EACH NIGHT (via night audit GL posting):
  DR  A/R In-House Guests     200/night   (guest owes us more)
  CR  Room Revenue             200/night   (we earn revenue in LKR)

TOTAL AFTER 5 NIGHTS:
  A/R In-House Guests:  1,000 DR
  Room Revenue:         1,000 CR

AT SETTLEMENT:
  DR  Foreign Currency Cash    1,500   (USD 5 in cash drawer, worth 1,500 LKR today)
  CR  A/R In-House Guests      1,000   (clears what guest owed)
  CR  FX Gain on Exchange        500   (recognized in P&L as FX income)

FINAL BALANCES:
  A/R In-House Guests:    0       ✓ fully collected
  Room Revenue:       1,000       ✓ revenue recognized
  FX Gain:              500       ✓ P&L FX income
  Cash Drawer:        1,500       ✓ physical USD worth 1,500 LKR

──────────────────────────────────────────────────────────────────────────
SCENARIO: Same stay, rate FELL from 200 → 150 at settlement
  Posted: LKR 1,000
  Received: USD 5 @ 150 = LKR 750
  FX Loss: LKR 250

AT SETTLEMENT:
  DR  Foreign Currency Cash      750   (USD 5 worth only 750 LKR now)
  DR  FX Loss on Exchange        250   (P&L loss — rate moved against hotel)
  CR  A/R In-House Guests      1,000   (clears full LKR folio balance)

FINAL BALANCES:
  A/R In-House Guests:    0       ✓ cleared
  Cash Drawer:          750       (physically received USD)
  FX Loss:             -250       (P&L hit)
```

---

## Part 11: What Is Mandatory vs Optional?

```
MANDATORY (system cannot work without these):
──────────────────────────────────────────────────────────────────────────
✓ ExchangeRateMaster updated DAILY
  → Without today's rate, night audit cannot post any FC reservation
  → System should BLOCK night audit if rate not entered for today

✓ AmountFC + ExchangeRate stored on every FC transaction
  → Needed for audit, reconciliation, FX report
  → Reversals must use SAME rates as original (not today's rate)

✓ FX Gain/Loss posted at SETTLEMENT
  → Without this, folio doesn't reach zero balance
  → GL A/R doesn't clear

OPTIONAL (policy decision per hotel):
──────────────────────────────────────────────────────────────────────────
○ Rate Lock Policy
  → Default: CHECK_IN_LOCK is safest for guests (no surprises)
  → BOOKING_LOCK: offered as premium to corporate clients
  → DAILY_RATE: preferred by finance teams for accurate accrual

○ Mid-Stay FX Revaluation
  → Most hotels: NO (too complex, confuses guests)
  → Chains with large FC exposure: YES at month end (in GL only)
  → Never in the hotel PMS folio tables — only in GL accounting system

○ Showing both currencies on folio printout
  → Strongly recommended for FC guests
  → Guest should see: USD 1.00 | LKR 200.00 per line

○ Rate Change Notification to Guest
  → DAILY_RATE policy: should show guest that tonight's charge differs from
    yesterday's charge (same USD amount, different LKR)
  → Avoids dispute at checkout
```

---

## Part 12: The Folio Statement in Two Currencies

```
GUEST FOLIO STATEMENT — DAILY RATE POLICY
══════════════════════════════════════════════════════════════════════════════
Guest: Peter Hansen           Room: 205       Stay: 10-Mar to 15-Mar
Currency: USD (Daily market rate applied each night)
══════════════════════════════════════════════════════════════════════════════

Date      Description                 USD Amount    Rate    LKR Amount
────────  ──────────────────────────  ──────────    ──────  ──────────
10-Mar    Room Charge                      1.00      200      200.00
10-Mar    Service Tax 9%                   0.09      200       18.00
11-Mar    Room Charge                      1.00      220      220.00
11-Mar    Service Tax 9%                   0.09      220       19.80
12-Mar    Room Charge                      1.00      250      250.00
12-Mar    Service Tax 9%                   0.09      250       22.50
13-Mar    Room Charge                      1.00      300      300.00  ← rate changed
13-Mar    Service Tax 9%                   0.09      300       27.00
14-Mar    Room Charge                      1.00      290      290.00
14-Mar    Service Tax 9%                   0.09      290       26.10
────────  ──────────────────────────  ──────────    ──────  ──────────
          TOTAL DUE                        5.45     varies   1,373.40

══════════════════════════════════════════════════════════════════════════════
PAYMENT OPTIONS:
  Pay in USD at today's rate (290): USD 5.45 → LKR 1,580.50  [rate gain to hotel]
  Pay in LKR (folio total):      LKR 1,373.40                 [no FX transaction]
══════════════════════════════════════════════════════════════════════════════
Note: Exchange rates used are per hotel policy (Central Bank daily rate).
      Rates applied: 10-Mar=200, 11-Mar=220, 12-Mar=250, 13-Mar=300, 14-Mar=290
══════════════════════════════════════════════════════════════════════════════
```

---

## Summary: The Decision Matrix

```mermaid
flowchart TD
    A["Reservation placed\nin foreign currency?"]
    A -- No --> B["Normal flow\nAll amounts in LKR only"]
    A -- Yes --> C{Rate lock policy?}

    C -- BOOKING_LOCK --> D["Lock rate now\nReservationHeader.BookingExchangeRate\nAll future postings use this rate\nGuest bill predictable"]
    C -- CHECKIN_LOCK --> E["Rate locked at check-in\nFolioHeader.LockedExchangeRate set\nStay rate predictable\nBooking-to-arrival risk on hotel"]
    C -- DAILY_RATE --> F["ExchangeRateMaster consulted\nevery night audit\nBill changes nightly\nAccounting most accurate"]

    D & E & F --> G["FolioTransaction stores:\nAmountFC, ExchangeRate, Amount(LKR)"]

    G --> H{Rate changes\nmid-stay?}
    H -- BOOKING_LOCK --> I["No effect\nPosted rows unchanged\nFuture rows still use booking rate"]
    H -- CHECKIN_LOCK --> J["No effect\nPosted rows unchanged\nFuture rows still use check-in rate"]
    H -- DAILY_RATE --> K["Posted rows unchanged (NEVER)\nFuture nights use NEW rate\nDifference visible in nightly amounts"]

    I & J & K --> L["Settlement:\nGuest pays FC or LKR\nSystem calculates FX Gain/Loss\nGain/Loss posted + logged\nGL: FX Gain/Loss account receives entry"]
```

---

*File: 26_Foreign_Currency_Reservations_FX_Rate_Handling.md*
*Created: 2026-03-13*
*Project: Scienter Hotel ERP — Guest Ledger Module*
*Scenarios: Booking lock, Check-in lock, Daily rate, Rate change mid-stay, FX gain/loss at settlement*
