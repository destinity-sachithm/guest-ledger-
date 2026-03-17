# Database Tables Map
## Which Tables Store Each Revenue Type

---

## Core Folio Tables

```
ReservationHeaders
│   ReservationHeaderId (PK)
│   ReservationNo
│   GuestId → GuestProfiles
│   RoomId  → Room
│   ArrivalDate, DepartureDate
│   RateCodeHeaderId → (room rate)
│   StatusId → ReservationStatus
│
├── FolioHeader
│   │   FolioHeaderId (PK)
│   │   FolioNo
│   │   ReservationHeaderId → ReservationHeaders
│   │   GuestName, CompanyName, FolioAddress
│   │   IsSettled (bool)
│   │
│   └── FolioChargers  ← ALL CHARGE LINES LIVE HERE
│           FolioDetailId (PK)
│           FolioNo
│           ReservationHeaderId
│           ChargeAmount
│           DRCR  ('D' = Debit/charge, 'C' = Credit/rebate)
│           ChargeCode → ChargeCode table
│           ChargeDate
│           PostingCategoryId → PostingCategory
│           TaxGroupId → TaxGroups
│           AmountFC (foreign currency amount)
│           ConvertionRate
│           DiscountAmount, DiscountPercentage
│           IsTaxRemoved (bool)
│           TransferRefFolioDetailID (set when transferred from another room)
│           IsVoided (bool)
│           Remarks
│
└── SettledFolios  ← CREATED WHEN FOLIO IS PAID AND CLOSED
        SettledFolioId (PK)
        FolioNo
        ReservationHeaderId
        TotalAmount
        SettlementDate
        InvoiceNo
        PropertyId
```

---

## Extra Postings Tables (F&B, Laundry, Misc)

```
ExtraPostings  ← HEADER record per posting transaction
│   ExtraPostingId (PK)
│   DocumentNo  (unique reference number like EP-2024-001)
│   PostingCategoryId → PostingCategory
│   ChargeCodeId → ChargeCode
│   Amount (local currency)
│   AmountFC (foreign currency)
│   ConvertionRate
│   Status  ('ACTIVE', 'VOID', 'SETTLED')
│   PropertyId
│   UserId (who posted it)
│   PostedDate
│   IsRestaurantBill (bool)
│   RestaurantOrderNo (from POS)
│
└── ExtraPostingDetails  ← LINE ITEMS per posting
│       ExtraPostingDetailId (PK)
│       ExtraPostingId → ExtraPostings
│       ItemCode
│       ItemDescription
│       Quantity
│       UnitPrice
│       Amount
│       TaxAmount
│       TaxGroupId
│
└── ExtraPostingSettlements  ← PAYMENT RECORDS when extra posting settled
        SettlementId (PK)
        ExtraPostingId → ExtraPostings
        PaymentTypeId → PaymentMode
        Amount
        SettlementDate
        IsReversal (bool) ← set to 1 when voided
```

---

## Advance Payment Tables

```
AdvanceRequestHeaders  ← HEADER per advance payment request
│   AdvanceRequestHeaderId (PK)
│   ReservationNo → ReservationHeaders
│   GuestId → GuestProfiles
│   RequestedAmount
│   ApprovedAmount
│   Status
│   RequestDate
│   PropertyId
│
└── AdvanceRequestDetails  ← DETAIL records (partial payments etc.)
│       AdvanceRequestDetailId (PK)
│       AdvanceRequestHeaderId → AdvanceRequestHeaders
│       Amount
│       PaymentModeId → PaymentMode
│       CollectedDate
│
└── AdvancePaymentLinks  ← LINKS advance to reservation folio
        LinkId (PK)
        AdvanceRequestHeaderId
        ReservationHeaderId
        FolioNo
        AppliedAmount
        AppliedDate
```

---

## Day-End Control Tables

```
DayEndStepCompletion  ← TRACKS progress of night audit
    StepCompletionId (PK)
    Step (int: 0-8)
    IsCompleted (bool)
    Narration (description of what happened)
    HotelDate (date being closed)
    UserId (who ran the audit)
    PropertyId
    CreatedOn (timestamp)

DayEndRoomRateVerify  ← VERIFIED ROOM RATES before audit
    VerifyId (PK)
    ReservationHeaderId
    RoomId
    RoomRate (verified amount)
    IsVerified (bool)
    VerifiedBy UserId
    HotelDate
    PropertyId

DayEndFrontOfficeCheck  ← PENDING ARRIVAL RECORDS (blocks audit if any exist)
    CheckId (PK)
    ReservationNo
    GuestName
    ArrivalDate
    IsPseudoRoom (bool)
    PropertyId

DayEndPseudoRoomCheck  ← PSEUDO ROOM VALIDATION records
    CheckId (PK)
    RoomId
    RoomNo
    PostingCategory
    PropertyId
```

---

## Tax Tables

```
TaxGroups  ← DEFINES a tax group (e.g., "Standard VAT 15%")
│   TaxGroupId (PK)
│   TaxGroupName
│   PropertyId
│
└── TaxGroupDetails  ← TAX COMPONENTS within a group
        TaxGroupDetailId (PK)
        TaxGroupId → TaxGroups
        TaxTypeId → TaxType
        Rate (percentage)
        IsCompound (bool)
        Sequence (calculation order)

TaxType  ← MASTER LIST of tax types (VAT, Service Charge, etc.)
    TaxTypeId (PK)
    TaxTypeName
    TaxCode
```

---

## Currency Tables

```
Currency  ← MASTER LIST of currencies
    CurrencyId (PK)
    CurrencyCode  (USD, EUR, GBP, etc.)
    CurrencyName
    IsBaseCurrency (bool)

CurrencyConversion  ← EXCHANGE RATES (historical)
    ConversionId (PK)
    CurrencyId
    ConversionRate
    EffectiveDate
    PropertyId
```

---

## Charge Code & Posting Category Tables

```
ChargeCode  ← CHART OF ACCOUNTS for front office
    ChargeCodeId (PK)
    ChargeCodeName  (e.g., "Room Revenue", "F&B Revenue", "Laundry")
    GLAccountCode   (maps to GL account in accounting system)
    PostingCategoryId → PostingCategory
    PropertyId

PostingCategory  ← GROUPING of charge types
    PostingCategoryId (PK)
    PostingCategoryName  (e.g., "Room", "Food & Beverage", "Laundry", "Miscellaneous")
    PropertyId

PostingType  ← SUB-TYPES within a category
    PostingTypeId (PK)
    PostingTypeName
    PostingCategoryId → PostingCategory
    DefaultRate
    CurrencyId
```

---

## Room Transfer Tracking

```
FolioChargers.TransferRefFolioDetailID
    ← When a charge is transferred, the new record in the target folio
      has this field set to the FolioDetailId of the original record.
      This creates a traceable link:
      Target record → Source record

      To find all transferred records for a reservation:
      SP: FolioChargers_T_Select_By_TransferedFolioId
```

---

## Data Flow Summary Table

| What Happened | Written To | Stored Procedure |
|--------------|------------|-----------------|
| Room charge posted | `FolioChargers` | `DayEnd_CompleteDayEnd` |
| F&B/Laundry charge | `ExtraPostings` + `ExtraPostingDetails` + `FolioChargers` | `Posting_InHouse_T_Save` |
| Discount applied | `FolioChargers` (discount fields updated) | `FolioChargers_T_Save_Discount` |
| Rebate posted | `FolioChargers` (DRCR='C') | `Posting_InHouse_T_Save` |
| Tax removed | `FolioChargers` (IsTaxRemoved=true) | `Save_TaxRemoval` |
| Room transfer | `FolioChargers` (TransferRefFolioDetailID set) | `Folio_T_RoomToRoomTransfer` |
| Folio settled | `SettledFolios` | `Save_Folio` |
| Extra posting voided | `ExtraPostings.Status='VOID'` | `ExtraPostings_T_Void` |
| Advance collected | `AdvanceRequestHeaders` + `AdvanceRequestDetails` | Advance SPs |
| Advance applied | `AdvancePaymentLinks` + `FolioChargers` | Advance Apply SPs |
| Night audit run | `DayEndStepCompletion` | `DayEnd_DayEndDayEndStepCompletion_Insert` |
| GL entries created | GL tables (accounting system) | `GL_POSTING_COMMON_SP` |
