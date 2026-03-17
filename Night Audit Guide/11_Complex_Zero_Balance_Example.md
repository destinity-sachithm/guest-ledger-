# The Zero Balance Principle
## How World-Class PMS Systems Guarantee Every Folio Closes at Exactly 0.00

---

## The Scenario

```
Guest    : Mr. Arjun Mendis
Company  : Ceylon Tech Pvt Ltd  (pays for room only — company billing)
Room     : 305 (Deluxe Room)
Booked   : 2 nights  (15 Oct → 17 Oct)
Rate     : LKR 18,000 per night

What happens during the stay:
  ✓ Advance paid at reservation       LKR 10,000
  ✓ Extra advance paid at check-in    LKR  5,000
  ✓ Restaurant dinner posted           LKR  4,500  ← but posted to WRONG ROOM (306)
  ✓ Spa treatment                      LKR  8,000
  ✓ Mini bar                           LKR  1,200
  ✓ Dinner corrected — transferred back to Room 305
  ✓ Folio SPLIT — Room on Folio 1 (Company pays), Extras on Folio 2 (Guest pays)
  ✓ Company settles Folio 1 via City Ledger
  ✓ Guest settles Folio 2 via Cash
  ✓ Final balance on BOTH folios = 0.00
```

---

## STEP 1 — Reservation Created + Advance Received

**Date: 10 Oct 2024 (5 days before arrival)**

```
Action: Reservation agent creates booking, collects LKR 10,000 deposit online.

SP called: Advance_Payment_T_Save
```

### What Gets Written to Database

```
ReservationHeaders:
  ReservationHeaderId : 4201
  ReservationNo       : RES-4201
  GuestId             : 8801  (Mr. Arjun Mendis)
  RoomId              : 305
  ArrivalDate         : 2024-10-15
  DepartureDate       : 2024-10-17
  RateCodeHeaderId    : 12  (Deluxe Rate LKR 18,000)
  StatusId            : RESERVED

ExtraPostings (Advance):
  ExtraPostingId  : 7001
  DocumentNo      : ADV-2024-701
  DRCR            : 'C'
  Amount          : 10,000.00
  ChargeCodeId    : 55  (Advance Deposit)
  Status          : ADVANCE
  PostedDate      : 2024-10-10
```

### Guest Ledger at This Point

```
FOLIO — Room 305 — Mr. Arjun Mendis
RES-4201    Status: RESERVED    (Not checked in yet)
──────────────────────────────────────────────────────────────────
Date     Ref          Description                DR          CR
──────────────────────────────────────────────────────────────────
10 Oct   ADV-2024-701 Advance Deposit                    10,000.00
──────────────────────────────────────────────────────────────────
                      BALANCE:                    0.00   (10,000.00)
                      ← Negative = HOTEL OWES GUEST (liability)
                      ← Will be consumed when room charges post
```

### GL Journal at This Point

```
DR  1001  Cash / Bank Account          10,000.00
    CR  2200  Advance Deposits Liability     10,000.00

This is NOT revenue yet. It is a LIABILITY.
Revenue is only recognized when the room night is consumed.
```

---

## STEP 2 — Guest Checks In + Second Advance Collected

**Date: 15 Oct 2024**

```
Action: Guest arrives. Front desk checks him in.
        Cashier collects additional LKR 5,000 advance at the desk.

SPs called:
  CheckIn_T_Save          (status → IN-HOUSE, FolioHeader created)
  Advance_Payment_T_Save  (second advance)
```

### What Gets Written to Database

```
ReservationHeaders:
  StatusId : IN-HOUSE  (updated from RESERVED)

FolioHeader:
  FolioHeaderId : 5501
  FolioNo       : 1
  ReservationHeaderId : 4201
  GuestName     : Mr. Arjun Mendis
  IsSettled     : false

ExtraPostings (Second Advance):
  ExtraPostingId  : 7002
  DocumentNo      : ADV-2024-702
  DRCR            : 'C'
  Amount          : 5,000.00
  ChargeCodeId    : 55  (Advance Deposit)
  Status          : ADVANCE
  PostedDate      : 2024-10-15

FolioChargers — both advances now show on the folio:
  FolioDetailId : 9001  (Advance 1 — 10,000 CR)
  FolioDetailId : 9002  (Advance 2 —  5,000 CR)
```

### Guest Ledger After Check-In + Second Advance

```
FOLIO 1 — Room 305 — Mr. Arjun Mendis
RES-4201    Status: IN-HOUSE
──────────────────────────────────────────────────────────────────
Date     Ref          Description                DR          CR
──────────────────────────────────────────────────────────────────
10 Oct   ADV-2024-701 Advance Deposit (booking)           10,000.00
15 Oct   ADV-2024-702 Advance Deposit (check-in)           5,000.00
──────────────────────────────────────────────────────────────────
                      BALANCE:                    0.00   (15,000.00)
```

### GL Journal Update

```
DR  1001  Cash / Bank Account           5,000.00  (second advance)
    CR  2200  Advance Deposits Liability      5,000.00

Advance Deposits Liability now total: 15,000.00
```

---

## STEP 3 — Night 1 Room Charge (Night Audit — 15 Oct)

**Date: 15 Oct 2024 — Midnight**

```
Action: Night audit runs.
        DayEnd_CompleteDayEnd posts room charge for every in-house room.
        Room 305 gets LKR 18,000 room charge.

SP called: DayEnd_CompleteDayEnd
```

### What Gets Written to Database

```
FolioChargers:
  FolioDetailId   : 9003
  FolioNo         : 1
  ReservationHeaderId : 4201
  ChargeAmount    : 18,000.00
  DRCR            : 'D'
  ChargeCodeId    : 10  (Room Revenue — Deluxe)
  ChargeDate      : 2024-10-15
  TaxGroupId      : 2   (Room Tax 10%)

FolioChargers (Tax):
  FolioDetailId   : 9004
  ChargeAmount    : 1,800.00   (10% of 18,000)
  DRCR            : 'D'
  ChargeCodeId    : 99  (Room Tax)
  ChargeDate      : 2024-10-15
```

### Guest Ledger After Night 1

```
FOLIO 1 — Room 305 — Mr. Arjun Mendis
──────────────────────────────────────────────────────────────────
Date     Ref          Description                DR          CR
──────────────────────────────────────────────────────────────────
10 Oct   ADV-2024-701 Advance Deposit (booking)           10,000.00
15 Oct   ADV-2024-702 Advance Deposit (check-in)           5,000.00
15 Oct   RC-305-001   Room Charge - Deluxe       18,000.00
15 Oct   RC-305-001   Room Tax (10%)              1,800.00
──────────────────────────────────────────────────────────────────
                      BALANCE:                  19,800.00  15,000.00
                      BALANCE DUE:               4,800.00
```

### GL Journal — Night 1

```
DR  1100  Guest Ledger Control         18,000.00
    CR  4010  Room Revenue                  18,000.00

DR  1100  Guest Ledger Control          1,800.00
    CR  2100  Tax Liability                  1,800.00

DR  2200  Advance Deposits Liability   15,000.00   ← advance consumed
    CR  1100  Guest Ledger Control          15,000.00   ← applied to folio
```

---

## STEP 4 — Extra Posting: Dinner Posted to WRONG ROOM (306)

**Date: 15 Oct 2024 — 20:30**

```
Action: Waiter at restaurant posts Mr. Mendis's dinner to room.
        MISTAKE: Waiter selects Room 306 instead of Room 305.
        LKR 4,500 + 15% VAT = LKR 5,175 total

SP called: Posting_InHouse_T_Save
           (with Room 306's ReservationHeaderId — WRONG)
```

### What Gets Written to Database

```
ExtraPostings:
  ExtraPostingId  : 7003
  DocumentNo      : EP-2024-881
  ReservationHeaderId : 4202  ← ROOM 306 — WRONG!
  ChargeCodeId    : 20  (F&B Revenue)
  Amount          : 5,175.00
  Status          : ACTIVE

FolioChargers:
  FolioDetailId   : 9010
  ReservationHeaderId : 4202  ← posted to Room 306 folio
  FolioNo         : 1  (Room 306's folio)
  ChargeAmount    : 5,175.00
  DRCR            : 'D'
```

### Guest Ledger — Wrong State

```
ROOM 305 — Mr. Arjun Mendis       ROOM 306 — Ms. Other Guest
BALANCE DUE:  4,800.00            BALANCE DUE:  +5,175.00  ← WRONG! Dinner here
                                  (dinner charge on wrong room)
```

---

## STEP 5 — Spa Treatment + Mini Bar (Correctly on Room 305)

**Date: 16 Oct 2024**

```
Spa:     LKR 8,000 + 15% VAT = LKR 9,200  → posted correctly to Room 305
Minibar: LKR 1,200 (tax inclusive)          → posted correctly to Room 305

SP called: Posting_InHouse_T_Save (both correctly to RES-4201)
```

### FolioChargers Records Created

```
FolioDetailId : 9011  EP-2024-901  Spa Treatment  9,200.00 DR  Folio 1  Room 305
FolioDetailId : 9012  EP-2024-902  Minibar        1,200.00 DR  Folio 1  Room 305
```

### Guest Ledger After Spa + Minibar

```
FOLIO 1 — Room 305 — Mr. Arjun Mendis
──────────────────────────────────────────────────────────────────
Date     Ref          Description                DR          CR
──────────────────────────────────────────────────────────────────
10 Oct   ADV-2024-701 Advance Deposit (booking)           10,000.00
15 Oct   ADV-2024-702 Advance Deposit (check-in)           5,000.00
15 Oct   RC-305-001   Room Charge Night 1        18,000.00
15 Oct   RC-305-001   Room Tax Night 1            1,800.00
16 Oct   EP-2024-901  Spa Treatment               9,200.00
16 Oct   EP-2024-902  Minibar                     1,200.00
──────────────────────────────────────────────────────────────────
         DINNER MISSING HERE — it's on Room 306 by mistake
──────────────────────────────────────────────────────────────────
                      BALANCE DUE:               15,200.00
```

---

## STEP 6 — Dinner Transferred Back from Room 306 to Room 305

**Date: 16 Oct 2024 — Manager corrects the error**

```
Action: Front desk manager discovers the dinner was posted to Room 306.
        Performs a LINE ITEM TRANSFER of EP-2024-881 from Room 306 → Room 305.

SP called: Folio_T_LineItemRoomToRoomTransfer
  @FolioDetailIdsJson = [9010]        ← the wrong dinner record
  @TransferToRoomId   = 305
  @UserId = manager's ID
```

### What the SP Does Inside the Database

```
STEP A — Read original record:
  FolioChargers FolioDetailId=9010:
    ReservationHeaderId = 4202 (Room 306)
    ChargeAmount = 5,175.00 DR

STEP B — Create NEW record on Room 305:
  FolioChargers FolioDetailId=9015:   ← NEW record
    ReservationHeaderId = 4201        ← NOW on Room 305 ✓
    FolioNo = 1
    ChargeAmount = 5,175.00 DR
    TransferRefFolioDetailID = 9010   ← points back to original

STEP C — Flag original record:
  FolioChargers FolioDetailId=9010:
    IsTransferred = true
    TransferRefFolioDetailID = 9015   ← points to new record

NO MONEY CREATED OR DESTROYED.
Room 306 loses the charge. Room 305 gains it.
Database keeps BOTH records for full audit trail.
```

### Guest Ledger After Transfer

```
ROOM 306 — Ms. Other Guest            ROOM 305 — Mr. Arjun Mendis
──────────────────────────────        ──────────────────────────────
EP-881  Dinner  5,175 DR              (dinner now shown below)
EP-881  [XFER→305] (5,175) CR  ←→    EP-881  Dinner [FROM 306]  5,175 DR
────────────────────────────          ──────────────────────────────
Net: 0 on this charge ✓               Correctly on Room 305 ✓
```

---

## STEP 7 — Night 2 Room Charge (Night Audit — 16 Oct)

**Date: 16 Oct 2024 — Midnight**

```
SP called: DayEnd_CompleteDayEnd
Room 305 — Night 2 room charge posted.
```

```
FolioChargers:
  FolioDetailId : 9016  Room Charge Night 2  18,000.00 DR
  FolioDetailId : 9017  Room Tax Night 2      1,800.00 DR
```

### Guest Ledger After Night 2

```
FOLIO 1 — Room 305 — Mr. Arjun Mendis
──────────────────────────────────────────────────────────────────
Date     Ref          Description                DR          CR
──────────────────────────────────────────────────────────────────
10 Oct   ADV-2024-701 Advance Deposit (booking)           10,000.00
15 Oct   ADV-2024-702 Advance Deposit (check-in)           5,000.00
15 Oct   RC-305-001   Room Charge Night 1        18,000.00
15 Oct   RC-305-001   Room Tax Night 1            1,800.00
16 Oct   EP-2024-881  Dinner [xfer from 306]      5,175.00
16 Oct   EP-2024-901  Spa Treatment               9,200.00
16 Oct   EP-2024-902  Minibar                     1,200.00
16 Oct   RC-305-002   Room Charge Night 2        18,000.00
16 Oct   RC-305-002   Room Tax Night 2            1,800.00
──────────────────────────────────────────────────────────────────
         TOTALS:                                 55,175.00  15,000.00
         BALANCE DUE:                            40,175.00
```

---

## STEP 8 — Folio Split (Company Pays Room, Guest Pays Extras)

**Date: 17 Oct 2024 — Checkout Day**

```
Action: Mr. Mendis says company (Ceylon Tech) will pay room charges only.
        He will personally pay all extras.

Cashier splits the folio into 2:
  FOLIO 1 → Room charges only   (Company — City Ledger)
  FOLIO 2 → All extras          (Guest — Cash)

SP called: FolioSplit_T_Update
  @ReservationHeaderId = 4201
  @SplitFolioChargeWise = JSON:
    [
      { "FolioNo": 1, "PostingCategoryId": 1 },  ← Room category → Folio 1
      { "FolioNo": 2, "PostingCategoryId": 2 },  ← F&B → Folio 2
      { "FolioNo": 2, "PostingCategoryId": 3 },  ← Spa → Folio 2
      { "FolioNo": 2, "PostingCategoryId": 4 }   ← Minibar → Folio 2
    ]
```

### What the SP Does

```
Creates new FolioHeader:
  FolioHeaderId : 5502
  FolioNo       : 2
  ReservationHeaderId : 4201
  GuestName     : Mr. Arjun Mendis
  IsSettled     : false

Updates FolioChargers:
  FolioDetailId 9003  Room Night 1      → stays on FolioNo 1
  FolioDetailId 9004  Room Tax Night 1  → stays on FolioNo 1
  FolioDetailId 9016  Room Night 2      → stays on FolioNo 1
  FolioDetailId 9017  Room Tax Night 2  → stays on FolioNo 1
  FolioDetailId 9015  Dinner            → moves to FolioNo 2
  FolioDetailId 9011  Spa               → moves to FolioNo 2
  FolioDetailId 9012  Minibar           → moves to FolioNo 2

Advances: System places CR credits on the folio where they apply.
  ADV-2024-701 (10,000) → FolioNo 2  (applied against extras)
  ADV-2024-702  (5,000) → FolioNo 2  (applied against extras)
  (advances were personal — not company's to benefit from)
```

### Guest Ledger After Split — Two Folios

```
════════════════════════════════════════════════════════════════
FOLIO 1 — Room 305 — Mr. Arjun Mendis   [COMPANY BILLING]
RES-4201    Company: Ceylon Tech Pvt Ltd
────────────────────────────────────────────────────────────────
Date     Ref          Description                DR          CR
────────────────────────────────────────────────────────────────
15 Oct   RC-305-001   Room Charge Night 1        18,000.00
15 Oct   RC-305-001   Room Tax Night 1            1,800.00
16 Oct   RC-305-002   Room Charge Night 2        18,000.00
16 Oct   RC-305-002   Room Tax Night 2            1,800.00
────────────────────────────────────────────────────────────────
                      BALANCE DUE:               39,600.00
                      PAYMENT: City Ledger (Ceylon Tech)
════════════════════════════════════════════════════════════════

════════════════════════════════════════════════════════════════
FOLIO 2 — Room 305 — Mr. Arjun Mendis   [GUEST PERSONAL]
RES-4201
────────────────────────────────────────────────────────────────
Date     Ref          Description                DR          CR
────────────────────────────────────────────────────────────────
10 Oct   ADV-2024-701 Advance Deposit (booking)           10,000.00
15 Oct   ADV-2024-702 Advance Deposit (check-in)           5,000.00
16 Oct   EP-2024-881  Dinner                    5,175.00
16 Oct   EP-2024-901  Spa Treatment             9,200.00
16 Oct   EP-2024-902  Minibar                   1,200.00
────────────────────────────────────────────────────────────────
                      TOTALS:                  15,575.00  15,000.00
                      BALANCE DUE:                575.00
                      PAYMENT: Cash
════════════════════════════════════════════════════════════════
```

---

## STEP 9 — Folio 1 Settled: Company via City Ledger

**Date: 17 Oct 2024**

```
Action: Cashier selects payment type = City Ledger (Ceylon Tech)
        Amount: LKR 39,600.00

SP called: Save_Folio
  @FolioData JSON:
    FolioNo = 1
    ReservationHeaderId = 4201
    PaymentTypeId = 5  (City Ledger)
    CompanyId = 301    (Ceylon Tech Pvt Ltd)
    Amount = 39,600.00
```

### What the SP Does

```
SettledFolios:
  SettledFolioId : 6601
  FolioNo        : 1
  ReservationHeaderId : 4201
  TotalAmount    : 39,600.00
  PaymentTypeId  : 5  (City Ledger)
  InvoiceNo      : INV-2024-5501
  SettlementDate : 2024-10-17

FolioHeader FolioNo=1:
  IsSettled = true
```

### Folio 1 Guest Ledger After Settlement

```
FOLIO 1 — Room 305 — Mr. Arjun Mendis   [COMPANY BILLING]
────────────────────────────────────────────────────────────────
Date     Ref          Description                DR          CR
────────────────────────────────────────────────────────────────
15 Oct   RC-305-001   Room Charge Night 1        18,000.00
15 Oct   RC-305-001   Room Tax Night 1            1,800.00
16 Oct   RC-305-002   Room Charge Night 2        18,000.00
16 Oct   RC-305-002   Room Tax Night 2            1,800.00
17 Oct   INV-5501     City Ledger — Ceylon Tech            39,600.00
────────────────────────────────────────────────────────────────
                      TOTALS:                   39,600.00  39,600.00
                      BALANCE:                       0.00  ✓ ZERO
════════════════════════════════════════════════════════════════
```

### GL Journal — Folio 1 Settlement

```
DR  1200  City Ledger A/R (Ceylon Tech)   39,600.00
    CR  1100  Guest Ledger Control              39,600.00

Ceylon Tech now owes the hotel 39,600. Guest is clear.
```

---

## STEP 10 — Folio 2 Settled: Guest Pays Cash

**Date: 17 Oct 2024**

```
Action: Mr. Mendis pays LKR 575.00 cash for personal extras.
        (Total extras 15,575 minus 15,000 advances = 575 due)

SP called: Save_Folio
  @FolioData JSON:
    FolioNo = 2
    ReservationHeaderId = 4201
    PaymentTypeId = 1  (Cash)
    Amount = 575.00
```

### What the SP Does

```
SettledFolios:
  SettledFolioId : 6602
  FolioNo        : 2
  ReservationHeaderId : 4201
  TotalAmount    : 575.00
  PaymentTypeId  : 1  (Cash)
  InvoiceNo      : INV-2024-5502
  SettlementDate : 2024-10-17

ExtraPostingSettlements:
  For advances: Status updated to CONSUMED
  For extras: Each ExtraPosting linked to this settlement

FolioHeader FolioNo=2:
  IsSettled = true

ReservationHeaders RES-4201:
  StatusId = CHECKED-OUT
  ActualDepartureDate = 2024-10-17
```

### Folio 2 Guest Ledger After Settlement

```
FOLIO 2 — Room 305 — Mr. Arjun Mendis   [GUEST PERSONAL]
────────────────────────────────────────────────────────────────
Date     Ref          Description                DR          CR
────────────────────────────────────────────────────────────────
10 Oct   ADV-2024-701 Advance Deposit (booking)           10,000.00
15 Oct   ADV-2024-702 Advance Deposit (check-in)           5,000.00
16 Oct   EP-2024-881  Dinner                    5,175.00
16 Oct   EP-2024-901  Spa Treatment             9,200.00
16 Oct   EP-2024-902  Minibar                   1,200.00
17 Oct   INV-5502     Cash Payment                           575.00
────────────────────────────────────────────────────────────────
                      TOTALS:                  15,575.00  15,575.00
                      BALANCE:                      0.00  ✓ ZERO
════════════════════════════════════════════════════════════════
```

### GL Journal — Folio 2 Settlement

```
— Advances consumed —
DR  2200  Advance Deposits Liability   15,000.00
    CR  1100  Guest Ledger Control          15,000.00

— Cash collected —
DR  1001  Cash Account                    575.00
    CR  1100  Guest Ledger Control             575.00
```

---

## FINAL STATE — Complete Picture of Everything

### Both Folios — Zero Balance

```
╔══════════════════════════════════════════════════════════════════════╗
║  FINAL GUEST LEDGER — Room 305 — Mr. Arjun Mendis — RES-4201        ║
║  Check-In: 15 Oct 2024    Check-Out: 17 Oct 2024    2 Nights         ║
╠══════════════════════════════════════════════════════════════════════╣
║                                                                      ║
║  FOLIO 1 — Room Charges (Company: Ceylon Tech Pvt Ltd)               ║
║  ─────────────────────────────────────────────────────────────────   ║
║  15 Oct  Room Charge Night 1              DR   18,000.00             ║
║  15 Oct  Room Tax Night 1                 DR    1,800.00             ║
║  16 Oct  Room Charge Night 2              DR   18,000.00             ║
║  16 Oct  Room Tax Night 2                 DR    1,800.00             ║
║  17 Oct  City Ledger — Ceylon Tech        CR   39,600.00             ║
║                                           ─────────────             ║
║                              BALANCE:          0.00  ✓               ║
║  Invoice: INV-2024-5501  Paid by: City Ledger (Ceylon Tech)          ║
║                                                                      ║
║  FOLIO 2 — Personal Extras (Guest: Mr. Arjun Mendis)                ║
║  ─────────────────────────────────────────────────────────────────   ║
║  10 Oct  Advance Deposit (booking)        CR   10,000.00             ║
║  15 Oct  Advance Deposit (check-in)       CR    5,000.00             ║
║  16 Oct  Dinner (xferred from Rm 306)     DR    5,175.00             ║
║  16 Oct  Spa Treatment                    DR    9,200.00             ║
║  16 Oct  Minibar                          DR    1,200.00             ║
║  17 Oct  Cash Payment                     CR      575.00             ║
║                                           ─────────────             ║
║                              BALANCE:          0.00  ✓               ║
║  Invoice: INV-2024-5502  Paid by: Cash                               ║
╠══════════════════════════════════════════════════════════════════════╣
║  COMBINED TOTAL RECEIVED BY HOTEL:                                   ║
║    Room Revenue (2 nights × 18,000):             36,000.00           ║
║    Room Tax (2 nights × 1,800):                   3,600.00           ║
║    F&B — Dinner:                                  4,500.00           ║
║    F&B Tax (15%):                                   675.00           ║
║    Spa Treatment:                                 8,000.00           ║
║    Spa Tax (15%):                                 1,200.00           ║
║    Minibar:                                       1,200.00           ║
║                                          ─────────────────          ║
║    TOTAL REVENUE:                                55,175.00           ║
║                                                                      ║
║  HOW PAID:                                                           ║
║    Advance collected (consumed):                 15,000.00           ║
║    City Ledger (Ceylon Tech — outstanding):      39,600.00           ║
║    Cash collected at checkout:                      575.00           ║
║                                          ─────────────────          ║
║    TOTAL COLLECTED + OUTSTANDING:                55,175.00  ✓        ║
╚══════════════════════════════════════════════════════════════════════╝
```

---

## The Complete GL Picture (All Journal Entries in Sequence)

```
DATE        EVENT                          DR ACCOUNT              CR ACCOUNT             AMOUNT
──────────────────────────────────────────────────────────────────────────────────────────────────
10 Oct      Advance 1 received             1001  Cash              2200  Adv Liability     10,000
15 Oct      Advance 2 at check-in          1001  Cash              2200  Adv Liability      5,000
15 Oct      Room Charge Night 1            1100  Guest Ledger      4010  Room Revenue      18,000
15 Oct      Room Tax Night 1               1100  Guest Ledger      2100  Tax Liability      1,800
15 Oct      Advance applied to folio       2200  Adv Liability     1100  Guest Ledger      15,000
16 Oct      Dinner (F&B)                   1100  Guest Ledger      4020  F&B Revenue        4,500
16 Oct      Dinner VAT                     1100  Guest Ledger      2100  Tax Liability        675
16 Oct      Spa Revenue                    1100  Guest Ledger      4030  Spa Revenue        8,000
16 Oct      Spa Tax                        1100  Guest Ledger      2100  Tax Liability      1,200
16 Oct      Minibar                        1100  Guest Ledger      4040  Misc Revenue       1,200
16 Oct      Room Charge Night 2            1100  Guest Ledger      4010  Room Revenue      18,000
16 Oct      Room Tax Night 2               1100  Guest Ledger      2100  Tax Liability      1,800
17 Oct      City Ledger settlement         1200  City Ledger A/R   1100  Guest Ledger      39,600
17 Oct      Cash settlement                1001  Cash Account      1100  Guest Ledger         575
──────────────────────────────────────────────────────────────────────────────────────────────────
            CONTROL CHECK — Guest Ledger Control Account 1100:
            Total DR posted to 1100:                          55,175
            Total CR posted from 1100:                        55,175
            NET BALANCE ON ACCOUNT 1100:                           0  ✓ CLEARED
──────────────────────────────────────────────────────────────────────────────────────────────────
```

---

## How the Zero Balance Is Mathematically Guaranteed

```mermaid
flowchart TD
    subgraph RULE["The Immutable Rule of Hotel Accounting"]
        R1["Every DR posted to a folio
            MUST eventually be matched by a CR.

            DR sources:
              Room charges    → must be settled (cash/card/company)
              F&B charges     → must be settled
              Taxes           → must be settled

            CR sources:
              Advance deposit → offsets room/extra charges
              Cash payment    → offsets outstanding balance
              Card payment    → offsets outstanding balance
              City ledger     → offsets outstanding balance
              Discount/rebate → reduces charges
              Void            → cancels a wrong DR

            When ALL DRs = ALL CRs → Balance = ZERO"]
    end

    subgraph ENFORCED["How World-Class Systems Enforce This"]
        E1["1. Save_Folio SP validates:
            Payment amount = Outstanding balance
            If not equal → folio stays OPEN
            System BLOCKS checkout with balance remaining"]

        E2["2. If credit balance exists (hotel owes guest):
            System FORCES refund before checkout
            Cannot close with negative balance either"]

        E3["3. Multi-folio: each folio must reach 0
            independently before reservation closes"]

        E4["4. City Ledger: balance moves to A/R
            Guest Ledger 0 → City Ledger shows the debt
            Total hotel receivables always balanced"]
    end

    RULE --> ENFORCED
```

---

## Why the Transfer Did Not Break Anything

```
The dinner (LKR 5,175) was on Room 306 → moved to Room 305.

Room 306 ledger:
  Original DR:   5,175  (dinner posted here by mistake)
  Transfer CR:  (5,175) (moved out via transfer)
  Net:               0  ← Room 306 has no charge for this dinner ✓

Room 305 ledger:
  Transfer DR:   5,175  (received from Room 306)
  Net:          +5,175  ← Room 305 now correctly carries this charge ✓

Hotel total revenue:
  Before transfer: 5,175 on Room 306 + 0 on Room 305 = 5,175
  After transfer:  0 on Room 306 + 5,175 on Room 305 = 5,175
  UNCHANGED ✓

The transfer is a MOVEMENT, not a creation or deletion.
It never changes total hotel revenue. It only changes which folio carries it.
```

---

## The Advance Consumption Logic (How 15,000 Disappears)

```
Many people ask: "Where did the 15,000 advance go?"

ANSWER: The advance was a LIABILITY (hotel owed the guest).
        When consumed, two things happen simultaneously:
        1. The liability disappears (DR Advance Liability 15,000)
        2. The guest folio credit disappears (CR Guest Ledger 15,000)

This means: the advance "pays" for 15,000 worth of the guest's charges.
The guest only physically pays 575 at checkout because 15,000 was pre-paid.

Timeline:
  10 Oct  Hotel receives 10,000  → Owes guest services worth 10,000
  15 Oct  Hotel receives  5,000  → Owes guest services worth 15,000
  15 Oct  Room night delivered   → 15,000 of services rendered → liability consumed
  17 Oct  Guest pays final 575   → All services paid for → ZERO ✓
```

---

## Summary: The 7 Things That Made This Folio Zero

```
1. ADVANCE CONSUMED       LKR 15,000  pre-payment applied against charges
2. TRANSFER CORRECTED     LKR  5,175  dinner moved to correct room
3. FOLIO SPLIT            Creates clean separation — each folio tracks its own balance
4. COMPANY SETTLED        LKR 39,600  City Ledger entry clears Folio 1
5. CASH SETTLED           LKR    575  Cash clears remaining Folio 2 balance
6. TAX CORRECTLY APPLIED  Tax on each charge correctly attached to Tax Liability GL
7. BOTH INVOICES ISSUED   INV-5501 (company) + INV-5502 (guest) — both at zero

RESULT: Guest Ledger = 0, GL entries balanced, Revenue recognized,
        City Ledger carries 39,600 outstanding from Ceylon Tech ✓
```
