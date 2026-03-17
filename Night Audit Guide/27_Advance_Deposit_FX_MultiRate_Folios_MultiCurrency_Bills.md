# 27 — Advance Deposit in FC, Multi-Rate Folios, Consolidated Group Bills, Multi-Currency Display

> Advance paid USD 500 when rate=100. Now rate=200. How applied?
> 5 reservations each checked in at different rates (210, 220...).
> Previous room folios transferred into current reservation.
> How does the final bill look? What do modern systems show?

---

## Part 1: Advance Deposit Paid in FC — What Happens When Rate Changes?

### The Core Problem

```
TIMELINE:
  January  — Guest books. Pays USD 500 advance. Rate = 100 LKR/USD.
             Hotel receives: LKR 50,000 (cash in hand)

  March    — Guest checks in. Rate now = 200 LKR/USD.
             USD 500 is NOW worth: LKR 100,000

  QUESTION: How much credit does guest get on their folio?
             LKR 50,000 (what hotel received)?
             LKR 100,000 (what USD 500 is worth today)?
```

### Two Industry Approaches

```
═══════════════════════════════════════════════════════════════════════════════
APPROACH A — Apply at RECEIPT RATE (standard, most common)
═══════════════════════════════════════════════════════════════════════════════

Logic: Hotel received LKR 50,000. That's what it applies to the folio.
       The rate change is the hotel's business — not passed to guest.
       FX Gain on deposit stays with the hotel.

FolioTransaction at check-in:
  CR  50,000 LKR  Category='A'  Advance Deposit Applied
  AmountFC = 500 USD, ExchangeRate = 100 (RECEIPT RATE), Amount = 50,000

GL Entry:
  DR  Advance Deposit Liability   50,000  (liability discharged)
  CR  A/R In-House Guests         50,000  (applied to folio)

FX Gain Recognition (separate GL entry):
  DR  Advance Deposit Liability (FX portion)   50,000
      (the deposit was carried at LKR 50,000 on the books)
  CR  FX Gain on Advance Deposits              50,000
      (USD 500 × (200-100) = 50,000 LKR gain — recognized now)

Guest sees on folio:
  Advance Deposit Applied:    -50,000 LKR
  Guest still owes:           whatever the room charges are - 50,000

═══════════════════════════════════════════════════════════════════════════════
APPROACH B — Apply at CURRENT RATE (guest-friendly, used by some luxury hotels)
═══════════════════════════════════════════════════════════════════════════════

Logic: Guest paid USD 500. USD 500 today = LKR 100,000. Pass the benefit.
       Hotel takes the FX loss as a cost of doing business (customer retention).

FolioTransaction at check-in:
  CR  100,000 LKR  Category='A'  Advance Deposit Applied
  AmountFC = 500 USD, ExchangeRate = 200 (TODAY's rate), Amount = 100,000

FolioTransaction (FX Loss):
  DR   50,000 LKR  Category='FL'  FX Loss on Advance Deposit
       (hotel paid out 100,000 but only received 50,000 — 50,000 loss)

GL Entry:
  DR  Advance Deposit Liability   50,000  (what was held)
  DR  FX Loss on Exchange         50,000  (P&L loss)
  CR  A/R In-House Guests        100,000  (full current value applied)

Guest sees on folio:
  Advance Deposit Applied:   -100,000 LKR
  Guest's balance is LOWER  (better for guest)

═══════════════════════════════════════════════════════════════════════════════
WHICH APPROACH IS STANDARD?

APPROACH A — Receipt rate:
  → IFRS 9 / IAS 21 compliant (financial instrument at transaction date rate)
  → Used by: Opera, Protel, IDS Next, Cloudbeds, most professional systems
  → Recommended for B2B / corporate clients

APPROACH B — Current rate:
  → Used by some luxury brands as a competitive differentiator
  → "Your USD is always worth today's rate at our hotel"
  → Marketing advantage, accounting complexity

SYSTEM SETTING:
  Property.AdvanceDepositFXPolicy = 'RECEIPT_RATE' or 'CURRENT_RATE'
```

### The Advance Deposit Tables — FX Fields

```sql
ALTER TABLE AdvanceDeposit ADD
    FCCurrencyCode          CHAR(3)         NULL,
    AmountFC                DECIMAL(18,4)   NULL,
    ExchangeRateAtReceipt   DECIMAL(12,6)   NULL,
    AmountLKR               DECIMAL(18,2)   NOT NULL,  -- cash actually received
    FXApplicationPolicy     VARCHAR(20)     NULL;      -- RECEIPT_RATE / CURRENT_RATE

ALTER TABLE AdvanceDepositPayment ADD
    FCCurrencyCode          CHAR(3)         NULL,
    AmountFC                DECIMAL(18,4)   NULL,
    ExchangeRateAtPayment   DECIMAL(12,6)   NULL,
    AmountLKR               DECIMAL(18,2)   NOT NULL;
```

---

## Part 2: Multiple Reservations Checked In at Different Rates — Group Scenario

### The Scenario

```
GROUP: Ministry of Tourism Conference
  5 rooms booked. Guests arrive on DIFFERENT days. All charges go to MASTER FOLIO.

  Room 101 — Smith    checks in Day 1  Rate = 200 LKR/USD
  Room 102 — Jones    checks in Day 2  Rate = 210 LKR/USD
  Room 103 — Brown    checks in Day 3  Rate = 220 LKR/USD
  Room 104 — Lee      checks in Day 4  Rate = 230 LKR/USD
  Room 105 — Müller   checks in Day 5  Rate = 240 LKR/USD

  Policy: CHECKIN_LOCK (each guest locked at their check-in rate)
  All room charges transferred to MASTER FOLIO at checkout.
```

### What Happens at Each Night Audit

```
Night 1:
  Room 101 FolioTransaction: DR USD 100 × 200 = LKR 20,000

Night 2:
  Room 101 FolioTransaction: DR USD 100 × 200 = LKR 20,000  (still Smith's rate)
  Room 102 FolioTransaction: DR USD 100 × 210 = LKR 21,000  (Jones's rate)

Night 3:
  Room 101: DR 20,000  (200)
  Room 102: DR 21,000  (210)
  Room 103: DR USD 100 × 220 = LKR 22,000  (Brown's rate)
... and so on
```

### At Checkout: Transfer to Master Folio

```
Each room's charges are transferred via Folio-to-Folio Transfer (Category X/Y).
The TRANSFER rows carry the LKR amount — they do NOT re-convert at a new rate.

RULE: When a FolioTransaction is transferred, the Amount (LKR) moves as-is.
      The exchange rate is FROZEN at the time of original posting.
      Transfer does not trigger a rate conversion.

MASTER FOLIO after all transfers:
┌─────────────────────────────────────────────────────────────────────────────┐
│  Transaction rows in Master Folio                                           │
├──────────┬────────────────────────────────┬────────┬──────────┬────────────┤
│ Date     │ Description                    │ USD    │ Rate     │ LKR        │
├──────────┼────────────────────────────────┼────────┼──────────┼────────────┤
│ Transfer │ From Room 101 — Smith          │        │          │  60,000    │ (3 nights × 20,000)
│ Transfer │ From Room 102 — Jones          │        │          │  42,000    │ (2 nights × 21,000)
│ Transfer │ From Room 103 — Brown          │        │          │  22,000    │ (1 night × 22,000)
│ Transfer │ From Room 104 — Lee            │        │          │  23,000    │ (1 night × 23,000)
│ Transfer │ From Room 105 — Müller         │        │          │  24,000    │ (1 night × 24,000)
│          │ Conference Room Hire           │        │          │  50,000    │ (LKR direct charge)
│          │ F&B — Welcome Dinner           │        │          │  35,000    │ (LKR direct charge)
├──────────┼────────────────────────────────┼────────┼──────────┼────────────┤
│          │ TOTAL                          │        │          │ 256,000    │
└──────────┴────────────────────────────────┴────────┴──────────┴────────────┘

Problem: The USD amounts are LOST when transferred — we only see LKR.
Solution: Transfer rows should carry the original FC info.
```

### Better Transfer Design — Preserve FC Info

```sql
-- When transferring, copy the FC fields from original transactions

INSERT INTO FolioTransaction (
    FolioHeaderId,          -- TARGET folio (master)
    BusinessDate,
    ChargeCodeId, ChargeCodeCategory,
    DRCR, Amount,           -- LKR amount, transferred as-is
    FCCurrencyCode,         -- CARRY FORWARD from original
    AmountFC,               -- CARRY FORWARD from original
    ExchangeRate,           -- CARRY FORWARD from original (the rate it was posted at)
    ExchangeRateSource,     -- 'TRANSFERRED_FROM_FOLIO_' + source folio id
    Description,
    LinkedTransactionId,    -- links to the Transfer OUT row
    OriginalFolioHeaderId,  -- NEW FIELD: where this charge originally came from
    OriginalTransactionId,  -- NEW FIELD: the original FolioTransaction that was charged
    ...
)
SELECT
    @TargetFolioHeaderId,
    CAST(GETDATE() AS DATE),
    ChargeCodeId, 'Y',      -- Transfer IN
    'D', Amount,            -- same LKR
    FCCurrencyCode,
    AmountFC,
    ExchangeRate,           -- original rate preserved
    'TRANSFERRED_FROM_' + CAST(@SourceFolioHeaderId AS VARCHAR),
    'Transfer from Room ' + @SourceRoomNo + ' — ' + Description,
    ...
FROM FolioTransaction
WHERE FolioTransactionId = @OriginalTransactionId;

-- NEW FIELDS on FolioTransaction:
ALTER TABLE FolioTransaction ADD
    OriginalFolioHeaderId   INT NULL REFERENCES FolioHeader(FolioHeaderId),
    OriginalTransactionId   INT NULL REFERENCES FolioTransaction(FolioTransactionId);
    -- Tracks: "this transferred charge originally came from that folio/transaction"
```

---

## Part 3: The Master Group Invoice — What Does It Show?

### Three Levels of Invoice Display (Modern Systems)

```
LEVEL 1 — SUMMARY INVOICE (what company usually wants)
  One number per category. No line-by-line detail.
  Legal invoice for payment.

LEVEL 2 — DETAIL INVOICE (for their finance department)
  Every charge listed with date, description, amount.
  FC amounts shown if applicable.

LEVEL 3 — GUEST BREAKDOWN INVOICE (for their HR/expense tracking)
  Subtotal per guest/room. Shows which guest incurred what cost.
```

### Level 2 Detail Invoice — How Modern Systems Display Multi-Rate FC Charges

```
══════════════════════════════════════════════════════════════════════════════
INVOICE #INV-2026-0892
Ministry of Tourism — Group Conference
Check-out Date: 15-Mar-2026
══════════════════════════════════════════════════════════════════════════════

DATE        ROOM  GUEST       DESCRIPTION          FC AMT   RATE    LKR AMT
──────────  ────  ──────────  ───────────────────  ───────  ──────  ────────
10-Mar      101   Smith       Room Charge          USD 100   200    20,000
10-Mar      101   Smith       Service Tax 9%       USD   9   200     1,800
10-Mar      101   Smith       VAT 12%              USD  12   200     2,400
11-Mar      101   Smith       Room Charge          USD 100   200    20,000
11-Mar      101   Smith       Service Tax 9%       USD   9   200     1,800
11-Mar      102   Jones       Room Charge          USD 100   210    21,000
11-Mar      102   Jones       Service Tax 9%       USD   9   210     1,890
12-Mar      101   Smith       Room Charge          USD 100   200    20,000
12-Mar      102   Jones       Room Charge          USD 100   210    21,000
12-Mar      103   Brown       Room Charge          USD 100   220    22,000
15-Mar      ALL   —           Conference Room      —        —       50,000
15-Mar      ALL   —           Welcome Dinner       —        —       35,000
                              [... more lines ...]
──────────────────────────────────────────────────────────────────────────
SUBTOTAL ROOM CHARGES (FC):        USD 500 (at various rates)  = 131,000
SUBTOTAL TAXES (FC):               USD  45 (at various rates)  =  11,790
SUBTOTAL LOCAL CURRENCY CHARGES:                               =  85,000
──────────────────────────────────────────────────────────────────────────
TOTAL DUE:                                                     LKR 256,000

CURRENCY SUMMARY:
  USD charges:    500.00 USD at rates 200–240     = LKR 131,000 (avg rate 222)
  LKR charges:    direct LKR postings             = LKR 125,000
  TOTAL:                                            LKR 256,000

ADVANCE DEPOSIT APPLIED:
  Paid Jan-15: USD 500 @ rate 100 (receipt rate) = LKR  50,000
BALANCE DUE:                                        LKR 206,000
══════════════════════════════════════════════════════════════════════════════
Payment due: 30 days | Bank: XYZ Bank | Account: 001-234567
══════════════════════════════════════════════════════════════════════════════
```

### Guest Breakdown Section (Level 3 — Optional)

```
GUEST BREAKDOWN:
──────────────────────────────────────────────────────────────────────────
Room 101 — Smith, John        3 nights × USD 100 = USD 300      LKR  60,000
                              Taxes on above                    LKR   5,400
                              Subtotal Smith:                   LKR  65,400
Room 102 — Jones, Mary        2 nights × USD 100 = USD 200      LKR  42,000
                              Taxes on above                    LKR   3,780
                              Subtotal Jones:                   LKR  45,780
[... each guest ...]
──────────────────────────────────────────────────────────────────────────
Shared Charges (Conference, F&B):                               LKR  85,000
GRAND TOTAL:                                                    LKR 256,000
```

---

## Part 4: Multi-Currency on the SAME Bill

### When Does This Happen?

```
A SINGLE GUEST'S folio can have charges in multiple currencies if:

1. Mini-bar charged in LKR (local system)
   Room rate agreed in USD
   Spa treatment charged in EUR (spa uses different rate list)
   Telephone charged in LKR
   → One folio: USD charges + EUR charges + LKR charges

2. International conference guest:
   Room in USD (group rate)
   Incidentals in LKR
   Airport transfer in SGD (booked via external)
   → Three currencies on one bill

3. OTA booking with prepaid room (OTA paid in GBP to hotel)
   → Hotel has GBP credit from OTA, guest incidentals in LKR
   → Complex — handled by OTA settlement model separately
```

### How Modern Systems Display Multi-Currency on One Bill

```mermaid
flowchart TD
    subgraph BILL["Single Folio — Multiple Currencies"]
        T1["FolioTransaction #1\nRoom Charge USD 100 × 200 = LKR 20,000"]
        T2["FolioTransaction #2\nSpa EUR 80 × 250 = LKR 20,000"]
        T3["FolioTransaction #3\nMinibar LKR 3,500 (no FC)"]
        T4["FolioTransaction #4\nRestaurant LKR 8,200 (no FC)"]
        T5["FolioTransaction #5\nTax on Room USD 9 × 200 = LKR 1,800"]
        T6["FolioTransaction #6\nTax on Spa EUR 7.2 × 250 = LKR 1,800"]
    end

    subgraph DISPLAY["Bill Display Options"]
        D1["VIEW A: LKR ONLY\nAll amounts in LKR\nFC shown in brackets as reference"]
        D2["VIEW B: ORIGINAL CURRENCY\nEach line in its own currency\nLKR equivalent in second column"]
        D3["VIEW C: GUEST PREFERRED CURRENCY\nAll converted to USD at today's rate\nFor guest's home expense reporting"]
    end

    subgraph SUMMARY["Currency Summary Block"]
        S1["USD charges: 109.00 @ avg 200 = LKR 21,800"]
        S2["EUR charges:  87.20 @ avg 250 = LKR 21,800"]
        S3["LKR charges: direct = LKR 11,700"]
        S4["TOTAL: LKR 55,300"]
    end

    BILL --> DISPLAY
    BILL --> SUMMARY
```

### The Actual Invoice — Multi-Currency Display

```
══════════════════════════════════════════════════════════════════════════════════
FOLIO STATEMENT — VIEW B (Original Currency + LKR Equivalent)
Guest: Klaus Müller  |  Room 302  |  Arrival: 10-Mar  |  Departure: 14-Mar
══════════════════════════════════════════════════════════════════════════════════

DATE      DESCRIPTION                    ORIG CURRENCY   RATE     LKR
────────  ─────────────────────────────  ─────────────   ──────   ────────
10-Mar    Room Charge                    USD  100.00      200      20,000
10-Mar    Service Tax (9%)               USD    9.00      200       1,800
10-Mar    VAT (12%)                      USD   12.00      200       2,400
10-Mar    Spa — Deep Tissue Massage      EUR   80.00      250      20,000
10-Mar    Spa VAT (12%)                  EUR    9.60      250       2,400
10-Mar    Mini-bar                       LKR    3,500       —        3,500
11-Mar    Room Charge                    USD  100.00      205      20,500
11-Mar    Service Tax (9%)               USD    9.00      205       1,845
11-Mar    Restaurant — Dinner            LKR    8,200       —        8,200
12-Mar    Room Charge                    USD  100.00      210      21,000
12-Mar    Service Tax (9%)               USD    9.00      210       1,890
13-Mar    Room Charge                    USD  100.00      215      21,500
13-Mar    Service Tax (9%)               USD    9.00      215       1,935
────────  ─────────────────────────────  ─────────────   ──────   ────────
          TOTALS:

CURRENCY SUMMARY:
  USD:  448.00 (at rates 200–215)                                  86,870
  EUR:   89.60 (at rates 250)                                      22,400
  LKR:  11,700 (direct charges)                                    11,700
                                                                  ────────
TOTAL CHARGES:                                                    120,970

ADVANCE DEPOSIT APPLIED:
  USD 500 @ receipt rate 100 (paid Jan-15):                       -50,000
                                                                  ────────
BALANCE DUE:                                                   LKR 70,970
══════════════════════════════════════════════════════════════════════════════════

PAYMENT OPTIONS:
  Pay in LKR:                                             LKR 70,970.00
  Pay in USD (today's rate 215):                          USD   330.09
  Pay in EUR (today's rate 255):                          EUR   278.31
  Pay in GBP (today's rate 270):                          GBP   262.85
══════════════════════════════════════════════════════════════════════════════════
Exchange rates as of 14-Mar-2026 (Source: Central Bank of Sri Lanka)
This invoice is issued in LKR. FC amounts are for reference only.
VAT Reg No: 123-456-789
══════════════════════════════════════════════════════════════════════════════════
```

---

## Part 5: The "View in My Currency" Feature (Modern Systems)

### What Mews, Opera Cloud, Apaleo Offer

```
GUEST PORTAL / APP — Currency Switcher:

  "View bill in:" [LKR ▼] ← dropdown: LKR / USD / EUR / GBP / AUD / SGD

  When guest selects USD:
    Every LKR amount on the bill is CONVERTED to USD at today's rate.
    This is for DISPLAY ONLY — not the actual charge.
    Legal invoice remains in LKR.

  Note shown: "Converted to USD at today's rate (1 USD = 215 LKR) for reference only.
               Your card will be charged in LKR. The USD amount on your card statement
               depends on your bank's conversion rate."
```

### The Query Behind Currency View

```sql
-- Get folio display in requested display currency
-- @DisplayCurrencyCode: guest's preferred view currency
-- @DisplayRate: today's rate for that currency

SELECT
    ft.BusinessDate,
    ft.Description,
    -- Original posting (what was actually charged)
    ft.FCCurrencyCode                   AS OriginalCurrency,
    ft.AmountFC                         AS OriginalAmount,
    ft.ExchangeRate                     AS RateUsed,
    ft.Amount                           AS LKRAmount,
    -- Display in requested currency (INFORMATIONAL ONLY)
    @DisplayCurrencyCode                AS DisplayCurrency,
    ROUND(ft.Amount / @DisplayRate, 2)  AS DisplayAmount,
    @DisplayRate                        AS DisplayRate
FROM FolioTransaction ft
WHERE ft.FolioHeaderId = @FolioHeaderId
  AND ft.IsVoided = 0
ORDER BY ft.BusinessDate, ft.PostedOn;

-- Currency summary block
SELECT
    COALESCE(ft.FCCurrencyCode, 'LKR')  AS Currency,
    SUM(CASE WHEN ft.DRCR = 'D' THEN ft.AmountFC  ELSE 0 END) AS TotalChargesFC,
    AVG(ft.ExchangeRate)                AS AvgRate,
    SUM(CASE WHEN ft.DRCR = 'D' THEN ft.Amount    ELSE 0 END) AS TotalChargesLKR
FROM FolioTransaction ft
WHERE ft.FolioHeaderId = @FolioHeaderId
  AND ft.IsVoided = 0
  AND ft.ChargeCodeCategory NOT IN ('P', 'A')  -- exclude payments for charge summary
GROUP BY COALESCE(ft.FCCurrencyCode, 'LKR');
```

---

## Part 6: The Legal Restrictions Modern Systems Must Follow

### Rule 1 — Invoice Must Be in Local Currency

```
COUNTRY             REQUIREMENT
──────────────────  ──────────────────────────────────────────────────────────
Sri Lanka           Invoice total must be in LKR.
                    FC amounts may appear as reference only.
                    VAT return filed in LKR.

UAE (AED)           Invoice in AED. USD shown for reference (AED pegged to USD).

EU / Euro zone      Invoice in EUR. Other currencies shown in brackets.

USA                 Invoice in USD. Foreign currency reference optional.

GENERAL RULE:       Tax invoice = local currency = mandatory.
                    Foreign currency equivalent = optional reference.
```

### Rule 2 — Tax Always Calculated on LKR Amount

```
CORRECT:
  Room Rate USD 100 × rate 200 = LKR 20,000
  Service Tax 9% of LKR 20,000 = LKR 1,800 ← tax computed on LKR

WRONG (common mistake):
  Service Tax 9% of USD 100 = USD 9 → then convert USD 9 × 200 = LKR 1,800
  → Same number here, but rate change will cause mismatch:
  If rate = 210: LKR 9 × 210 = LKR 1,890 → but tax should be on 21,000 × 9% = LKR 1,890 ✓
  Works ONLY if tax is computed AFTER rate conversion, not before.

TAX RULE: ALWAYS compute tax on LKR amount (post-conversion).
          Tax rate × LKR amount = LKR tax amount.
          The FC equivalent of the tax is informational only.
```

### Rule 3 — Advance Deposit: Rate at Receipt, Not Application

```
IFRS 9 / IAS 21: Financial liabilities measured at transaction date rate.
  Advance deposit = financial liability (hotel owes the service)
  Measured at the LKR received on the day of receipt.
  When applied: apply the LKR amount received, not the current FC value.

EXCEPTION: If hotel's policy is current rate (Approach B in Part 1) —
           this must be disclosed in financial notes as an accounting policy
           and must be consistent (cannot switch between reservations).
```

### Rule 4 — Realized vs Unrealized FX

```
REALIZED FX:    Recognized when CASH TRANSACTION occurs (payment received/made)
                Must be in P&L for the period it occurred.
                Hotel PMS posts this automatically at settlement.

UNREALIZED FX:  Open FC receivables (outstanding folio balances) at period end.
                Must be measured at period-end rate (IAS 21).
                Hotel PMS does NOT do this automatically.
                Accountant adjusts in GL at month/year end.
                Reversed at start of next period.

GL ACCOUNTS NEEDED:
  FX Gain on Exchange (P&L — income)
  FX Loss on Exchange (P&L — expense)
  Unrealized FX Gain (P&L — income, reversed next period)
  Unrealized FX Loss (P&L — expense, reversed next period)
```

### Rule 5 — Reporting to Central Bank (Large Transactions)

```
Many countries require reporting of large FC cash transactions:
  Example Sri Lanka: FC cash > USD 10,000 must be reported to Central Bank.

NEW TABLE: FCCashTransactionReport
  ReportId, PropertyId FK,
  FolioTransactionId FK,
  TransactionDate, AmountFC, CurrencyCode,
  GuestProfileId FK, PassportNo,
  ReportedToCentralBank BIT, ReportedOn DATETIME,
  ReportReferenceNo VARCHAR(50)

System AUTO-FLAGS any FC cash transaction above threshold.
Manager reviews and submits report.
```

---

## Part 7: The Complete FX-Aware Folio System — Table Map

```mermaid
erDiagram

    ExchangeRateMaster {
        int     ExchangeRateMasterId    PK
        int     PropertyId              FK
        char    CurrencyCode
        date    RateDate
        decimal BuyRate
        decimal SellRate
        decimal MidRate
        string  RateSource
    }

    ReservationHeader {
        int     ReservationId           PK
        char    ReservationCurrencyCode
        decimal AgreedRateFC
        decimal BookingExchangeRate
        string  RateLockPolicy
    }

    AdvanceDeposit {
        int     AdvanceDepositId        PK
        int     ReservationId           FK
        char    FCCurrencyCode
        decimal AmountFC
        decimal ExchangeRateAtReceipt
        decimal AmountLKR
        string  FXApplicationPolicy
    }

    FolioHeader {
        int     FolioHeaderId           PK
        int     ReservationId           FK
        char    FCCurrencyCode
        string  RateLockPolicy
        decimal LockedExchangeRate
        date    LockedExchangeRateDate
    }

    FolioTransaction {
        int     FolioTransactionId      PK
        int     FolioHeaderId           FK
        char    ChargeCodeCategory
        char    DRCR
        decimal Amount
        char    FCCurrencyCode
        decimal AmountFC
        decimal ExchangeRate
        string  ExchangeRateSource
        decimal FXGainLoss
        int     OriginalFolioHeaderId   FK
        int     OriginalTransactionId   FK
    }

    FXGainLossLog {
        int     FXGainLossLogId         PK
        int     FolioHeaderId           FK
        char    FCCurrencyCode
        decimal AmountFC
        decimal OriginalRate
        decimal SettlementRate
        decimal GainLossAmount
        char    GainLossType
    }

    FCCashTransactionReport {
        int     ReportId                PK
        int     FolioTransactionId      FK
        decimal AmountFC
        char    CurrencyCode
        bit     ReportedToCentralBank
    }

    Property {
        int     PropertyId              PK
        string  LocalCurrencyCode
        string  AdvanceDepositFXPolicy
        decimal FCCashReportingThreshold
    }

    FolioTransaction }o--|| ExchangeRateMaster : "rate from"
    FolioHeader }o--|| ExchangeRateMaster : "locked rate from"
    AdvanceDeposit }o--|| ExchangeRateMaster : "receipt rate from"
    FolioTransaction ||--o{ FXGainLossLog : "gain/loss logged"
    FolioTransaction ||--o| FCCashTransactionReport : "reported if large"
    FolioTransaction }o--o| FolioTransaction : "original transaction"
    FolioTransaction }o--o| FolioHeader : "original folio"
```

---

## Part 8: How the System Decides Which Rate to Use — Decision Tree

```mermaid
flowchart TD
    A["Posting event occurs\n(night charge / manual charge / transfer)"]

    A --> B{Is this folio\nFC-enabled?}
    B -- No --> C["Post in LKR only\nFCCurrencyCode = NULL\nAmount = LKR amount"]

    B -- Yes --> D{RateLockPolicy?}

    D -- BOOKING_LOCK --> E["Rate = ReservationHeader.BookingExchangeRate\nFrozen at booking forever"]

    D -- CHECKIN_LOCK --> F["Rate = FolioHeader.LockedExchangeRate\nFrozen at check-in\nIf not set: SET IT NOW (first posting)"]

    D -- DAILY_RATE --> G["Rate = ExchangeRateMaster.MidRate\nfor today's date\nIf not found:"]

    G --> H{Rate found\nfor today?}
    H -- Yes --> I["Use today's rate"]
    H -- No --> J{Use most recent\nrate on file?}
    J -- Yes --> K["Use most recent rate\nFlag: RATE_NOT_CURRENT\nAlert to manager"]
    J -- No --> L["BLOCK posting\nRequire rate entry first"]

    E & F & I & K --> M["Compute LKR Amount:\nAmountFC × ExchangeRate = Amount"]

    M --> N{Is this a\nTransfer (X/Y)?}
    N -- Yes --> O["Do NOT recompute\nCarry LKR Amount as-is\nCopy original ExchangeRate\nSet ExchangeRateSource = TRANSFERRED"]
    N -- No --> P["Store:\nAmountFC, ExchangeRate, Amount, ExchangeRateSource"]

    O & P --> Q["Update FolioBalance\nCurrentBalance += Amount (LKR)\nBalance always in LKR"]
```

---

## Part 9: What the Night Audit Must Check for FC Folios

```
BEFORE NIGHT AUDIT CAN RUN — FC CHECKLIST:

  ✓ ExchangeRateMaster has today's rate for ALL active FC currencies
    → SQL: SELECT DISTINCT FCCurrencyCode FROM FolioHeader WHERE Status='O'
           MINUS SELECT CurrencyCode FROM ExchangeRateMaster WHERE RateDate = TODAY
    → If any currency missing: BLOCK night audit, show alert

  ✓ FC reservations with DAILY_RATE policy: tonight's rate is available
    → Already covered by the check above

  ✓ CHECKIN_LOCK folios: LockedExchangeRate is set
    → SQL: SELECT * FROM FolioHeader WHERE RateLockPolicy='CHECKIN_LOCK'
             AND LockedExchangeRate IS NULL AND Status='O'
    → If found: block — these folios need rate set at check-in

  AFTER NIGHT AUDIT — FC REPORTING:
  ✓ NightAuditFXSummary written:
    → Total FC charged by currency tonight
    → Total LKR equivalent
    → Effective average rate per currency
    → Variance from prior night (rate movement impact on revenue)
```

### NightAuditFXSummary Table

```sql
CREATE TABLE NightAuditFXSummary (
    FXSummaryId             INT             IDENTITY(1,1) PRIMARY KEY,
    PropertyId              INT             NOT NULL,
    BusinessDate            DATE            NOT NULL,
    CurrencyCode            CHAR(3)         NOT NULL,

    -- Volume charged tonight
    TotalFCCharged          DECIMAL(18,4)   NOT NULL,  -- e.g. USD 500 total
    TotalLKRCharged         DECIMAL(18,2)   NOT NULL,  -- e.g. LKR 107,500

    -- Rate info
    MinRateUsed             DECIMAL(12,6)   NOT NULL,  -- lowest rate applied tonight
    MaxRateUsed             DECIMAL(12,6)   NOT NULL,  -- highest rate applied tonight
    EffectiveAvgRate        DECIMAL(12,6)   NOT NULL,  -- TotalLKR / TotalFC

    -- Compare to prior night
    PriorNightAvgRate       DECIMAL(12,6)   NULL,
    RateMovement            DECIMAL(12,6)   NULL,      -- today avg - yesterday avg
    RevenueImpact           DECIMAL(18,2)   NULL,      -- TotalFC × RateMovement

    CONSTRAINT UQ_FXSummary UNIQUE (PropertyId, BusinessDate, CurrencyCode)
);
```

---

## Part 10: Complete Summary Table — All FX Decision Points

```
MOMENT                    DECISION                    RATE USED            STORED WHERE
────────────────────────  ──────────────────────────  ───────────────────  ────────────────────────────────
Booking / Reservation     Record FC rate (info only)  Current market rate  ReservationHeader.BookingExchangeRate
                          Lock if BOOKING_LOCK policy  Lock permanently

Advance Deposit received  Convert to LKR at receipt   Rate on payment day  AdvanceDeposit.ExchangeRateAtReceipt
                                                                            AdvanceDeposit.AmountLKR = cash received

Check-in                  Lock rate if CHECKIN_LOCK   Rate on check-in day FolioHeader.LockedExchangeRate

Each night charge         Convert AmountFC → LKR       Policy-determined:   FolioTransaction.ExchangeRate
                                                        BOOKING/CHECKIN/DAILY FolioTransaction.Amount (LKR)

Folio-to-Folio transfer   Carry LKR as-is             ORIGINAL rate (copy) FolioTransaction.ExchangeRateSource
                          Don't reconvert              copied from source    = 'TRANSFERRED_FROM_...'

Advance deposit applied   Apply LKR received          RECEIPT rate (not    FolioTransaction Category='A'
                          (standard approach)          today's rate)        Amount = AdvanceDeposit.AmountLKR

Settlement (guest pays FC) Convert to LKR at today    Settlement day rate  FolioTransaction.FXSettlementRate
                           FX Gain/Loss = difference                        FXGainLossLog entry

Invoice display            Show original currency +    Each line: rate used  Display query, not stored
                           LKR equivalent              at posting time       Total always in LKR

Period-end revaluation     Mark open FC to today's rate Current period rate  GL only (in eFinancials)
                           Post unrealized FX G/L                           NOT in hotel PMS folio tables

Central Bank reporting     Report large FC cash        N/A                  FCCashTransactionReport table
```

---

*File: 27_Advance_Deposit_FX_MultiRate_Folios_MultiCurrency_Bills.md*
*Created: 2026-03-13*
*Project: Scienter Hotel ERP — Guest Ledger Module*
*Topics: Advance deposit FX (receipt rate vs current rate), multi-rate group folios,
         consolidated bills, multi-currency display, legal restrictions, CB reporting*
