# Modern Hotel PMS — Revenue Handling & Night Audit
## Industry Best Practices vs. Current Scienter Implementation

---

## Part 1: How Modern PMS Systems Are Architected

Major systems in the market today (Oracle OPERA Cloud, Agilysys, Maestro, Mews, Cloudbeds)
have converged on a common set of patterns for handling hotel revenue. This section explains
those patterns so you can see where the industry has gone and why.

---

### 1.1 The Event-Driven Revenue Pipeline

Modern systems treat every financial action as an **immutable event** rather than an update.

```mermaid
flowchart LR
    subgraph OLD["Traditional Approach (Update-Based)"]
        direction TB
        A1[Guest charged] --> B1[UPDATE FolioChargers\nSET Amount = newAmount]
        B1 --> C1[Previous value GONE\nNo audit trail]
    end

    subgraph MODERN["Modern Approach (Event-Sourced)"]
        direction TB
        A2[Guest charged] --> B2[INSERT TransactionEvent\ntype=CHARGE, amount=500]
        B2 --> C2[Correction needed?]
        C2 --> D2[INSERT TransactionEvent\ntype=REVERSAL, amount=-500]
        D2 --> E2[INSERT TransactionEvent\ntype=CHARGE, amount=480]
        E2 --> F2[Balance = 500 - 500 + 480 = 480\nFull history preserved forever]
    end
```

**What this means:**
- Nothing is ever deleted or updated — only new events are appended
- The current balance is always `SUM(all events)` — not a stored balance field
- Every correction has a paper trail: who reversed it, when, and what replaced it
- Void = insert a reversal event, not deleting/flagging the original

---

### 1.2 The Revenue Recognition Ledger Model

Modern PMS systems separate **three distinct ledgers**:

```
┌──────────────────────────────────────────────────────────────────────┐
│  GUEST LEDGER (Transient)                                            │
│  What in-house guests currently owe                                  │
│  Resets to zero when guest checks out                                │
│  Tables: FolioChargers, ExtraPostings                                │
├──────────────────────────────────────────────────────────────────────┤
│  CITY LEDGER (Accounts Receivable)                                   │
│  What companies / travel agents owe after checkout                   │
│  Company accounts, direct billing, OTA commission claims             │
│  Settled weekly/monthly via invoicing                                │
├──────────────────────────────────────────────────────────────────────┤
│  ADVANCE DEPOSIT LEDGER (Liability)                                  │
│  Money held by the hotel before services are rendered                │
│  Deposits, prepaid bookings, OTA virtual credit card holds           │
│  Moves to revenue ledger when stay is consumed                       │
└──────────────────────────────────────────────────────────────────────┘
```

A charge moves through all three at different points:

```mermaid
flowchart LR
    A[Advance Deposit\nLiability Ledger] -->|Guest arrives| B[Guest Ledger\nCharges accumulate]
    B -->|Checkout - Company pays| C[City Ledger\nA/R outstanding]
    B -->|Checkout - Cash/Card| D[Settled\nRevenue recognized]
    C -->|Invoice paid| D
```

---

### 1.3 How Modern Systems Post Each Revenue Type

#### Room Revenue — "Night Audit Engine"
Modern systems run room charge posting through a **Revenue Posting Engine** that:
1. Reads all active reservations for the date
2. Evaluates the rate code (base rate + packages + dynamic pricing adjustments)
3. Applies any negotiated discounts or comp rooms
4. Posts to the folio — one atomic transaction per room
5. Generates a **Package Inclusion Posting** for meal plans, transfers, etc. separately

```mermaid
sequenceDiagram
    participant SCHED as Scheduler (midnight)
    participant ENGINE as Revenue Posting Engine
    participant RATE as Rate Resolution Service
    participant TAX as Tax Calculation Service
    participant FOLIO as Folio Service
    participant GL as GL Interface

    SCHED->>ENGINE: Trigger night audit for PropertyId, Date
    ENGINE->>ENGINE: Load all in-house reservations
    loop For each reservation
        ENGINE->>RATE: ResolveRate(reservationId, date)
        RATE-->>ENGINE: BaseRate + PackageComponents + DynamicAdjustment
        ENGINE->>TAX: CalculateTax(amount, taxGroupId, guestType)
        TAX-->>ENGINE: TaxBreakdown[]
        ENGINE->>FOLIO: PostCharge(reservationId, amount, taxBreakdown, chargeCode)
        FOLIO-->>ENGINE: TransactionId
    end
    ENGINE->>GL: PublishRevenueEvents(date, propertyId)
    GL-->>ENGINE: GLBatchId confirmed
```

#### Extra Postings — "Interface Posting"
Modern systems use a **Posting Interface Layer** to accept charges from:
- POS (restaurant, bar, room service)
- Spa management system
- Minibar automation
- Phone billing system
- Parking system
- Any third-party system via API

All interfaces post through the same pipeline regardless of source:

```mermaid
flowchart TD
    POS[POS System] --> API
    SPA[Spa System] --> API
    MINI[Minibar System] --> API
    PHONE[Phone System] --> API
    MANUAL[Manual Entry] --> API

    API[Unified Posting API\nPOST /api/v1/folios/{folioId}/charges]

    API --> VAL{Validate}
    VAL -->|Room exists?| V1[✓ ReservationActive check]
    VAL -->|Charge code valid?| V2[✓ ChargeCode lookup]
    VAL -->|Rate period correct?| V3[✓ ChargeDate = today or allowed backdate window]
    VAL -->|Amount > 0?| V4[✓ Amount validation]
    VAL -->|Currency rate valid?| V5[✓ ConversionRate > 0 if FC]

    V1 & V2 & V3 & V4 & V5 --> POST[Post to Folio\nAtomic transaction\nReturns TransactionId]
    POST --> NOTIFY[Real-time notification\nto guest mobile app / TV]
```

---

### 1.4 How Modern Systems Handle Multi-Property Day-End

This is where modern systems differ most significantly from traditional ones.

```mermaid
flowchart TD
    subgraph PROP["Property Level"]
        P1[Property A\nNight Audit]
        P2[Property B\nNight Audit]
        P3[Property C\nNight Audit]
    end

    subgraph ORCH["Central Orchestrator"]
        COORD[Night Audit Coordinator\nManages sequence across all properties]
        QUEUE[Audit Job Queue\nProperty A - RUNNING\nProperty B - QUEUED\nProperty C - WAITING]
        MONITOR[Real-time Monitor\nShows step completion\nper property]
    end

    subgraph GL_CENTRAL["Central GL System"]
        ENTITY[Entity Consolidation\nMerges multi-property revenue\ninto one P&L]
        INTERCO[Intercompany Postings\nCross-property charges\ne.g., guest transfers between properties]
        REPORT[Consolidated Reports\nGroup-level revenue dashboard]
    end

    P1 --> COORD
    P2 --> COORD
    P3 --> COORD

    COORD --> QUEUE
    QUEUE --> MONITOR

    P1 -->|Revenue events| ENTITY
    P2 -->|Revenue events| ENTITY
    P3 -->|Revenue events| ENTITY

    ENTITY --> INTERCO --> REPORT
```

**Key multi-property features:**

| Feature | How Modern Systems Handle It |
|---------|------------------------------|
| Each property has its own date | Property-scoped hotel date — properties can be on different dates |
| One company account across properties | City Ledger consolidated at group level |
| Guest stays at Property A, charges to Property B | Intercompany posting with automatic cross-property journal |
| Group-level reporting | Central data warehouse aggregates all properties in real time |
| One auditor runs all properties | Central audit dashboard — run/monitor all properties from one screen |

---

### 1.5 Modern GL Interface Architecture

Modern systems do not call GL stored procedures directly. They use a **GL Interface Layer**:

```mermaid
flowchart LR
    subgraph PMS["PMS (Front Office)"]
        TXN[Transaction\nEngine]
        MAP[GL Account\nMapper]
        STAGE[GL Staging\nTable]
    end

    subgraph INTERFACE["GL Interface Layer"]
        TRANSFORM[Transformer\nConverts PMS format\nto accounting format]
        VALIDATE[GL Validator\nDebits must = Credits\nAccount codes must exist\nPeriod must be open]
        BATCH[Batch Builder\nGroups by period\nby entity\nby GL account]
    end

    subgraph ACCOUNTING["Accounting System"]
        GL[General Ledger\nSAP / Oracle Financials\nQuickBooks / Sage]
        JOURNAL[Journal Entries\nDate-stamped\nImmutable]
        TRIAL[Trial Balance\nAuto-generated]
    end

    TXN --> MAP --> STAGE
    STAGE --> TRANSFORM --> VALIDATE --> BATCH
    BATCH -->|API or file export| GL
    GL --> JOURNAL --> TRIAL
```

**Key difference from current Scienter system:**
- The GL SP (`GL_POSTING_COMMON_SP`) is called directly from the front office
- Modern systems keep GL posting decoupled — PMS writes to a staging table,
  a separate process reads it and posts to accounting
- This means: if GL system is down, PMS still works — the staging table buffers everything

---

## Part 2: Revenue Type Handling — Modern vs. Current

### 2.1 Room Revenue

| Aspect | Modern PMS | Current Scienter System | Gap |
|--------|-----------|------------------------|-----|
| Posting trigger | Automated scheduler — runs at configurable time (e.g., 23:00) | Manual — Night Auditor must click "Complete Day End" | Medium — no auto-scheduling |
| Rate resolution | Dynamic — reads rate code, applies yield adjustments, evaluates packages at post-time | Static — reads pre-verified rate from `DayEndRoomRateVerify` table | Medium — rate must be pre-verified manually |
| Tax calculation | Calculated by Tax Engine at post-time, handles compound taxes, tax-inclusive rates | Tax group applied by SP — logic inside `DayEnd_CompleteDayEnd` | Low — tax groups work |
| Package inclusions | Posted as separate line items per component (room, breakfast, transfer) | Handled inside SP — component visibility unclear | Medium — hard to audit |
| Missed night detection | Alerts if a reservation has no charge for a date | No detection — gap creates silent revenue loss | High — should implement |
| Audit trail | Every posting has timestamp, userid, workstation, IP | UserId recorded but workstation/IP not tracked | Low |

---

### 2.2 Extra Postings (F&B, Laundry, Misc)

| Aspect | Modern PMS | Current Scienter System | Gap |
|--------|-----------|------------------------|-----|
| Interface routing | Unified API endpoint for all sources (POS, Spa, Minibar) | `Posting_InHouse_T_Save` SP used for all sources — correct approach | None — same pattern |
| Validation at post time | Checks reservation status (is room still in-house?), charge date window | No reservation status check before posting | High — can post to checked-out room |
| Real-time balance update | WebSocket push to front desk screen after each posting | Page must be refreshed to see new postings | Low — UI only |
| Void window | Configurable — e.g., voids only allowed within 24 hours unless manager override | No time restriction on voids | Medium — add manager auth for old voids |
| POS reconciliation | POS bill totals must match PMS totals before day-end allowed | POS sign-off checked but amount reconciliation not explicit | Medium |

---

### 2.3 Advance Payments

| Aspect | Modern PMS | Current Scienter System | Gap |
|--------|-----------|------------------------|-----|
| Advance ledger | Separate Advance Deposit Ledger with aging | `AdvanceRequestHeaders` table exists | Low — structure is right |
| Auto-apply at checkout | System automatically nets advance against folio balance | Manual — cashier applies advance | Medium — could automate |
| OTA virtual card handling | Separate workflow for Booking.com/Expedia virtual cards | Not specifically modelled | High — for OTA properties |
| Refund of unused advance | Automated refund workflow if guest cancels | Handled via Credit/Debit notes | Low — process exists |
| Advance expiry alerts | Alert if advance not applied within X days | No expiry alerting | Low |

---

### 2.4 Settlements

| Aspect | Modern PMS | Current Scienter System | Gap |
|--------|-----------|------------------------|-----|
| Payment gateway integration | Direct integration with payment gateway — no manual card entry | `PaymentMode` table only — no gateway integration visible | High — card data security risk if manual |
| Split payment | Multiple payment types in one settlement in one click | `BillPaymentView` supports multiple payment types | None — well handled |
| City ledger posting | Auto-posts to company A/R ledger | Settlement recorded — GL posting via SP | Low |
| Currency settlement | Guest can pay in any currency — system converts and records both | `AmountFC` + `ConvertionRate` fields exist | Low — structure supports it |
| Receipt delivery | Email/SMS receipt sent automatically at settlement | Not visible in current code | Medium |

---

### 2.5 Night Audit / Day-End Process

| Aspect | Modern PMS | Current Scienter System | Gap |
|--------|-----------|------------------------|-----|
| Trigger method | Fully automated — runs on a schedule with no human needed | Manual — auditor must initiate | High — risk of missed audits |
| Pre-audit checks | Automated and instant — system continuously monitors for blockers | Checked at time of audit — can find problems late at night | Medium |
| Step tracking | Granular step tracking with percentage complete and ETA | `DayEndStepCompletion` table exists — good foundation | Low — foundation is right |
| Crash recovery | Automatic retry from last successful step | Manual retry with step check — correct approach | Low |
| Multi-property | Central dashboard — all properties visible at once | Per-property — must log into each property separately | High for multi-property |
| GL posting | Asynchronous — queued after audit, does not block date roll | Commented out / separate — date roll and GL are decoupled | Low — decoupled is correct |
| No-show processing | Auto-detects and processes no-shows with configurable policy | `UpdateNoShows` exists — manual selection | Medium |
| Reporting | Reports auto-generate and email to management after audit | Reports must be run manually | Medium |

---

### 2.6 Tax Handling

| Aspect | Modern PMS | Current Scienter System | Gap |
|--------|-----------|------------------------|-----|
| Tax structure | Multi-level: Federal + State + City + Tourism levy | `TaxGroups` + `TaxGroupDetails` — supports multi-level | None — structure is right |
| Compound tax | Tax-on-tax calculation supported | `IsCompound` flag in TaxGroupDetails | None — field exists |
| Tax exemption | Guest profile flag or exemption certificate number | `Save_TaxRemoval` SP exists | Low — process exists |
| Tax-inclusive pricing | Rate shown inclusive of tax, breakdown computed backwards | Not visible — may post tax-exclusive only | Medium — check SP logic |
| Government reporting | VAT/GST reports auto-generated | Depends on GL mapping | Medium |

---

### 2.7 Discounts and Rebates

| Aspect | Modern PMS | Current Scienter System | Gap |
|--------|-----------|------------------------|-----|
| Authorization levels | Discount % limits per user role — e.g., front desk max 10%, manager max 50% | `UserWisePageAccess` role system exists but discount % limit not enforced in code | High — any user can apply any % |
| Reason codes | Discount must have a reason code (complaint, loyalty, promotion) | `Remarks` field on posting — free text only | Medium — add reason code table |
| Rebate authorization | Manager approval required above threshold | No approval workflow | High — financial control gap |
| Discount vs. rebate distinction | Separate GL accounts for promotional discounts vs. service recovery rebates | Both use `FolioChargers` — same charge code | Medium — add GL account distinction |

---

## Part 3: What Needs to Change — Gap Analysis

### Priority Matrix

```
                    HIGH IMPACT
                        │
   Multi-property       │   Reservation status
   central dashboard    │   check before posting      ← PREVENTS WRONG POSTINGS
                        │
                        │   Payment gateway
   OTA virtual card     │   integration               ← FINANCIAL CONTROL
   handling             │
─────────────────────────────────────────────────────
   Discount             │   Auto night audit
   authorization        │   scheduling                ← OPERATIONAL RISK
   limits               │
                        │   Real-time balance
   Receipt              │   push to desk              ← CONVENIENCE
   delivery             │
                        │
                    LOW IMPACT
        LOW EFFORT ──────────────────── HIGH EFFORT
```

---

### 3.1 Quick Wins (Low Effort, High Value)

**A. Add reservation status check before posting**
```csharp
// In PostingService.SaveInHousePosting() — add before calling entry:
var reservation = new ReservationHeaderEntry()
    .SelectById(posting.RoomDetails.First().ReservationHeaderId);

if (reservation.Status == ReservationStatus.CheckedOut)
    throw new ModelInvalidException(
        $"Cannot post charges — reservation {reservation.ReservationNo} is already checked out.");

if (reservation.Status == ReservationStatus.Cancelled)
    throw new ModelInvalidException(
        $"Cannot post charges — reservation {reservation.ReservationNo} is cancelled.");
```

**B. Add conversion rate validation**
```csharp
// In PostingEntry.SaveInHousePosting():
if (posting.CurrencyId != BASE_CURRENCY_ID && posting.ConvertionRate <= 0)
    throw new ModelInvalidException(
        "Conversion rate must be greater than zero for foreign currency postings.");
```

**C. Fix the 5 type-mismatch bugs** (see `07_Known_Issues_And_Fixes.md`)

---

### 3.2 Medium-Term Improvements

**A. Add Discount Authorization Limits**

```sql
-- New table: UserRoleWiseDiscountLimits
CREATE TABLE UserRoleWiseDiscountLimits (
    LimitId         INT IDENTITY PRIMARY KEY,
    UserRoleId      INT NOT NULL,  -- FK to UserRole
    MaxDiscountPct  DECIMAL(5,2),  -- e.g., 10.00 means max 10%
    MaxRebateAmount DECIMAL(18,2), -- e.g., max LKR 5000 rebate without approval
    PropertyId      INT NOT NULL,
    CreatedOn       DATETIME DEFAULT GETDATE()
)
```

**B. Add Reason Code to Discounts and Rebates**

```sql
-- New table: RevenueAdjustmentReasons
CREATE TABLE RevenueAdjustmentReasons (
    ReasonId    INT IDENTITY PRIMARY KEY,
    ReasonCode  VARCHAR(20),     -- e.g., 'COMPLAINT', 'LOYALTY', 'PROMO'
    Description VARCHAR(200),
    Type        VARCHAR(10),     -- 'DISCOUNT' or 'REBATE'
    PropertyId  INT NOT NULL
)
-- Add ReasonId FK to FolioChargers for discount/rebate rows
```

**C. Add Missed Night Detection**

```sql
-- A view or SP that finds reservations with no room charge for a given date
-- Run as part of pre-audit checks

SELECT r.ReservationNo, r.RoomId, r.GuestId
FROM ReservationHeaders r
WHERE r.ArrivalDate <= @HotelDate
  AND r.DepartureDate > @HotelDate
  AND r.StatusId = [InHouseStatus]
  AND NOT EXISTS (
    SELECT 1 FROM FolioChargers fc
    WHERE fc.ReservationHeaderId = r.ReservationHeaderId
      AND fc.ChargeDate = @HotelDate
      AND fc.ChargeCodeId = [RoomChargeCodeId]
      AND fc.IsVoided = 0
  )
```

---

### 3.3 Strategic Improvements (Long Term)

**A. Event-Sourced Transaction Log**

Add an immutable transaction log table that captures every financial event:

```sql
CREATE TABLE FolioTransactionLog (
    LogId               BIGINT IDENTITY PRIMARY KEY,
    EventType           VARCHAR(50),  -- CHARGE, DISCOUNT, REBATE, VOID, SETTLEMENT, TAX_REMOVAL, TRANSFER
    EventTimestamp      DATETIME2 DEFAULT SYSUTCDATETIME(),
    ReservationHeaderId INT,
    FolioNo             INT,
    ChargeCodeId        INT,
    Amount              DECIMAL(18,2),
    AmountFC            DECIMAL(18,2),
    ConvertionRate      DECIMAL(18,6),
    DRCR                CHAR(1),
    RelatedLogId        BIGINT,       -- FK to self: points to the event being reversed/voided
    UserId              INT,
    WorkstationId       VARCHAR(50),
    PropertyId          INT,
    HotelDate           DATE,         -- hotel date when event occurred
    SystemDate          DATETIME2     -- actual wall-clock time
)
```

This table is append-only. Nothing is ever updated or deleted here.
It gives you a complete, tamper-proof audit trail of every financial movement.

**B. GL Staging Table + Async Posting**

Replace direct SP call with a staging approach:

```sql
CREATE TABLE GL_StagingQueue (
    QueueId         BIGINT IDENTITY PRIMARY KEY,
    PropertyId      INT,
    HotelDate       DATE,
    GLAccountDR     VARCHAR(20),
    GLAccountCR     VARCHAR(20),
    Amount          DECIMAL(18,2),
    CurrencyCode    VARCHAR(3),
    Description     VARCHAR(500),
    SourceType      VARCHAR(50),  -- ROOM_CHARGE, EXTRA_POSTING, SETTLEMENT, etc.
    SourceId        BIGINT,       -- FK to FolioTransactionLog.LogId
    Status          VARCHAR(20) DEFAULT 'PENDING',  -- PENDING, POSTED, FAILED, RETRY
    AttemptCount    INT DEFAULT 0,
    LastAttempt     DATETIME2,
    ErrorMessage    VARCHAR(MAX),
    PostedOn        DATETIME2,
    PostedBatchId   VARCHAR(50)
)
```

A background job reads `PENDING` records, posts them to the GL system,
and marks them `POSTED`. If the GL is down, records stay `PENDING` and retry.
The front office never waits for GL and never fails because of GL.

---

## Part 4: How Our System Compares — Scorecard

```
Feature                           Modern PMS    Scienter Current    Score
─────────────────────────────────────────────────────────────────────────
Revenue Type Coverage             ████████████  ██████████░░        8/10
  (all types handled)

Folio Lifecycle                   ████████████  ████████░░░░        7/10
  (split, transfer, merge, void)

Multi-Property Support            ████████████  ██░░░░░░░░░░        2/10
  (central dashboard, interco)

Night Audit Automation            ████████████  ████░░░░░░░░        4/10
  (scheduled, no human needed)

GL Interface Quality              ████████████  ████░░░░░░░░        4/10
  (decoupled, validated, async)

Audit Trail & Event Log           ████████████  ██████░░░░░░        5/10
  (immutable, complete)

Data Integrity Controls           ████████████  ██████░░░░░░        5/10
  (status checks, type validation)

Tax Handling                      ████████████  ██████████░░        8/10
  (multi-level, compound, exempt)

Discount/Rebate Controls          ████████████  ████░░░░░░░░        4/10
  (authorization, reason codes)

Currency Handling                 ████████████  ████████░░░░        7/10
  (FC amount, conversion rate)

Error Resilience                  ████████████  ██████░░░░░░        5/10
  (typed exceptions, retry, log)

Overall                                         ████████░░░░        59/110 ~ 54%
```

**Bottom line:**
The Scienter system has the right **data model and revenue coverage** — all transaction types
are represented and the SP-based approach is sound. The gaps are primarily in:
1. Automation (manual audit trigger)
2. Controls (discount limits, authorization)
3. Multi-property (no central view)
4. Resilience (type bugs, null refs, no staging for GL)

These are all fixable incrementally without a full rewrite.
