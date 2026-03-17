# Complete Transaction Flows & Ledger Concepts
## New Folio Creation · POS/SAP Interfaces · Advance · Cancellation · Early Departure
## Guest Ledger In-House · General Ledger In-House

---

## SECTION 1 — What Is a Guest Ledger vs. General Ledger?

Before getting into the flows, understand the two ledgers and why both exist.

```
┌─────────────────────────────────────────────────────────────────────────────┐
│  GUEST LEDGER (Operational / In-House)                                      │
│                                                                             │
│  Purpose : Track what every in-house guest currently OWES the hotel         │
│  Audience: Front Desk · Night Auditor · Cashier                             │
│  Timing  : Updated in REAL TIME — every posting immediately changes balance │
│  Scope   : Only ACTIVE in-house reservations (guests physically in hotel)   │
│                                                                             │
│  Answer to: "Room 205 — what is the guest's current bill?"                  │
│             "Total outstanding balance across all in-house guests?"         │
└─────────────────────────────────────────────────────────────────────────────┘

┌─────────────────────────────────────────────────────────────────────────────┐
│  GENERAL LEDGER (Financial / Accounting)                                    │
│                                                                             │
│  Purpose : Record every financial event as double-entry journal entries     │
│  Audience: Accountants · Finance Manager · Auditors                        │
│  Timing  : Posted ONCE per day — during or after the night audit            │
│  Scope   : All transactions (in-house + checked-out + advance + city ledger)│
│                                                                             │
│  Answer to: "What was total Room Revenue for October?"                      │
│             "What is our Accounts Receivable balance?"                      │
│             "What is the Tax Liability owed to the government?"             │
└─────────────────────────────────────────────────────────────────────────────┘
```

### The Relationship Between Them

```mermaid
flowchart LR
    subgraph GL_IN["Guest Ledger (Live)"]
        FC[FolioChargers\nEvery posting in real time]
        EP[ExtraPostings\nF&B, Laundry, Misc]
        SF[SettledFolios\nPayments received]
    end

    subgraph BRIDGE["Night Audit Bridge"]
        SGL[DayEnd_SummaryGuestLedger_M_Save\nAggregates the day's transactions\nby charge code and DR/CR]
    end

    subgraph GL_FIN["General Ledger (Accounting)"]
        JE[Journal Entries\nDebit = Credit always\nBy GL Account Code]
        TB[Trial Balance\nAll accounts balance]
        PL[P&L Report\nRevenue vs. Expenses]
    end

    FC --> SGL
    EP --> SGL
    SF --> SGL
    SGL -->|GL_POSTING_COMMON_SP| JE
    JE --> TB --> PL
```

---

## SECTION 2 — New Folio Creation

A folio is automatically created when a reservation is checked in.
But new folios can also be created manually during the stay (for splits, company billing, etc.)

### 2.1 Auto Folio at Check-In

```mermaid
sequenceDiagram
    participant FD as Front Desk
    participant CTRL as ReservationController
    participant DB as SQL Server

    FD->>CTRL: Check In guest (ReservationHeaderId)
    CTRL->>DB: SP: CheckIn_T_Save / ReservationHeader_T_CheckIn
    Note over DB: Creates FolioHeader record:\n  FolioNo = next available number\n  ReservationHeaderId = linked\n  GuestName from GuestProfiles\n  IsSettled = false
    DB->>DB: Creates default Folio 1 (Room charges)
    DB-->>FD: Check-in confirmed, FolioNo assigned

    Note over FD: Guest is now IN-HOUSE\nFolio 1 is open and active\nCharges will post here
```

**What gets created:**
- One `FolioHeader` record with `FolioNo = 1` (or next available)
- `ReservationHeaders.StatusId` → In-House
- Guest appears in the **Guest Ledger In-House** report immediately

### 2.2 New Folio During Stay (Folio Split)

A second or third folio is created when:
- Company pays room, guest pays extras → Split into Folio 1 (room) and Folio 2 (F&B)
- Group reservation → Each room gets its own folio
- Guest requests separate bill for personal and business charges

```mermaid
flowchart TD
    A([Cashier requests folio split]) --> B[FolioManagementController]
    B --> C[FolioService.SplitFolios\nReservationHeaderId, RoomId\nList of posting categories per folio]
    C --> D[FolioEntry.SplitFolios\nJSON of category assignments]
    D --> E[(SP: FolioSplit_T_Update)]

    E --> F{What the SP does}
    F --> G[Creates new FolioHeader\nFolioNo = 2, 3, etc.]
    F --> H[Moves existing FolioChargers\nto the correct folio number\nbased on PostingCategoryId]
    F --> I[Future postings routed\nto the correct folio\nbased on ChargeCode mapping]

    G & H & I --> J([Two or more active folios\nfor the same reservation])
    J --> K[Each folio settled separately\nat checkout]
```

---

## SECTION 3 — POS System Posting Revenue to Guest Room

The POS system (restaurant, bar, room service) posts charges directly to the guest's folio.
This is the most common "external system → guest ledger" integration.

### 3.1 POS → Room Charge Flow

```mermaid
sequenceDiagram
    participant WAITER as Waiter / POS Terminal
    participant POS as POS System
    participant API as Front Office API
    participant CTRL as PostingController
    participant SVC as PostingService
    participant ENTRY as PostingEntry
    participant DB as SQL Server (Main)

    WAITER->>POS: Guest signs bill to room\n"Post to Room 205"
    POS->>POS: Look up Room 205 in POS\nVerify guest is in-house

    POS->>API: GET /api/POSApi/RoomDetails?roomId=205
    API->>DB: SP: POSApi_RoomDetails_T_Select\n@RoomId, @PropertyId
    DB-->>API: ReservationHeaderId, GuestName, FolioNo, Status
    API-->>POS: Room details confirmed

    POS->>API: POST /api/Posting/SaveInHousePOSAPIPosting
    Note over POS: Sends Posting object:\n  RoomDetails[ReservationHeaderId]\n  Amount, AmountFC, ConvertionRate\n  ChargeCodeId (F&B code)\n  TaxGroupId\n  DRCR = 'D'\n  RestaurantOrderNo\n  isRestaurantBill = true

    API->>CTRL: SaveInHousePOSAPIPosting(posting, orderNo, propertyId, userId)
    CTRL->>SVC: SaveInHousePOSAPIPosting(...)
    SVC->>ENTRY: SaveInHousePOSAPIPosting(postingJson, orderNo, propertyId, userId, true)
    ENTRY->>DB: SP: Posting_InHouse_T_Save\n@postingData (JSON)\n@isRestaurantBill = true\n@RestaurantOrderNo\n@PropertyId, @UserId

    Note over DB: Inside SP:
    DB->>DB: INSERT ExtraPostings (header record)
    DB->>DB: INSERT ExtraPostingDetails (line items)
    DB->>DB: INSERT FolioChargers (links to guest folio)
    DB->>DB: Calculate tax breakdown

    DB-->>POS: POSAPIPosting result (DocumentNo, Amount, Status)
    POS-->>WAITER: Bill posted to room ✓\nDocument No: EP-2024-0891
```

### 3.2 POS Room List for Posting

Before posting, POS retrieves the live room list to show which rooms are in-house:

```
GET /api/POSApi/RoomList?roomStatus=1&propertyId=1
→ SP: POSApi_RoomList_T_Select
→ Returns: RoomNo, GuestName, ReservationNo, FolioNo, CheckInDate, CheckOutDate

This list is used by:
  - Restaurant: to show "post to room" dropdown
  - Bar: to charge drinks to room
  - Spa: to post treatment charges
  - Minibar: automated minibar system
```

---

## SECTION 4 — SAP / External System Posting

Systems like SAP, Oracle, or any third-party system post revenue through the same
`Posting_InHouse_T_Save` stored procedure via the API.

### 4.1 External System Integration Architecture

```mermaid
flowchart TD
    subgraph EXTERNAL["External Revenue Sources"]
        POS_SYS[POS System\nRestaurant / Bar / Room Service]
        SPA_SYS[Spa Management System]
        MINIBAR[Minibar Automation System]
        PHONE[Telephone Billing System]
        LAUNDRY_SYS[Laundry Management System]
        SAP_EXT[SAP / ERP System\nConference / Banquet billing]
        PARKING[Parking System]
    end

    subgraph API_LAYER["Front Office API Layer"]
        AUTH[Authentication\nPropertyId + UserId validation]
        VALIDATE[Pre-Post Validation\nRoom in-house check\nCharge code exists\nConversion rate > 0]
        ROUTE[Route to correct SP\nbased on bill type]
    end

    subgraph POSTING_SP["Core Posting SP"]
        SP[Posting_InHouse_T_Save\nSingle entry point for ALL sources\nHandles JSON parameter]
    end

    subgraph FOLIO_DB["Guest Folio Tables"]
        EP_TBL[ExtraPostings]
        EPD_TBL[ExtraPostingDetails]
        FC_TBL[FolioChargers]
    end

    POS_SYS --> AUTH
    SPA_SYS --> AUTH
    MINIBAR --> AUTH
    PHONE --> AUTH
    LAUNDRY_SYS --> AUTH
    SAP_EXT --> AUTH
    PARKING --> AUTH

    AUTH --> VALIDATE --> ROUTE --> SP
    SP --> EP_TBL
    SP --> EPD_TBL
    SP --> FC_TBL
```

### 4.2 What the Posting Object Must Carry (For Any External System)

```json
{
  "DocNo": "SAP-CONF-2024-001",
  "BillTypeId": 3,
  "CurrencyId": 1,
  "Amount": 50000.00,
  "AmountFC": 0.00,
  "ConvertionRate": 1.0,
  "ChargeCodeId": 15,
  "PostingCategoryId": 4,
  "TaxGroupId": 2,
  "DRCR": "D",
  "ChargeDate": "2024-10-15",
  "Remarks": "Conference Room Hire - 15 Oct",
  "RoomDetails": [
    {
      "ReservationHeaderId": 1042,
      "PropertyId": 1
    }
  ],
  "TaxBreakup": [
    { "TaxTypeId": 1, "TaxAmount": 7500.00 }
  ]
}
```

**Rule:** Every external system MUST provide a valid `ReservationHeaderId` and
`ChargeCodeId`. Without these, the SP cannot link the charge to the correct folio
and GL account.

---

## SECTION 5 — Advance Payments: Full Lifecycle

Advance payments are the most complex transaction type because they touch
**three different ledger positions** at different points in the guest journey.

### 5.1 Advance at Reservation Level (Before Check-In)

```mermaid
flowchart TD
    A([Reservation Made]) --> B[ReservationHeaders created\nStatus = RESERVED]
    B --> C{Advance Required?}
    C -->|No| D([Wait for check-in])
    C -->|Yes| E[AdvancedPaymentController]

    E --> F[AdvancePaymentService.Save\nPosting object → JSON]
    F --> G[(SP: Advance_Payment_T_Save\n@AdvancePayment JSON\n@UserId, @PropertyId)]

    G --> H{What SP creates}
    H --> I[ExtraPostings record\nDocumentNo = ADV-2024-001\nStatus = ADVANCE\nChargeCodeId = Advance Deposit code\nDRCR = 'C' ← Credit to guest]
    H --> J[FolioChargers record\nAdvance amount as CR entry\nReduces what guest will owe]
    H --> K[Receipt generated\nfor guest]

    I & J & K --> L([Advance recorded\nGuest Ledger shows credit balance])

    L --> M{Guest Journey}
    M -->|Guest checks in| N[Advance remains as CR on folio\nRoom charges (DR) accumulate against it]
    M -->|Guest cancels| O[Advance Cancellation flow\nSee Section 5.3]
    M -->|Guest no-shows| O
```

**GL Position at advance receipt:**
```
DR  Cash / Bank Account          20,000
    CR  Advance Deposits Liability    20,000
```
*(Revenue NOT yet recognized — it is a liability until the service is delivered)*

### 5.2 Advance Application at Check-In / During Stay

```mermaid
flowchart TD
    A([Guest Checks In]) --> B[FolioHeader created\nAdvance CR already on folio]
    B --> C{Running Balance on Folio}
    C --> D[Debits: Room charges, F&B, Laundry\naccumulate daily via night audit\nand extra postings]
    D --> E[Credits: Advance deposit\nalready on the folio from reservation stage]

    E --> F[Net Balance = Total Debits - Advance Credit]

    F --> G([Guest Checks Out])
    G --> H[CalculateFolioChargersToBill SP\nComputes net balance after advance]
    H --> I{Net Balance at Checkout}
    I -->|Balance > 0| J[Guest pays remaining amount\nCash / Card / Company]
    I -->|Balance = 0| K[Advance exactly covered the bill\nZero balance checkout]
    I -->|Balance < 0| L[Hotel owes guest a refund\nSee Section 5.3 - Advance Refund]

    J --> M[(Save_Folio SP\nSettles the folio)]
    K --> M
    L --> N[Advance Refund flow]
```

**GL Position at checkout (advance consumed):**
```
DR  Advance Deposits Liability   20,000    ← clears the liability
    CR  Guest Ledger Control          20,000    ← reduces what guest owed
```

### 5.3 Advance Cancellation / Refund

```mermaid
flowchart TD
    A{Reason for Advance Return}
    A -->|Guest cancels reservation| B[CancelReservation flow\n+ advance refund]
    A -->|Guest checks out with credit balance| C[Over-advance refund at checkout]
    A -->|Advance cancelled before arrival| D[AdvanceCancelationController]

    B & D --> E[AdvancePaymentService.SaveCancelAdvance\nPosting object → JSON]
    E --> F[(SP: Advance_Payment_Cancellation_T_Save\n@AdvanceCancelJson\n@UserId, @PropertyId)]

    F --> G{SP Actions}
    G --> H[Creates REVERSAL ExtraPostings record\nDRCR = 'D' reverses original 'C'\nDocumentNo = ADV-CANCEL-2024-001]
    G --> I[Updates original advance record\nStatus = CANCELLED]
    G --> J[FolioChargers updated\nAdvance credit removed from folio]

    H & I & J --> K([Advance cancelled in system])
    K --> L[Physical refund to guest\nCash / Bank Transfer / Card reversal]

    C --> M[Cashier identifies credit balance\nat checkout]
    M --> N[CreditOrDebitNotesNewService\nSave_FolioDetails]
    N --> O[(SP: CreditOrDebitNotesNew_Save_FolioDetails\nCreates credit note for the over-advance)]
    O --> P[Refund issued\nDocumented in credit/debit notes]
```

**GL Position at advance refund:**
```
DR  Advance Deposits Liability   20,000    ← clears remaining liability
    CR  Cash / Bank Account           20,000    ← money goes back to guest
```

---

## SECTION 6 — Reservation Cancellation & Guest Ledger Impact

Cancellation must reflect on the guest ledger because:
- Any advances must be returned or retained (cancellation fee)
- Cancellation charges may apply
- City ledger / company accounts must be notified
- The room must be freed and revenue forecasts updated

### 6.1 Cancellation Without Advance

```mermaid
flowchart TD
    A([Guest Cancels Reservation]) --> B[ReservationController\nCancelReservationService.Save]
    B --> C[CancelReservationEntry.Save\nList of reservations → JSON]
    C --> D[(SP: CancelReservation_M_Save\n@SelectedReservationListJson\n@UserId, @PropertyId)]

    D --> E{SP Actions}
    E --> F[ReservationHeaders.StatusId → CANCELLED]
    E --> G[Room freed — available for new bookings]
    E --> H[Cancellation reason + timestamp logged]

    F & G & H --> I([No financial impact\nGuest ledger unaffected\nNo folio was ever opened])

    I --> J[Cancellation confirmation\nsent to guest]
```

### 6.2 Cancellation With Advance (Cancellation Fee Applied)

```mermaid
flowchart TD
    A([Guest Cancels — Advance Was Paid]) --> B{Cancellation Policy}

    B -->|Full refund — no penalty| C[Full advance refund\nSee Section 5.3]
    B -->|Partial refund — cancellation fee| D[Calculate cancellation fee\nbased on CancellationPolicy table]
    B -->|No refund — within no-show window| E[Retain full advance\nas cancellation revenue]

    D --> F[Post CANCELLATION CHARGE to folio\nChargeCode = Cancellation Fee\nAmount = fee amount\nDRCR = 'D']
    F --> G[Post ADVANCE REFUND for remainder\nAmount = Advance - Fee]
    G --> H[Net = fee retained by hotel\nRemainder returned to guest]

    E --> I[Post ADVANCE FORFEITURE entry\nChargeCode = Cancellation Revenue\nAdvance amount transferred to revenue]
    I --> J[DR Advance Deposits Liability\nCR Cancellation Revenue account]

    H & J --> K([Reservation cancelled\nLedger reflects final position])
```

### 6.3 How Cancellation Appears on Guest Ledger Report

```
GUEST LEDGER REPORT — Cancelled Reservations
─────────────────────────────────────────────────────────────────────────
Reservation  Guest          Check-In    Check-Out   Status      Balance
─────────────────────────────────────────────────────────────────────────
RES-1001     John Smith     15-Oct      18-Oct      CANCELLED   0.00
  └─ ADV-001    Advance Received          -20,000.00 CR
  └─ CXL-001    Cancellation Fee          +5,000.00  DR
  └─ REF-001    Refund Issued             +15,000.00 DR
                                          ──────────
                                          Net: 0.00  ← balanced

RES-1002     Jane Doe       20-Oct      22-Oct      CANCELLED   20,000.00
  └─ ADV-002    Advance Received          -20,000.00 CR
  └─ FORF-001   Advance Forfeited         +20,000.00 DR (no-show)
                                          ──────────
                                          Net: 0.00  ← balanced
```

---

## SECTION 7 — Early Departure

Early departure = guest leaves before their originally booked departure date.
This creates financial and operational impacts that must be handled carefully.

### 7.1 Early Departure Flow

```mermaid
flowchart TD
    A([Guest Wants to Leave Early]) --> B[Night Auditor / Front Desk identifies\nearly departure request]

    B --> C{Early Departure Policy}

    C -->|No charge — guest free to leave| D[FolioManagementController\nProcess checkout on current date]
    C -->|Early departure fee applies| E[Post Early Departure Charge first]
    C -->|Room revenue through original date| F[Decide: charge remaining nights\nor waive?]

    E --> G[PostingController.SaveInHouse\nAmount = Early Departure Fee\nChargeCode = Early Departure Fee code\nDRCR = 'D'\nChargeDate = today]
    G --> H[Fee added to folio\nGuest settles including fee]

    F -->|Charge remaining nights| I[Post room charge for each\nunconsumed night\nDRCR = 'D'\nChargeCode = Early Departure Room Revenue]
    F -->|Waive remaining nights| J[No additional charges\nNote recorded on reservation]

    D & H & I & J --> K[Calculate final folio balance\nCalculateFolioChargersToBill SP]
    K --> L[Guest settles outstanding balance\nSave_Folio SP]
    L --> M[ReservationHeaders.DepartureDate\nupdated to actual checkout date]
    M --> N[Room status → Vacant/Dirty\nHousekeeping notified]

    N --> O([Guest checked out\nFolio settled and closed])
```

### 7.2 What the Early Departure Affects in the Ledger

```
BEFORE EARLY DEPARTURE (Original booking: 3 nights, Room 205):
─────────────────────────────────────────────────────────────────
Date        Transaction             DR          CR
─────────────────────────────────────────────────────────────────
15 Oct      Room Charge (Night 1)   15,000
16 Oct      F&B - Breakfast          2,500
16 Oct      Room Charge (Night 2)   15,000
                                    ───────     ───────
            Running Balance          32,500      0
                                    ═══════ Balance Owed: 32,500

GUEST DECIDES TO LEAVE ON 17 OCT (Night 3 not consumed):

17 Oct      Early Departure Fee      5,000      ← penalty charged
17 Oct      [Night 3 room charge     15,000]    ← only if policy = charge
                                    ───────
            Final Balance:           52,500 (if night 3 charged)
            OR                       37,500 (if only fee)

17 Oct      Cash Settlement                     52,500 or 37,500
                                    ─────────────────────────────
            FOLIO CLOSED — Balance: 0.00
```

### 7.3 Revenue Impact on Night Audit

If early departure happens BEFORE night audit runs:
- Night audit's `DayEnd_CompleteDayEnd` will NOT post room charge for that room
  (reservation is already checked out, status = Departed)
- This is correct — do not post room charge for a departed guest

If early departure happens AFTER night audit already posted room charge:
- Room charge for that night already exists on the folio
- Cashier must decide: keep it (guest pays), void it, or apply rebate
- `ExtraPostings_T_Void` or `DirectRebate` SP handles the reversal

---

## SECTION 8 — Room-to-Room Transfer: Complete Ledger Impact

### 8.1 Transfer Types and When to Use Each

```
TYPE 1: FULL FOLIO TRANSFER
  - All charges from Room A move to Room B
  - Use when: Guest changes rooms mid-stay, group room changes
  - SP: Folio_T_RoomToRoomTransfer

TYPE 2: LINE ITEM TRANSFER
  - Only selected charge lines move
  - Use when: One specific charge was posted to wrong room
  - SP: Folio_T_LineItemRoomToRoomTransfer

TYPE 3: FOLIO NUMBER EXCHANGE
  - Swaps folio numbers between two reservations
  - Use when: Company room and personal room billing need to be swapped
  - SP: FolioNoExchange_T_Update
```

### 8.2 Transfer Flow and Ledger Tracing

```mermaid
sequenceDiagram
    participant CASHIER
    participant SVC as FolioService
    participant DB as SQL Server

    CASHIER->>SVC: LineItemRoomToRoomTransferSave\n(folioDetailIdsJson, transferToRoomId)
    SVC->>DB: SP: Folio_T_LineItemRoomToRoomTransfer\n@FolioDetailIdsJson\n@TransferToRoomId\n@UserId, @PropertyId

    Note over DB: For each FolioDetailId in JSON:

    DB->>DB: Read original FolioChargers record (Source)
    DB->>DB: INSERT new FolioChargers record in Target room\n  ReservationHeaderId = Target reservation\n  FolioNo = Target folio\n  ChargeAmount = same amount\n  DRCR = same\n  TransferRefFolioDetailID = Source.FolioDetailId ← LINK

    DB->>DB: Mark Source FolioChargers record:\n  IsTransferred = true\n  TransferRefFolioDetailID = new Target record ID

    DB-->>CASHIER: Transfer confirmed

    Note over CASHIER: Source folio: charge is gone\nTarget folio: charge appears\nBoth records exist in DB\nLinked by TransferRefFolioDetailID
```

### 8.3 How Transfer Balances the Guest Ledger

```
BEFORE TRANSFER:
─────────────────────────────────────────────────────────────────
Room 201 (Folio)                    Room 205 (Folio)
  Room Charge   DR  15,000            Room Charge   DR  15,000
  F&B           DR   5,000  ←  This charge was meant for Room 205
  Balance:          20,000            Balance:          15,000

AFTER LINE ITEM TRANSFER (F&B 5,000 moved from 201 to 205):
─────────────────────────────────────────────────────────────────
Room 201 (Folio)                    Room 205 (Folio)
  Room Charge   DR  15,000            Room Charge   DR  15,000
  F&B [XFER]   [DR   5,000]          F&B [FROM 201] DR   5,000
  Balance:          15,000            Balance:          20,000

TOTAL HOTEL REVENUE: 35,000 — unchanged. Just moved between rooms.
No GL impact — same revenue account, different folio.

AUDIT TRAIL (in DB):
  Original record FolioDetailId=101 in Room 201 → IsTransferred=true
  New record FolioDetailId=155 in Room 205 → TransferRefFolioDetailID=101
```

---

## SECTION 9 — Guest Ledger In-House Report

### 9.1 What Is the Guest Ledger In-House Report?

This is the **most important operational report** in a hotel.
It shows every in-house guest's current financial position — what they owe, what they have paid,
what credits are on their account.

```
GUEST LEDGER IN-HOUSE REPORT
Property: Grand Hotel    Date: 15-Oct-2024    Time: 08:00
─────────────────────────────────────────────────────────────────────────────────
Room  Reservation   Guest Name        Arrival    Departure   Folio  Open Balance
─────────────────────────────────────────────────────────────────────────────────
101   RES-1001      Mr. John Smith    12-Oct     18-Oct        1      45,500.00
                   (Company: ABC Corp)               Folio 2     25,000.00
102   RES-1002      Mrs. Jane Doe     14-Oct     16-Oct        1       8,200.00
103   RES-1003      Mr. Kumar Singh   15-Oct     20-Oct        1      15,000.00
                    [ADVANCE CREDIT]                          (5,000.00)
                    [Net Balance]                             10,000.00
─────────────────────────────────────────────────────────────────────────────────
                                              TOTAL IN-HOUSE BALANCE:  83,700.00
─────────────────────────────────────────────────────────────────────────────────

BREAKDOWN BY CHARGE TYPE:
  Room Revenue (posted last night audit):          65,000.00
  Food & Beverage:                                  12,500.00
  Laundry:                                           3,200.00
  Advance Credits (deducted):                       (5,000.00)
  ─────────────────────────────────────────────────────────────
  NET GUEST LEDGER BALANCE:                         83,700.00
```

### 9.2 How the Guest Ledger Balance Is Calculated

```
For each in-house reservation:

Guest Ledger Balance =
    SUM(FolioChargers.ChargeAmount WHERE DRCR='D' AND IsVoided=0)   ← all debits (charges)
  - SUM(FolioChargers.ChargeAmount WHERE DRCR='C' AND IsVoided=0)   ← all credits (advance, rebate)
  - SUM(SettledFolios payments already collected)                    ← partial payments

A positive balance = guest still owes the hotel
A negative balance = hotel owes the guest (over-advance or error)
Zero balance = fully settled
```

### 9.3 Guest Ledger In-House vs. City Ledger

```mermaid
flowchart LR
    subgraph INHOUSE["Guest Ledger — In-House"]
        IH1[Room 101 - Mr. Smith - 45,500]
        IH2[Room 102 - Ms. Doe - 8,200]
        IH3[Room 103 - Mr. Kumar - 10,000]
        IH_TOT[TOTAL: 63,700]
    end

    subgraph CHECKOUT["Guest Ledger — Checked Out Today"]
        CO1[RES-950 - Mr. Ali - SETTLED 0.00]
        CO2[RES-951 - Ms. Park - SETTLED 0.00]
    end

    subgraph CITY["City Ledger — Accounts Receivable"]
        CL1[ABC Corp - Invoice #INV-501 - 25,000]
        CL2[Travel Agency XYZ - 80,000]
        CL_TOT[TOTAL A/R: 105,000]
    end

    IH1 -->|Mr. Smith checks out\nCompany billing| CL1
    CO1 -->|Settled| ZERO([Cash/Card received\nNo more balance])
    IH3 -->|Check out tomorrow| CHECKOUT
```

---

## SECTION 10 — General Ledger In-House Report

### 10.1 What Is the GL In-House Report?

While the Guest Ledger shows individual guest balances,
the **GL In-House Report** shows the **accounting position** — how front office activity
maps to the chart of accounts.

It answers: *"If we closed the books right now, what would each GL account show?"*

```
GENERAL LEDGER IN-HOUSE REPORT (Pre-Night-Audit Snapshot)
Property: Grand Hotel    Hotel Date: 15-Oct-2024
─────────────────────────────────────────────────────────────────────────────────
GL Account          Account Name                 Debits      Credits     Balance
─────────────────────────────────────────────────────────────────────────────────
1100                Guest Ledger Control         83,700.00               83,700.00 DR
  (= Total of all in-house guest open balances)

4010                Room Revenue                              65,000.00  65,000.00 CR
4020                Food & Beverage Revenue                   12,500.00  12,500.00 CR
4030                Laundry Revenue                            3,200.00   3,200.00 CR

2100                Tax Liability - VAT                        4,875.00   4,875.00 CR
  (15% on F&B + Laundry)

2200                Advance Deposits Liability    5,000.00               5,000.00 DR
  (advance received, not yet consumed)

─────────────────────────────────────────────────────────────────────────────────
CONTROL CHECK:
  Total Debits  = 83,700 + 5,000 = 88,700
  Total Credits = 65,000 + 12,500 + 3,200 + 4,875 + 5,000 + ...
  DR = CR ✓  (double-entry is balanced)
─────────────────────────────────────────────────────────────────────────────────
```

### 10.2 How GL In-House Differs from Guest Ledger In-House

```
GUEST LEDGER IN-HOUSE                    GENERAL LEDGER IN-HOUSE
──────────────────────────────────────   ───────────────────────────────────────
Shows: individual guest balances         Shows: account-level totals
Who reads it: Front desk, cashier        Who reads it: Accountant, finance manager
Frequency: Real-time                     Frequency: End of day (after GL posting)
Source: FolioChargers table              Source: Journal entries in GL system
Format: Guest × folio × balance          Format: Account code × debit × credit
Purpose: Operational (who owes what?)   Purpose: Financial (revenue recognized?)
Control: Folio balances                  Control: Debits must equal Credits always
```

### 10.3 The Complete Picture — How It All Connects

```mermaid
flowchart TD
    subgraph SOURCES["Revenue Sources (During Day)"]
        R1[Room Revenue\nnightly auto-post]
        R2[POS → Room Charge\nRestaurant / Bar]
        R3[SAP / External\nConference / Banquet]
        R4[Manual Posting\nMiscellaneous charges]
        R5[Advance Payment\nDeposit collected]
        R6[Early Departure Fee]
    end

    subgraph GUEST_LEDGER["Guest Ledger (FolioChargers)"]
        FC_TABLE[Every DR and CR\nper reservation per folio\nReal-time\nGuest Ledger In-House Report\n= SUM of open balances]
    end

    subgraph CANCELLATION["Cancellation / Adjustment Events"]
        CXL[Reservation Cancelled\n→ Status updated\n→ Advance refunded or forfeited]
        XFER[Room Transfer\n→ Charges moved between folios]
        VOID[Void Posting\n→ Reversal entry added]
        DISC[Discount / Rebate\n→ CR entry added]
        TAX_REM[Tax Removal\n→ Tax amount reversed]
    end

    subgraph SETTLEMENT["Settlement"]
        SETT[Guest Pays at Checkout\n→ SettledFolios record\n→ Folio balance = 0]
        CITY_L[Company Pays Later\n→ Balance moves to City Ledger\n→ A/R outstanding]
    end

    subgraph NIGHT_AUDIT["Night Audit (Midnight)"]
        NA[DayEnd_CompleteDayEnd\nRoom charges for all in-house rooms]
        SGL[DayEnd_SummaryGuestLedger_M_Save\nAggregates day's transactions]
        GL_SP[GL_POSTING_COMMON_SP\nCreates journal entries]
    end

    subgraph GL["General Ledger (Accounting)"]
        JE[Journal Entries\nRoom Revenue / F&B Revenue / Tax\nCash / Card / City Ledger\nAdvance Liability]
        GL_REPORT[GL In-House Report\nAccount balances\nTrial Balance]
    end

    R1 & R2 & R3 & R4 & R5 & R6 --> GUEST_LEDGER
    CXL & XFER & VOID & DISC & TAX_REM --> GUEST_LEDGER
    GUEST_LEDGER --> SETTLEMENT
    SETTLEMENT --> CITY_L

    GUEST_LEDGER --> NA
    NA --> SGL --> GL_SP
    GL_SP --> JE --> GL_REPORT
```

---

## SECTION 11 — Revenue Posting Rules: How to Post the Correct Revenue Type

A charge code must be matched to the correct posting category and GL account.
This is the mapping table that ensures correct revenue recognition.

### 11.1 Charge Code → Posting Category → GL Account Mapping

```
CHARGE               POSTING CATEGORY    DRCR    GL ACCOUNT
────────────────────────────────────────────────────────────────────────
Room Charge          Room Revenue        DR      Guest Ledger Control
  └─ GL Counter                         CR      Room Revenue 4010

F&B - Restaurant     Food & Beverage     DR      Guest Ledger Control
  └─ GL Counter                         CR      F&B Revenue 4020
  └─ Tax                                CR      Tax Liability 2100

F&B - Room Service   Food & Beverage     DR      Guest Ledger Control
  └─ GL Counter                         CR      F&B Revenue 4020

Laundry              Laundry             DR      Guest Ledger Control
  └─ GL Counter                         CR      Laundry Revenue 4030

Telephone            Miscellaneous       DR      Guest Ledger Control
  └─ GL Counter                         CR      Telephone Revenue 4040

Minibar              Miscellaneous       DR      Guest Ledger Control
  └─ GL Counter                         CR      Minibar Revenue 4050

Advance Payment      Advance Deposits    DR      Cash / Bank 1001
  └─ GL Counter                         CR      Advance Liability 2200

Cash Settlement      Settlement          DR      Cash Account 1001
  └─ GL Counter                         CR      Guest Ledger Control

Card Settlement      Settlement          DR      Card Receivable 1110
  └─ GL Counter                         CR      Guest Ledger Control

City Ledger          Settlement          DR      City Ledger A/R 1200
  └─ GL Counter                         CR      Guest Ledger Control

Discount             Discount            DR      Discount Expense 5010
  └─ GL Counter                         CR      Guest Ledger Control

Rebate               Rebate              DR      Rebate Expense 5020
  └─ GL Counter                         CR      Guest Ledger Control

Tax Removal          Tax                 DR      Tax Liability 2100
  └─ GL Counter                         CR      Guest Ledger Control

Cancellation Fee     Cancellation        DR      Guest Ledger Control
  └─ GL Counter                         CR      Cancellation Revenue 4060

Early Departure Fee  Early Departure     DR      Guest Ledger Control
  └─ GL Counter                         CR      Early Departure Revenue 4070
```

### 11.2 The Golden Rule for Correct Revenue Posting

```
EVERY POSTING must:

1. Have a valid ChargeCodeId       → determines which GL account receives the credit
2. Have a valid PostingCategoryId  → determines which report bucket it appears in
3. Have a valid TaxGroupId         → determines how much tax is added
4. Have DRCR = 'D' (charge to guest) or 'C' (credit to guest)
5. Have ChargeDate = hotel current date (or authorized backdate)
6. If foreign currency: ConvertionRate > 0

If ANY of these are wrong:
  - Revenue goes to the wrong GL account
  - Tax is over or under charged
  - The Guest Ledger and General Ledger will NOT reconcile
```

---

## SECTION 12 — Reconciliation: How to Confirm Guest Ledger Matches GL

At end of day, the Guest Ledger total must equal the GL Guest Ledger Control account.

```
RECONCILIATION CHECK:

Step 1: Get Guest Ledger total
  = SUM(FolioChargers.ChargeAmount WHERE DRCR='D' AND IsVoided=0 AND IsSettled=0)
  - SUM(FolioChargers.ChargeAmount WHERE DRCR='C' AND IsVoided=0 AND IsSettled=0)
  Result = Total open guest balances

Step 2: Get GL Control Account balance
  = DR balance of GL Account 1100 (Guest Ledger Control)
  after GL_POSTING_COMMON_SP has run

Step 3: Compare
  If Step 1 = Step 2 → RECONCILED ✓
  If Step 1 ≠ Step 2 → INVESTIGATE

Common causes of mismatch:
  - A posting with wrong ChargeCodeId → went to wrong GL account
  - A void in the Guest Ledger not reflected in GL (timing issue)
  - A room transfer not picked up by GL SP (TransferRefFolioDetailID not handled in SP)
  - Currency conversion rate error (Amount ≠ AmountFC × ConvertionRate)
  - A posting after GL SP ran but before next night audit (day-boundary issue)
```
