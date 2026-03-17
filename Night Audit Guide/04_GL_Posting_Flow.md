# General Ledger Posting Flow
## How Front Office Revenue Becomes GL Entries

---

## What Is GL Posting?

The front office system keeps an **operational ledger** (guest folios, extra postings, settlements).
The accounting system needs a **double-entry General Ledger** (debits and credits by GL account code).

GL Posting is the process of converting operational records into proper double-entry journal entries.

---

## The Conversion Flow

```mermaid
flowchart LR
    subgraph OPERATIONAL["Operational Layer (During the Day)"]
        FC[FolioChargers\nRoom charges\nDiscounts\nRebates\nTax removals]
        EP[ExtraPostings\n+ ExtraPostingDetails\nF&B, Laundry, Misc]
        SF[SettledFolios\nPayments collected]
        AR[AdvanceRequests\nDeposits received]
    end

    subgraph DAYEND["Night Audit (Midnight)"]
        SGL[DayEnd_SummaryGuestLedger_M_Save\nAggregates all postings\nfor the hotel date]
    end

    subgraph GL["General Ledger Layer"]
        GLSP[GL_POSTING_COMMON_SP\nCreates double-entry\njournal records]
        GLBD[GL_POSTING_COMMON_SP\n_POST_BACKDATE\nHandles prior-date entries]
        INVGL[DayEndGL_Posting\nInventory consumption\nto GL]
    end

    subgraph ACCOUNTS["Chart of Accounts"]
        RR[Room Revenue Account]
        FB[F&B Revenue Account]
        LA[Laundry Revenue Account]
        TA[Tax Liability Account]
        CA[Cash / Card Account]
        CL[City Ledger Account]
        AD[Advance Liability Account]
        DI[Discount Expense Account]
    end

    FC --> SGL
    EP --> SGL
    SF --> SGL
    AR --> SGL

    SGL --> GLSP
    SGL --> GLBD
    SGL --> INVGL

    GLSP --> RR
    GLSP --> FB
    GLSP --> LA
    GLSP --> TA
    GLSP --> CA
    GLSP --> CL
    GLSP --> AD
    GLSP --> DI
```

---

## GL Entry Examples by Transaction Type

### 1. Room Charge (Nightly)
```
DR  Guest Ledger Control Account     500.00
    CR  Room Revenue Account              500.00
```

### 2. Food & Beverage Posting
```
DR  Guest Ledger Control Account     120.00
    CR  F&B Revenue Account               100.00
    CR  Tax Liability Account              20.00
```

### 3. Cash Settlement at Checkout
```
DR  Cash Account                     620.00
    CR  Guest Ledger Control Account      620.00
```

### 4. Credit Card Settlement
```
DR  Credit Card Receivable Account   620.00
    CR  Guest Ledger Control Account      620.00
```

### 5. City Ledger (Company Account) Settlement
```
DR  City Ledger - [Company Name]     500.00
    CR  Guest Ledger Control Account      500.00
```

### 6. Advance Payment Received
```
DR  Cash Account                     200.00
    CR  Advance Deposits Liability        200.00
```

### 7. Advance Applied at Checkout
```
DR  Advance Deposits Liability       200.00
    CR  Guest Ledger Control Account      200.00
```

### 8. Discount Given
```
DR  Discount Expense Account          50.00
    CR  Guest Ledger Control Account       50.00
```

### 9. Rebate Posted
```
DR  Revenue Account (relevant)        30.00
    CR  Guest Ledger Control Account       30.00
```

### 10. Tax Removal
```
DR  Tax Liability Account             20.00
    CR  Guest Ledger Control Account       20.00
```

---

## GL SP Parameters

The `GL_POSTING_COMMON_SP` receives:

| Parameter | Type | Value |
|-----------|------|-------|
| `@CurrDate` | Date | `SessionObjects.FOSettings.CurrentDate` (hotel date being closed) |
| `@DayEndUserID` | String | Hardcoded GUID (BUG — see `07_Known_Issues_And_Fixes.md`) |
| `@PropertyID` | Int | Current logged property ID |

The `GL_POSTING_COMMON_SP` (called again in Step 8) also receives:

| Parameter | Value |
|-----------|-------|
| `@BlockCode` | `'N/A'` |
| `@DocNo` | `'N/A'` |

---

## Summary Guest Ledger

Before GL Posting runs, `DayEnd_SummaryGuestLedger_M_Save` aggregates the day:

```
For Hotel Date = [closing date]:

COLLECT:
  - All FolioChargers posted on this date (room charges, F&B, laundry, discounts, rebates)
  - All ExtraPostings settled on this date
  - All SettledFolios recorded on this date
  - All advance transactions on this date
  - All tax removals on this date
  - All room transfer adjustments on this date

SUMMARIZE by:
  - PropertyId
  - ChargeCodeId / PostingCategoryId
  - DRCR (Debit/Credit)
  - CurrencyId + ConversionRate

INSERT into Summary Guest Ledger table
(This becomes the source for GL_POSTING_COMMON_SP)
```

---

## Multi-Currency Handling

Every transaction carries:
- `Amount` — amount in local currency (LKR)
- `AmountFC` — amount in foreign currency (if applicable)
- `ConvertionRate` — exchange rate at time of posting

GL entries are always posted in **local currency**. The `ConvertionRate` is used to derive
`Amount = AmountFC * ConvertionRate` at time of posting.

**Risk:** The conversion rate is provided by the client at time of posting.
If the rate is stale or zero, the GL entry will be wrong. See `07_Known_Issues_And_Fixes.md`.

---

## Backdated Transactions

If a charge was posted with a date earlier than today's hotel date:
- `GL_POSTING_COMMON_SP_POST_BACKDATE` handles these
- It creates GL entries dated on the original charge date, not the current date
- This keeps the P&L for each calendar date accurate
