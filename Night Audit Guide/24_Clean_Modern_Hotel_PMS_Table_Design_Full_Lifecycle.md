# 24 — Clean Modern Hotel PMS: Full Table Design, Lifecycle, and Mermaid Charts

> Forget the current system entirely.
> Clean-slate design. Modern hotel PMS from reservation to settlement.
> Every table, every link, every process — with diagrams.

---

## Overview: What Processes Do These Tables Serve?

```
PROCESS                     TABLES INVOLVED
──────────────────────────  ────────────────────────────────────────────────────
1. Setup / Configuration    Property, Room, RoomType, RatePlan, MealPlan,
                            ChargeCode, TaxType, TaxProfile

2. Guest & Company          GuestProfile, Company, IDDocument

3. Reservation              ReservationHeader, ReservationRoomRate,
                            ReservationNote, GroupReservation

4. Advance Deposit          AdvanceDeposit, AdvanceDepositPayment

5. Check-In                 ReservationHeader (status), FolioHeader

6. Charges / Folio          FolioTransaction, FolioTransactionTax, FolioBalance

7. Night Audit              HotelBusinessDate, FolioNightlySnapshot,
                            DayEndSummaryGuestLedger, NightAuditLog

8. Checkout / Settlement    FolioTransaction (payment), FolioHeader (close)

9. City Ledger              CityLedgerAccount, CityLedgerPayment

10. GL Integration          GLAccountMapping, GLPostingQueue, GLPostingLog
```

---

## Part 1: The Full Entity Relationship — Mermaid ER Diagram

```mermaid
erDiagram

    %% ─── CONFIGURATION ───────────────────────────────────────────────────────

    Property {
        int     PropertyId      PK
        string  PropertyCode
        string  PropertyName
        string  CurrencyCode
        decimal HighBalanceThreshold
        int     CheckInTime
        int     CheckOutTime
    }

    RoomType {
        int     RoomTypeId      PK
        int     PropertyId      FK
        string  RoomTypeCode
        string  RoomTypeName
        int     MaxOccupancy
    }

    Room {
        int     RoomId          PK
        int     PropertyId      FK
        int     RoomTypeId      FK
        string  RoomNo
        string  Status
        int     Floor
    }

    RatePlan {
        int     RatePlanId      PK
        int     PropertyId      FK
        string  RatePlanCode
        string  RatePlanName
        bool    IsPackage
    }

    MealPlan {
        int     MealPlanId      PK
        string  MealPlanCode
        string  MealPlanName
    }

    ChargeCode {
        int     ChargeCodeId    PK
        int     PropertyId      FK
        string  ChargeCodeName
        char    Category
        int     TaxProfileId    FK
        bool    IsActive
    }

    TaxType {
        int     TaxTypeId       PK
        string  TaxTypeName
        string  TaxTypeCode
        string  CalculationMethod
        decimal Rate
    }

    TaxProfile {
        int     TaxProfileId    PK
        string  TaxProfileName
    }

    TaxProfileDetail {
        int     TaxProfileDetailId  PK
        int     TaxProfileId        FK
        int     TaxTypeId           FK
        decimal Rate
    }

    %% ─── GUEST & COMPANY ─────────────────────────────────────────────────────

    GuestProfile {
        int     GuestProfileId  PK
        int     PropertyId      FK
        string  GuestName
        string  Nationality
        string  Email
        string  Phone
        string  GuestType
    }

    IDDocument {
        int     IDDocumentId    PK
        int     GuestProfileId  FK
        string  DocumentType
        string  DocumentNo
        date    ExpiryDate
    }

    Company {
        int     CompanyId       PK
        int     PropertyId      FK
        string  CompanyName
        string  CompanyCode
        bool    IsCityLedger
        int     PaymentTermDays
        decimal CreditLimit
    }

    %% ─── RESERVATION ─────────────────────────────────────────────────────────

    GroupReservation {
        int     GroupId         PK
        int     PropertyId      FK
        string  GroupName
        string  GroupCode
        int     CompanyId       FK
        string  Status
    }

    ReservationHeader {
        int     ReservationId       PK
        int     PropertyId          FK
        string  ReservationNo
        int     GuestProfileId      FK
        int     CompanyId           FK
        int     RoomId              FK
        int     RoomTypeId          FK
        int     RatePlanId          FK
        int     MealPlanId          FK
        int     GroupId             FK
        date    ArrivalDate
        date    DepartureDate
        date    ActualArrivalDate
        date    ActualDepartureDate
        int     NoOfNights
        int     NoOfAdults
        int     NoOfChildren
        string  Status
        string  BookingSource
        string  ConfirmationNo
    }

    ReservationRoomRate {
        int     RoomRateId      PK
        int     ReservationId   FK
        date    BusinessDate
        decimal RoomRate
        decimal PackageRate
        int     RatePlanId      FK
        bool    IsOverride
    }

    ReservationNote {
        int     NoteId          PK
        int     ReservationId   FK
        string  NoteType
        string  NoteText
        datetime CreatedOn
        int     CreatedByUserId FK
    }

    %% ─── ADVANCE DEPOSIT ─────────────────────────────────────────────────────

    AdvanceDeposit {
        int     AdvanceDepositId    PK
        int     ReservationId       FK
        int     PropertyId          FK
        decimal Amount
        date    ReceivedDate
        string  Status
    }

    AdvanceDepositPayment {
        int     AdvanceDepositPaymentId PK
        int     AdvanceDepositId        FK
        string  PaymentMethod
        decimal Amount
        date    PaymentDate
        string  ReferenceNo
        bool    GLPosted
    }

    %% ─── FOLIO ───────────────────────────────────────────────────────────────

    FolioHeader {
        int     FolioHeaderId       PK
        int     ReservationId       FK
        int     PropertyId          FK
        int     RoomId              FK
        int     FolioNo
        string  FolioGuestName
        int     CompanyId           FK
        string  InvoiceNo
        char    Status
        bool    IsLocked
        datetime SettledOn
        int     SettledByUserId     FK
    }

    FolioTransaction {
        int     FolioTransactionId      PK
        int     FolioHeaderId           FK
        int     PropertyId              FK
        date    BusinessDate
        datetime TransactionDate
        int     ChargeCodeId            FK
        char    ChargeCodeCategory
        char    DRCR
        decimal Amount
        string  Description
        string  PaymentMethod
        bool    IsNightAuditPosting
        bool    IsVoided
        int     VoidedByUserId          FK
        int     ParentTransactionId     FK
        int     LinkedTransactionId     FK
        int     RootTransactionId       FK
        string  DocumentNo
        int     PostedByUserId          FK
        datetime PostedOn
    }

    FolioTransactionTax {
        int     FolioTransactionTaxId   PK
        int     FolioTransactionId      FK
        int     TaxTypeId               FK
        decimal TaxableAmount
        decimal TaxRate
        decimal TaxAmount
        char    DRCR
        bool    IsVoided
    }

    FolioBalance {
        int     FolioBalanceId      PK
        int     FolioHeaderId       FK
        decimal CurrentBalance
        datetime LastUpdatedOn
        int     LastTransactionId   FK
    }

    FolioNightlySnapshot {
        int     FolioNightlySnapshotId  PK
        int     FolioHeaderId           FK
        int     PropertyId              FK
        date    BusinessDate
        decimal OpeningBalance
        decimal RoomRevenue
        decimal FnBRevenue
        decimal OtherRevenue
        decimal TaxPosted
        decimal TaxRemoval
        decimal Rebates
        decimal Discount
        decimal DepositsApplied
        decimal Payments
        decimal TransferIn
        decimal TransferOut
        decimal CityLedgerTransfer
        decimal ClosingBalance
    }

    %% ─── NIGHT AUDIT ─────────────────────────────────────────────────────────

    HotelBusinessDate {
        int     PropertyId          PK
        date    CurrentBusinessDate
        string  DayEndStatus
        datetime DayEndStartedOn
        datetime DayEndCompletedOn
        int     DayEndByUserId      FK
    }

    DayEndSummaryGuestLedger {
        int     SummaryId           PK
        int     PropertyId          FK
        date    BusinessDate
        decimal OpeningBalance
        decimal RoomRevenue
        decimal FnBRevenue
        decimal OtherRevenue
        decimal TaxPosted
        decimal TaxRemoval
        decimal Rebates
        decimal Discount
        decimal DepositsApplied
        decimal DepositRefund
        decimal Settlements
        decimal TransferToCityLedger
        decimal ClosingBalance
        decimal CityLedgerOpening
        decimal CityLedgerTransferIn
        decimal CityLedgerPayments
        decimal CityLedgerClosing
        decimal AdvDepositOpening
        decimal AdvDepositReceived
        decimal AdvDepositApplied
        decimal AdvDepositClosing
    }

    NightAuditLog {
        int     LogId               PK
        int     PropertyId          FK
        date    BusinessDate
        string  Step
        string  Status
        string  Message
        datetime RunOn
    }

    %% ─── CITY LEDGER ─────────────────────────────────────────────────────────

    CityLedgerAccount {
        int     CityLedgerAccountId PK
        int     PropertyId          FK
        int     CompanyId           FK
        int     FolioHeaderId       FK
        string  InvoiceNo
        date    InvoiceDate
        date    DueDate
        string  PurchaseOrderNo
        decimal Amount
        decimal OutstandingAmount
        decimal TotalPaid
        char    Status
    }

    CityLedgerPayment {
        int     CityLedgerPaymentId PK
        int     CityLedgerAccountId FK
        int     CompanyId           FK
        date    PaymentDate
        decimal PaymentAmount
        string  PaymentMethod
        string  ReferenceNo
        bool    GLPosted
        datetime PostedOn
    }

    %% ─── GL INTEGRATION ──────────────────────────────────────────────────────

    GLAccountMapping {
        int     MappingId           PK
        int     PropertyId          FK
        string  BlockCode
        char    ChargeCodeCategory
        int     TaxTypeId           FK
        string  GLAccountCode
        string  GLAccountName
        char    DefaultDRCR
    }

    GLPostingQueue {
        int     QueueId             PK
        int     PropertyId          FK
        int     FolioTransactionId  FK
        date    BusinessDate
        string  GLAccountCode
        char    DRCR
        decimal Amount
        string  Narration
        string  ModName
        char    Status
        datetime QueuedOn
    }

    GLPostingLog {
        int     LogId               PK
        int     QueueId             FK
        int     ExternalTxnId
        datetime PostedOn
        bool    Success
        string  ErrorMessage
    }

    %% ─── RELATIONSHIPS ───────────────────────────────────────────────────────

    Property            ||--o{ RoomType                  : "has"
    Property            ||--o{ Room                      : "has"
    Property            ||--o{ RatePlan                  : "has"
    Property            ||--o{ ChargeCode                : "has"
    RoomType            ||--o{ Room                      : "categorizes"
    ChargeCode          }o--|| TaxProfile                : "uses"
    TaxProfile          ||--o{ TaxProfileDetail          : "contains"
    TaxProfileDetail    }o--|| TaxType                   : "applies"

    Property            ||--o{ GuestProfile              : "has"
    GuestProfile        ||--o{ IDDocument                : "has"
    Property            ||--o{ Company                   : "has"

    Property            ||--o{ GroupReservation          : "has"
    Company             ||--o{ GroupReservation          : "organizes"
    GuestProfile        ||--o{ ReservationHeader         : "makes"
    Company             ||--o{ ReservationHeader         : "bills"
    Room                ||--o{ ReservationHeader         : "assigned to"
    RatePlan            ||--o{ ReservationHeader         : "priced by"
    GroupReservation    ||--o{ ReservationHeader         : "groups"
    ReservationHeader   ||--o{ ReservationRoomRate       : "has nightly rates"
    ReservationHeader   ||--o{ ReservationNote           : "has notes"
    ReservationHeader   ||--o{ AdvanceDeposit            : "has deposits"
    AdvanceDeposit      ||--o{ AdvanceDepositPayment     : "paid via"

    ReservationHeader   ||--o{ FolioHeader               : "has folios"
    Company             ||--o{ FolioHeader               : "billed to"
    FolioHeader         ||--o{ FolioTransaction          : "has transactions"
    ChargeCode          ||--o{ FolioTransaction          : "coded as"
    FolioTransaction    ||--o{ FolioTransactionTax       : "generates tax"
    TaxType             ||--o{ FolioTransactionTax       : "type of"
    FolioHeader         ||--|| FolioBalance              : "has balance"
    FolioHeader         ||--o{ FolioNightlySnapshot      : "has snapshots"

    FolioHeader         ||--o{ CityLedgerAccount         : "creates"
    Company             ||--o{ CityLedgerAccount         : "owes"
    CityLedgerAccount   ||--o{ CityLedgerPayment         : "paid by"

    Property            ||--|| HotelBusinessDate         : "has date"
    Property            ||--o{ DayEndSummaryGuestLedger  : "has summaries"
    Property            ||--o{ NightAuditLog             : "logs"

    Property            ||--o{ GLAccountMapping          : "maps accounts"
    FolioTransaction    ||--o{ GLPostingQueue            : "queues to GL"
    GLPostingQueue      ||--o{ GLPostingLog              : "logs result"
```

---

## Part 2: Reservation Status Flow — Mermaid State Diagram

```mermaid
stateDiagram-v2
    direction LR

    [*] --> ENQUIRY : Phone / Walk-in / OTA

    ENQUIRY --> RESERVED : Booking confirmed
    ENQUIRY --> [*] : Guest didn't confirm

    RESERVED --> WAITLIST : Room not available
    WAITLIST --> RESERVED : Room becomes available
    WAITLIST --> CANCELLED : Guest cancels from waitlist

    RESERVED --> NOSHOW : Guest doesn't arrive by cutoff
    RESERVED --> CANCELLED : Guest cancels before arrival
    RESERVED --> INHOUSE : Check-in done

    INHOUSE --> INHOUSE : (stay continues, charges posted daily)
    INHOUSE --> CHECKEDOUT : Checkout done (balance settled or transferred)

    CANCELLED --> [*]
    NOSHOW --> [*]
    CHECKEDOUT --> [*]

    note right of INHOUSE
        FolioHeader.Status = O (Open)
        Night charges posted every night
        FolioNightlySnapshot written at night audit
    end note

    note right of CHECKEDOUT
        FolioHeader.Status = S (Settled)
        Balance = 0 (paid) or transferred to City Ledger
        Invoice number assigned
    end note
```

---

## Part 3: The Complete Reservation Lifecycle — Mermaid Flowchart

```mermaid
flowchart TD

    A([Guest contacts hotel]) --> B{Room available?}
    B -- No --> C[Add to Waitlist\nReservationHeader.Status = WAITLIST]
    C --> D{Room freed?}
    D -- Yes --> E
    D -- No --> CANCEL1([Guest cancels])

    B -- Yes --> E[Create Reservation\nReservationHeader.Status = RESERVED\nReservationRoomRate rows per night\nConfirmationNo generated]

    E --> F{Advance deposit\nrequired?}
    F -- Yes --> G[Collect Advance Deposit\nAdvanceDeposit record\nAdvanceDepositPayment record\nGL: DR Cash · CR Adv.Dep.Liability]
    F -- No --> H

    G --> H{Arrival date\nreached?}

    H -- No show --> NOSHOW([ReservationHeader.Status = NOSHOW\nDeposit — forfeit or refund per policy])
    H -- Cancelled --> CANCEL2([ReservationHeader.Status = CANCELLED\nDeposit — refund per cancellation policy])

    H -- Guest arrives --> I[CHECK-IN\nReservationHeader.Status = INHOUSE\nActualArrivalDate = NOW\nFolioHeader created\nFolioBalance row created = 0]

    I --> J[Deposit applied to folio\nFolioTransaction DR = deposit amount\nAdvanceDeposit.Status = APPLIED\nGL: DR Adv.Dep.Liability · CR A/R In-House]

    J --> K{Each night during stay}

    K --> L[NIGHT AUDIT\nHotelBusinessDate.DayEndStatus = RUNNING]

    L --> L1[Post night charges\nFolioTransaction DR — Room Charge\nFolioTransaction DR — Tax rows\nFolioBalance.CurrentBalance updated]

    L1 --> L2[Write FolioNightlySnapshot\nFreezes each folio's closing balance\nOne row per folio per date — never updated]

    L2 --> L3[Write DayEndSummaryGuestLedger\nHotel-wide one-row summary\nTotals: RoomRev · FnB · Tax · Settlements]

    L3 --> L4[Post to GL queue\nGLPostingQueue rows created\nGL_Post SP sends to eFinancials]

    L4 --> L5[Reconciliation check\nSum FolioBalance = GL A/R In-House?\nIF DIFF > 0 → alert, optionally block]

    L5 --> L6[Roll business date\nHotelBusinessDate.CurrentBusinessDate += 1\nDayEndStatus = COMPLETED]

    L6 --> M{More nights?}
    M -- Yes --> K
    M -- Checkout day --> N

    N{Guest settles how?}

    N -- Cash / Card --> O[POST PAYMENT\nFolioTransaction CR — Category P\nAmount = CurrentBalance\nFolioBalance → 0]

    N -- City Ledger --> P[CITY LEDGER TRANSFER\nFolioTransaction CR — Category X\nFolioBalance → 0\nCityLedgerAccount created\nGL: DR City Ledger A/R · CR A/R In-House]

    N -- Split --> Q[PARTIAL CASH + PARTIAL CITY LEDGER\nTwo FolioTransaction CR rows\nCityLedgerAccount for deferred portion only]

    O --> R[CLOSE FOLIO\nFolioHeader.Status = S\nInvoiceNo generated\nReservationHeader.Status = CHECKEDOUT\nRoom.Status = CHECKOUT]

    P --> R
    Q --> R

    R --> S{City Ledger\noutstanding?}
    S -- No --> END1([Guest Ledger complete\nAll A/R cleared])
    S -- Yes --> T[Invoice sent to company\nCityLedgerAccount.Status = OPEN\nDue date set by PaymentTermDays]

    T --> U{Company pays}
    U -- Full --> V[CityLedgerPayment record\nCityLedgerAccount.Status = S\nGL: DR Bank · CR City Ledger A/R]
    U -- Partial --> W[CityLedgerPayment record\nCityLedgerAccount.OutstandingAmount reduced\nCityLedgerAccount.Status = P]
    U -- Overdue --> X[⚠ Follow up\nAging Report flags 30+/60+/90+ days]
    W --> U
    X --> U
    V --> END2([All A/R cleared\nAccount balanced])
```

---

## Part 4: Night Audit Internal Flow — Mermaid Flowchart

```mermaid
flowchart TD

    START([Night Auditor clicks\nStart Day End]) --> CHECK1

    CHECK1{All in-house folios\nreviewed for high balance?}
    CHECK1 -- No --> WARN1[⚠ Warning: X guests above threshold\nShow High Balance list\nAuditor must acknowledge]
    WARN1 --> CHECK2
    CHECK1 -- Yes --> CHECK2

    CHECK2{Any open Point-of-Sale\nor Spa charges pending?}
    CHECK2 -- Yes --> WARN2[⚠ Block: POS/Spa not validated\nPOS_spValidateDayEnd must return OK]
    WARN2 --> CHECK2
    CHECK2 -- No --> STEP1

    STEP1[SET DayEndStatus = RUNNING\nHotelBusinessDate updated\nNo new postings accepted]

    STEP1 --> STEP2[POST NIGHT CHARGES\nFor every INHOUSE reservation:\n  → Read ReservationRoomRate for today\n  → Insert FolioTransaction DR — Room\n  → Insert FolioTransaction DR — each Tax\n  → Update FolioBalance.CurrentBalance]

    STEP2 --> STEP3[APPLY PACKAGES / MEAL PLANS\nPost package credit CRs\nPost F&B inclusions per meal plan]

    STEP3 --> STEP4[WRITE FolioNightlySnapshot\nOne row per open folio\nCompute: Opening + Movements = Closing\nIMMUTABLE — never updated after this]

    STEP4 --> STEP5[WRITE DayEndSummaryGuestLedger\nAggregate across all folios:\n  RoomRevenue = SUM DR where Category=R\n  FnBRevenue = SUM DR where Category=F\n  TaxPosted = SUM DR where Category=T\n  TaxRemoval = SUM CR where Category=M\n  Settlements = SUM CR where Category=P\n  TransferToCityLedger = SUM CR where Category=X\n  ClosingBalance = sum of all FolioBalance]

    STEP5 --> STEP6[POST TO GL QUEUE\nFor each movement type:\n  Room Revenue → DR A/R In-House · CR Room Revenue\n  F&B Revenue → DR A/R In-House · CR F&B Revenue\n  Tax Posted → DR A/R In-House · CR Tax Payable\n  Tax Removal → DR Tax Payable · CR A/R In-House\n  Settlement → DR A/R In-House · CR Cash/Bank\n  City Ledger → DR City Ledger A/R · CR A/R In-House\nGL_Post_SP sends rows to eFinancials]

    STEP6 --> STEP7{GL RECONCILIATION CHECK\nSum all FolioBalance =\nGL A/R In-House account?}

    STEP7 -- DIFF = 0 --> STEP8[✓ BALANCED\nProceed to roll date]
    STEP7 -- DIFF > threshold --> BLOCK[🚫 BLOCKED\nShow discrepancy report\nAuditor must investigate\nOverride requires Manager PIN]
    BLOCK --> STEP7

    STEP8[ROLL BUSINESS DATE\nHotelBusinessDate.CurrentBusinessDate += 1\nDayEndStatus = COMPLETED\nNightAuditLog final entry written]

    STEP8 --> END([Night Audit Complete\nSystem accepts new postings\nfor new business date])
```

---

## Part 5: Folio Transaction Flow — How Each Posting Works

```mermaid
flowchart LR

    subgraph SOURCES["Posting Sources"]
        S1[Front Desk\nManual Charge]
        S2[Night Audit\nAuto Charge]
        S3[POS / Restaurant\nInterface]
        S4[Spa / Activity\nInterface]
        S5[Payment\nSettlement]
        S6[City Ledger\nTransfer]
    end

    subgraph VALIDATION["Validation Layer"]
        V1{Folio Open?\nNot Locked?}
        V2{Business Date\nOpen?}
        V3{Charge Code\nActive?}
    end

    subgraph POSTING["Core Posting — FolioTransaction"]
        P1[INSERT FolioTransaction\nDRCR · Amount · Category\nParentId · RootId · LinkedId]
        P2[INSERT FolioTransactionTax\nOne row per tax type]
        P3[UPDATE FolioBalance\nCurrentBalance += DR or -= CR]
        P4[INSERT GLPostingQueue\nOne row per GL account side]
    end

    subgraph RESULT["Outcome"]
        R1[Folio screen shows\nnew running balance]
        R2[In-House List shows\nupdated balance]
        R3[GL receives entry\nat night audit batch]
    end

    S1 & S2 & S3 & S4 & S5 & S6 --> V1
    V1 -- Yes --> V2
    V1 -- No --> ERR[Error: Folio locked\nor closed]
    V2 -- Yes --> V3
    V2 -- No --> ERR2[Error: Business date\nclosed]
    V3 -- Yes --> P1
    V3 -- No --> ERR3[Error: Invalid charge code]
    P1 --> P2
    P1 --> P3
    P1 --> P4
    P2 --> R1
    P3 --> R2
    P4 --> R3
```

---

## Part 6: The Tables Grouped by Domain

### Group 1 — Configuration (set up once, rarely changes)

```
TABLE               PURPOSE                                 KEY FIELDS
──────────────────  ──────────────────────────────────────  ──────────────────────────────
Property            One row per hotel/branch                PropertyId, CurrencyCode,
                                                            HighBalanceThreshold,
                                                            CheckInTime, CheckOutTime

RoomType            Categories of rooms (STD, DLX, STE)    RoomTypeId, MaxOccupancy

Room                Physical rooms                          RoomId, RoomNo, Floor,
                                                            Status (CLEAN/DIRTY/OOO)

RatePlan            Pricing plans (Rack, Corp, Package)     RatePlanId, IsPackage

MealPlan            Meal inclusions (RO, BB, HB, FB)        MealPlanCode

ChargeCode          Every charge type in the system         ChargeCodeId, Category (R/F/O/T),
                                                            TaxProfileId

TaxType             Government taxes (VAT, Service Charge)  TaxTypeCode, Rate,
                                                            CalculationMethod (% or Fixed)

TaxProfile          Groups of taxes applied together        TaxProfileId
TaxProfileDetail    Links TaxProfile → TaxType (many-many)  TaxProfileDetailId
```

### Group 2 — Guest and Company (built up over time, reused across visits)

```
TABLE               PURPOSE                                 KEY FIELDS
──────────────────  ──────────────────────────────────────  ──────────────────────────────
GuestProfile        One row per person, survives all stays  GuestProfileId, GuestType
                                                            (INDIVIDUAL / VIP / CORPORATE)

IDDocument          Passport/NIC records per guest          DocumentType, DocumentNo,
                                                            ExpiryDate

Company             Corporate accounts                      CompanyId, IsCityLedger,
                                                            PaymentTermDays, CreditLimit
```

### Group 3 — Reservation (one per stay, created before arrival)

```
TABLE               PURPOSE                                 KEY FIELDS
──────────────────  ──────────────────────────────────────  ──────────────────────────────
ReservationHeader   The booking itself                      ReservationNo, Status
                                                            (RESERVED/INHOUSE/CHECKEDOUT/
                                                            NOSHOW/CANCELLED/WAITLIST),
                                                            ArrivalDate, DepartureDate

ReservationRoomRate One row per night of stay               BusinessDate, RoomRate
                    Stores the rate for EACH night          RatePlanId, IsOverride
                    separately — supports mid-stay changes

ReservationNote     Freetext notes (allergies, VIP,         NoteType (HOUSEKEEPING/
                    preferences, complaints)                 RESTAURANT/BILLING/GENERAL)

GroupReservation    Header for group bookings               GroupCode, CompanyId
                    (tour groups, conference)
```

### Group 4 — Advance Deposit (money received before arrival)

```
TABLE                   PURPOSE                             KEY FIELDS
──────────────────────  ──────────────────────────────────  ──────────────────────────────
AdvanceDeposit          The deposit commitment              Amount, Status
                                                            (PENDING/RECEIVED/APPLIED/
                                                            REFUNDED/FORFEITED)

AdvanceDepositPayment   Actual money received for deposit   PaymentMethod, Amount,
                        (may be multiple instalments)       ReferenceNo, GLPosted
```

### Group 5 — Folio (the guest's financial account during the stay)

```
TABLE                   PURPOSE                             KEY FIELDS
──────────────────────  ──────────────────────────────────  ──────────────────────────────
FolioHeader             The account itself                  FolioNo (1,2,3 per reservation),
                        One reservation can have multiple   Status (O=Open S=Settled V=Void),
                        folios (e.g. separate company folio) InvoiceNo, IsLocked

FolioTransaction        Every financial line                DRCR, Amount, Category,
                        THE HEART OF THE SYSTEM             BusinessDate, IsVoided,
                        One row per event — never edit,     ParentTransactionId,
                        never delete                        LinkedTransactionId,
                                                            RootTransactionId

FolioTransactionTax     Tax breakdown per transaction       TaxTypeId, TaxableAmount,
                        One row per tax type per charge     TaxRate, TaxAmount, DRCR

FolioBalance            Pre-calculated running total        CurrentBalance (single decimal)
                        One row per FolioHeader             Updated on every posting
                        Used for: In-House List, High Bal   NOT used for folio display
                        alerts, GL reconciliation total     (folio recalculates live)

FolioNightlySnapshot    Frozen daily history per folio      BusinessDate, OpeningBalance,
                        Written ONCE at night audit end     all movement columns,
                        NEVER updated — immutable history   ClosingBalance
```

### Group 6 — Night Audit (the daily close process)

```
TABLE                       PURPOSE                         KEY FIELDS
──────────────────────────  ──────────────────────────────  ──────────────────────────────
HotelBusinessDate           Current open date per property  CurrentBusinessDate,
                            Controls what date is "today"   DayEndStatus
                            Locks system during day-end     (OPEN/RUNNING/COMPLETED)

DayEndSummaryGuestLedger    Hotel-wide one-row summary       BusinessDate, all revenue
                            per business date               buckets, three-section totals
                            What reconciles to GL           (Transient/AdvDep/CityLedger)

NightAuditLog               Step-by-step audit trail        Step, Status, Message,
                            of every night audit run        RunOn
```

### Group 7 — City Ledger (post-checkout company A/R)

```
TABLE                   PURPOSE                             KEY FIELDS
──────────────────────  ──────────────────────────────────  ──────────────────────────────
CityLedgerAccount       One invoice per checkout-to-CL      InvoiceNo, DueDate,
                        Links: Company → FolioHeader        PurchaseOrderNo, Amount,
                                                            OutstandingAmount,
                                                            Status (O/P/S/W)

CityLedgerPayment       Each payment from company           PaymentDate, PaymentAmount,
                        Can be partial (multiple payments   PaymentMethod, ReferenceNo,
                        to settle one invoice)              GLPosted
```

### Group 8 — GL Integration (bridge to accounting system)

```
TABLE                   PURPOSE                             KEY FIELDS
──────────────────────  ──────────────────────────────────  ──────────────────────────────
GLAccountMapping        Maps Category + TaxType → GL code   BlockCode, ChargeCodeCategory,
                        Replaces narration-based matching   TaxTypeId, GLAccountCode,
                        (solves the brittle text matching   DefaultDRCR
                        problem from the reference SQL)

GLPostingQueue          Buffer between FO system and GL     FolioTransactionId,
                        Created at posting time             GLAccountCode, DRCR, Amount,
                        Sent to eFinancials at night audit  Status (PENDING/SENT/FAILED)
                        Retry-safe (idempotent)

GLPostingLog            Result of each GL send attempt      ExternalTxnId (from eFinancials),
                        Full audit trail                    Success, ErrorMessage
```

---

## Part 7: The Three-Bucket Ledger — How Tables Feed Each Report

```mermaid
flowchart TB

    subgraph FOLIO["FolioTransaction rows (source of truth)"]
        FT1["Category R · DRCR D · Room Revenue"]
        FT2["Category F · DRCR D · F&B Revenue"]
        FT3["Category T · DRCR D · Tax Posted"]
        FT4["Category M · DRCR C · Tax Removal"]
        FT5["Category P · DRCR C · Payment"]
        FT6["Category X · DRCR C · City Ledger Transfer"]
        FT7["Category A · DRCR C · Advance Deposit Applied"]
    end

    subgraph SNAPSHOT["FolioNightlySnapshot (frozen per folio per date)"]
        SN["OpeningBal · RoomRev · FnB · Tax · TaxRemoval\nRebates · Payments · CityLedgerTransfer · ClosingBal"]
    end

    subgraph SUMMARY["DayEndSummaryGuestLedger (one row per hotel per date)"]
        SM["OpeningBal · RoomRevenue · FnBRevenue · OtherRevenue\nTaxPosted · TaxRemoval · Settlements\nTransferToCityLedger · ClosingBalance\n───\nCityLedgerOpening → CityLedgerClosing\nAdvDepositOpening → AdvDepositClosing"]
    end

    subgraph BALANCE["FolioBalance (live current total)"]
        FB["CurrentBalance per folio\nUpdated on every posting"]
    end

    subgraph REPORTS["Reports and Screens"]
        R1["📋 Folio Screen\nRecalculated live from\nFolioTransaction rows"]
        R2["📺 In-House List\nReads FolioBalance\nFast, no recalculation"]
        R3["📄 Guest Ledger Detail\nReads FolioNightlySnapshot\nPer-reservation, per-date"]
        R4["📊 Guest Ledger Summary\nReads DayEndSummaryGuestLedger\nOne-page hotel-wide, GL reconciliation"]
        R5["📈 City Ledger Aging\nReads CityLedgerAccount\nGrouped by 0-30 / 31-60 / 61-90 days"]
    end

    FT1 & FT2 & FT3 & FT4 & FT5 & FT6 & FT7 --> SNAPSHOT
    FT1 & FT2 & FT3 & FT4 & FT5 & FT6 & FT7 --> SUMMARY
    FT1 & FT2 & FT3 & FT4 & FT5 & FT6 & FT7 --> BALANCE

    SNAPSHOT --> R1
    SNAPSHOT --> R3
    BALANCE  --> R2
    SUMMARY  --> R4
    SNAPSHOT -.->|"sum all folios\n= hotel total"| SUMMARY
```

---

## Part 8: Key Design Rules — Summary

```
RULE                          WHY
────────────────────────────  ──────────────────────────────────────────────────────────
1. Amount always positive      Makes SUM queries clean: SUM(Amount WHERE DRCR='D')
   Direction always in DRCR    Never negative amounts stored

2. Never DELETE transactions   Regulatory requirement: every charge is auditable
   Never UPDATE amounts        Void + Reverse + Repost instead

3. FolioBalance is a cache     Only used for fast reads (In-House List, high bal check)
   Not the source of truth     FolioTransaction rows are the source of truth
                               FolioBalance can always be recalculated if corrupted

4. FolioNightlySnapshot is     Once written at night audit, NEVER update
   immutable history           If a charge is backdated: update CURRENT snapshot only,
                               OLD snapshot stays frozen (shows what was reported that night)

5. GLPostingQueue decouples    FO system doesn't wait for GL system to respond
   FO from GL                  Queue is sent async, retried if failed
                               GLPostingLog gives full send history

6. GLAccountMapping by code    Replaces fragile narration LIKE matching
   not by text                 ChargeCodeCategory + TaxTypeId → GLAccountCode
                               If GL account changes: update ONE mapping row

7. ReservationRoomRate per     Enables: mid-stay rate changes, promotions for specific
   night not per stay          nights, package nights vs regular nights — all visible

8. Three-bucket always         Transient + AdvanceDeposit + CityLedger always sum to
   reconciles to GL            their respective GL control accounts
                               Night audit blocked if any bucket doesn't match
```

---

*File: 24_Clean_Modern_Hotel_PMS_Table_Design_Full_Lifecycle.md*
*Created: 2026-03-13*
*Project: Scienter Hotel ERP — Guest Ledger Module*
*Clean-slate design — independent of current system*
