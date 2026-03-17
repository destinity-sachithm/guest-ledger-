# Transaction Type Diagrams
## Mermaid Flow Diagrams for Every Revenue Type

---

## 1. Room Revenue (Auto-Posted at Night Audit)

```mermaid
sequenceDiagram
    participant NA as Night Auditor
    participant CTRL as DayEndProcessController
    participant SVC as DayEndService
    participant ENTRY as DayEndEntry
    participant DB as SQL Server

    NA->>CTRL: Click "Complete Day End"
    CTRL->>CTRL: CheckDayEndValidations() — all pass
    CTRL->>SVC: CompleteDayEnd(hotelDate)
    SVC->>ENTRY: CompleteDayEnd(hotelDate)
    ENTRY->>DB: EXEC DayEnd_CompleteDayEnd @HotelDate, @UserId, @PropertyId

    Note over DB: For each in-house reservation on this date:
    DB->>DB: Read room rate from DayEndRoomRateVerify
    DB->>DB: INSERT into FolioChargers (ChargeAmount, DRCR='D', ChargeCode=RoomRateCode)
    DB->>DB: Update reservation status if needed

    DB-->>ENTRY: Return result
    ENTRY-->>CTRL: OK
    CTRL->>SVC: StepCompletionInsert(1, true, "Front Office Completed.")
```

---

## 2. Extra Posting (F&B / Laundry / Misc — Manual or POS)

```mermaid
sequenceDiagram
    participant STAFF as Staff / POS System
    participant CTRL as PostingController
    participant SVC as PostingService
    participant ENTRY as PostingEntry
    participant DB as SQL Server

    STAFF->>CTRL: POST /SaveInHouse (Posting object)
    Note over CTRL: Posting object contains:\nRoomDetails, Amount, AmountFC,\nConvertionRate, ChargeCodeId,\nTaxGroupId, DRCR, BillPaymentDetails,\nTaxBreakup, ChargeDate

    CTRL->>SVC: SaveInHousePosting(posting)
    SVC->>ENTRY: SaveInHousePosting(posting)

    ENTRY->>ENTRY: ConvertUtilies.ObjectToJson(posting)
    ENTRY->>DB: EXEC Posting_InHouse_T_Save\n@postingData (JSON), @UserId, @PropertyId

    Note over DB: Inside SP:
    DB->>DB: INSERT ExtraPostings (header)
    DB->>DB: INSERT ExtraPostingDetails (line items)
    DB->>DB: INSERT FolioChargers (links charge to folio)
    DB->>DB: Calculate and insert tax breakdown

    DB-->>CTRL: Return List<RoomInvoiceView>
    CTRL-->>STAFF: JSON result with posted amounts
```

---

## 3. Advance Payment

```mermaid
flowchart TD
    A([Advance Payment Request]) --> B[AdvancedPaymentController]
    B --> C[AdvancePaymentService]
    C --> D[(AdvanceRequestHeaders\nAdvanceRequestDetails)]

    D --> E{Payment Collected?}
    E -->|Yes - Cash| F[DR Cash Account\nCR Advance Deposits Liability]
    E -->|Yes - Card| G[DR Card Receivable\nCR Advance Deposits Liability]

    F --> H[(AdvancePaymentLinks table\nLinks advance to reservation)]
    G --> H

    H --> I([At Checkout])
    I --> J[Apply advance against folio balance]
    J --> K[DR Advance Deposits Liability\nCR Guest Ledger Control]

    K --> L{Remaining Balance?}
    L -->|Guest owes more| M[Collect remaining by cash/card]
    L -->|Hotel owes guest| N[Issue Refund]
    L -->|Zero balance| O([Checkout Complete])
    M --> O
    N --> O
```

---

## 4. Settlement at Checkout

```mermaid
sequenceDiagram
    participant CASHIER as Cashier
    participant CTRL as FolioManagementController
    participant SVC as FolioService
    participant ENTRY as FolioEntry
    participant DB as SQL Server

    CASHIER->>CTRL: Request bill preview
    CTRL->>DB: EXEC CalculateFolioChargersToBill\n@FolioNo, @ReservationHeaderId, @PropertyId
    DB-->>CASHIER: Total balance due

    CASHIER->>CTRL: POST Save Bill (FolioBillPaymentView with payment type + amount)
    CTRL->>SVC: SaveBill(bill)
    SVC->>SVC: ConvertUtilies.ObjectToJson(bill)
    SVC->>ENTRY: SaveBill(billJson)
    ENTRY->>DB: EXEC Save_Folio @UserId, @PropertyId, @FolioData (JSON)

    Note over DB: Inside Save_Folio SP:
    DB->>DB: Validate folio balance matches payment
    DB->>DB: INSERT SettledFolios record
    DB->>DB: INSERT ExtraPostingSettlements (if extra postings being settled)
    DB->>DB: Mark FolioHeader as settled
    DB->>DB: Update reservation status to Checked-Out

    DB-->>CASHIER: Settled folio confirmation + invoice number
```

---

## 5. Discount

```mermaid
flowchart LR
    A([Cashier Applies Discount]) --> B{Discount Type}

    B -->|Line item discount| C[FolioManagementController\nSaveDiscount]
    B -->|Total folio discount| D[FolioManagementController\nFolioDiscount]

    C --> E[FolioService.SaveDiscount\nList of Discount objects → JSON]
    E --> F[(SP: FolioChargers_T_Save_Discount\nUpdates discount % and amount\non FolioChargers record)]

    D --> G[FolioService.FolioDiscount\nFolioDiscount object → JSON]
    G --> H[(SP: FolioDiscount_T_Update\nApplies total discount\nto FolioHeader)]

    F --> I{Remove Discount?}
    H --> I
    I -->|Yes| J[(SP: FolioChargers_T_Cancel_Discount\nClears discount from record)]
    I -->|No| K([Discount active on folio])

    K --> L[GL Impact at Night Audit:\nDR Discount Expense\nCR Guest Ledger Control]
```

---

## 6. Rebate

```mermaid
sequenceDiagram
    participant MANAGER as Manager
    participant CTRL as PostingController
    participant SVC as PostingService
    participant DB as SQL Server

    Note over MANAGER: Rebate = credit to guest\n(reverses or reduces a charge)

    MANAGER->>CTRL: POST /RebatePosting\n(Posting with DRCR='C')
    CTRL->>SVC: SaveInHousePosting(posting)
    Note over SVC: Same flow as extra posting\nbut DRCR flag = 'C' (Credit)
    SVC->>DB: EXEC Posting_InHouse_T_Save @postingData

    DB->>DB: INSERT FolioChargers (DRCR='C', negative amount)
    DB-->>CTRL: RoomInvoiceView result

    Note over DB: OR for Direct Rebate on specific folio line:
    MANAGER->>CTRL: DirectRebate(foliodetailId)
    CTRL->>DB: EXEC DirectRebate @foliodetailId, @UserId, @PropertyId
    DB->>DB: Create reversal record for specific FolioDetail
```

---

## 7. Tax Removal

```mermaid
flowchart TD
    A([Exempt Guest - Tax Removal Request]) --> B[FolioManagementController\nApplyTaxRemoval]
    B --> C[FolioService.ApplyTaxRemoval\nList of TaxRemovalPolicies → JSON]
    C --> D[(SP: Save_TaxRemoval\n@JsonTaxTypes, @UserId, @PropertyId)]

    D --> E{Tax records updated}
    E --> F[FolioChargers records:\nTax amount flagged as removed]
    E --> G[TaxRemovalPolicies applied\nto relevant charge lines]

    F --> H[GL Impact at Night Audit:]
    H --> I[DR Tax Liability Account\nCR Guest Ledger Control\n= Tax no longer owed to tax authority]
```

---

## 8. Room-to-Room Transfer

```mermaid
flowchart TD
    A([Transfer Request:\nMove charges from Room A to Room B]) --> B{Transfer Type}

    B -->|Full folio transfer| C[FolioService.RoomToRoomTransfer\nList of reservations → JSON]
    C --> D[(SP: Folio_T_RoomToRoomTransfer\n@ReservationHeaderIds JSON\n@TransferToRoomId\n@FolioNo)]

    B -->|Specific line items| E[FolioService.LineItemRoomToRoomTransferSave\nFolioDetailIds → JSON]
    E --> F[(SP: Folio_T_LineItemRoomToRoomTransfer\n@FolioDetailIdsJson\n@TransferToRoomId)]

    D --> G[Source FolioChargers:\nTransferRefFolioDetailID set\nOriginal records kept for audit]
    F --> G

    G --> H[Target FolioChargers:\nNew records created\nLinked back to source via TransferRefFolioDetailID]

    H --> I{Need to undo transfer?}
    I -->|Yes| J[FolioService.RemoveTransferedFolios\nSP: Folio_T_RemovePostingInRecords]
    I -->|No| K([Transfer complete\nBalance now on Room B folio])

    K --> L[No GL impact — same revenue\nJust moves which folio carries the balance]
```

---

## 9. Void Posting

```mermaid
flowchart TD
    A([Staff requests void]) --> B{Void Type}

    B -->|Void by Document No| C[PostingService.VoidInHousePosting\nPOSParameter with DocumentNumber]
    C --> D[(SP: ExtraPosting_T_Void_ByDocumentNo\n@DocumentNumber, @UserId, @PropertyId)]

    B -->|Void by ExtraPosting ID| E[PostingService.ExtraPostingVoid\nextraPostingId]
    E --> F[(SP: ExtraPostings_T_Void\n@ExtraPostingId, @UserId, @PropertyId)]

    B -->|Void settled folio| G[FolioService.VoidSettledFolios\nReservationHeaderId + FolioNo]
    G --> H[(SP: VoidSettledFolios_T_Update\n@RoomNo, @ReservationHeaderId, @FolioNo, @UserId)]

    D --> I[ExtraPostings.Status = 'VOID'\nReversal entries created]
    F --> I
    H --> I

    I --> J[GL Impact at Night Audit:\nReversal entries cancel the original GL posting]
```

---

## 10. Full Night Audit Flow (All Types Combined)

```mermaid
flowchart TD
    subgraph DAY["During the Day"]
        EP[Extra Postings\nF&B, Laundry, Misc]
        DI[Discounts]
        RE[Rebates]
        TX[Tax Removals]
        TR[Room Transfers]
        AD[Advance Payments]
        ST[Settlements]
        VO[Voids]
    end

    subgraph FOLIO["Guest Folio (FolioChargers table)"]
        FC[All charges accumulate here\nDR entries = what guest owes\nCR entries = discounts / rebates / payments]
    end

    subgraph NIGHT["Night Audit (Midnight)"]
        RC[Step 1: Room Charges Posted\nDayEnd_CompleteDayEnd]
        PK[Step 2: POS Kitchen Sync\nPOS_spInsertKitchenIssues]
        PD[Step 3: POS Date Roll\nPOS_spUpdateDayend]
        HD[Step 4: Hotel Date +1\nDayEnd_UpdateHotelDate]
        GL[Step 6: GL Posting\nGL_POSTING_COMMON_SP]
    end

    subgraph GL_ACCOUNTS["General Ledger Accounts"]
        RR[Room Revenue]
        FB[F&B Revenue]
        TA[Tax Liability]
        CA[Cash/Card]
        CL[City Ledger]
        AL[Advance Liability]
        DE[Discount Expense]
    end

    EP --> FC
    DI --> FC
    RE --> FC
    TX --> FC
    TR --> FC
    AD --> FC
    ST --> FC
    VO --> FC

    FC --> RC
    RC --> PK --> PD --> HD --> GL

    GL --> RR
    GL --> FB
    GL --> TA
    GL --> CA
    GL --> CL
    GL --> AL
    GL --> DE
```
