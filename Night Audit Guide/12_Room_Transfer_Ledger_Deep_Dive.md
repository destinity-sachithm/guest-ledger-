# Room Transfer — Source & Receiver Ledger Deep Dive
## Complex Example: What Each Room's Ledger Looks Like Before, During & After Transfer

---

## The Scenario

```
TWO GUESTS — staying at the same time:

ROOM 401 — Mr. Kasun Fernando      (Business Traveller)
  Arrival  : 10 Oct
  Departure: 14 Oct  (4 nights)
  Rate     : LKR 22,000/night (Executive Room)
  Company  : Lanka Finance Ltd (city ledger for room)
  Pays own extras personally

ROOM 402 — Ms. Dilini Wijesinghe   (Leisure Guest)
  Arrival  : 10 Oct
  Departure: 13 Oct  (3 nights)
  Rate     : LKR 18,000/night (Deluxe Room)
  Pays everything herself

WHAT HAPPENS:
  Night 1  : Both charged normally
  Night 2  : Mr. Fernando's restaurant dinner mistakenly posted to Room 402
  Night 2  : Mr. Fernando requests Room Upgrade — moves to Room 403
             His ENTIRE FOLIO transfers with him (room changes but billing continues)
  Night 2  : Ms. Wijesinghe's Night 2 room charge already posted before move discovered
  Night 3  : Mr. Fernando's Spa charge posted to Room 403 (new room — correct)
  Night 3  : Ms. Wijesinghe's wrong dinner discovered — transferred out to Room 401
             (Note: Room 401 is now Mr. Fernando's old room — VACANT)
             Then re-transferred to Room 403 (Mr. Fernando's actual current room)
  Night 3  : Ms. Wijesinghe checks out early
  Night 4  : Mr. Fernando's final night, checks out — both folios settled
```

---

# ACT 1 — NIGHT 1 (10 Oct) — Everything Normal

## Charges Posted

```
ROOM 401 — Mr. Kasun Fernando
  Night Audit:  RC-401-001  Room Charge Night 1    22,000 DR
  Night Audit:  RC-401-001  Room Tax (10%)          2,200 DR
  Cashier:      EP-2024-501 Dinner (Restaurant)      6,800 DR
  Cashier:      EP-2024-501 VAT on Dinner (15%)      1,020 DR

ROOM 402 — Ms. Dilini Wijesinghe
  Night Audit:  RC-402-001  Room Charge Night 1    18,000 DR
  Night Audit:  RC-402-001  Room Tax (10%)          1,800 DR
  Cashier:      EP-2024-502 Lunch                   2,400 DR
  Cashier:      EP-2024-502 VAT on Lunch (15%)        360 DR
  Advance:      ADV-2024-301 Advance Deposit       (15,000) CR
```

## Guest Ledger After Night 1

```
╔══════════════════════════════════════════════════════════════════════╗
║  ROOM 401 — Mr. Kasun Fernando — RES-6001                           ║
╠══════════════════════════════════════════════════════════════════════╣
║  Date   Ref          Description              DR          CR        ║
╠══════════════════════════════════════════════════════════════════════╣
║  10 Oct RC-401-001   Room Charge Night 1    22,000.00               ║
║  10 Oct RC-401-001   Room Tax Night 1        2,200.00               ║
║  10 Oct EP-2024-501  Dinner                  6,800.00               ║
║  10 Oct EP-2024-501  VAT on Dinner           1,020.00               ║
╠══════════════════════════════════════════════════════════════════════╣
║                      BALANCE DUE:           32,020.00               ║
╚══════════════════════════════════════════════════════════════════════╝

╔══════════════════════════════════════════════════════════════════════╗
║  ROOM 402 — Ms. Dilini Wijesinghe — RES-6002                        ║
╠══════════════════════════════════════════════════════════════════════╣
║  Date   Ref          Description              DR          CR        ║
╠══════════════════════════════════════════════════════════════════════╣
║  10 Oct ADV-2024-301 Advance Deposit                    15,000.00   ║
║  10 Oct RC-402-001   Room Charge Night 1    18,000.00               ║
║  10 Oct RC-402-001   Room Tax Night 1        1,800.00               ║
║  10 Oct EP-2024-502  Lunch                   2,400.00               ║
║  10 Oct EP-2024-502  VAT on Lunch              360.00               ║
╠══════════════════════════════════════════════════════════════════════╣
║                      TOTAL DR:              22,560.00               ║
║                      TOTAL CR:              15,000.00               ║
║                      BALANCE DUE:            7,560.00               ║
╚══════════════════════════════════════════════════════════════════════╝
```

---

# ACT 2 — NIGHT 2 (11 Oct) — The Errors Begin

## Event A: Room Charge Night 2 Posted (Before Transfer)

```
Night Audit runs first:
  ROOM 401: RC-401-002  Room Charge Night 2   22,000 DR
  ROOM 401: RC-401-002  Room Tax Night 2       2,200 DR
  ROOM 402: RC-402-002  Room Charge Night 2   18,000 DR
  ROOM 402: RC-402-002  Room Tax Night 2       1,800 DR
```

## Event B: Mr. Fernando's Dinner Posted to WRONG ROOM 402

```
Waiter accidentally selects Room 402 instead of Room 401.

EP-2024-511  Dinner for Mr. Fernando    7,500 DR  → posted to ROOM 402 (WRONG)
EP-2024-511  VAT on Dinner (15%)        1,125 DR  → posted to ROOM 402 (WRONG)
```

## Guest Ledger — WRONG STATE

```
ROOM 401 BALANCE:  32,020 + 22,000 + 2,200 = 56,220  ← dinner MISSING
ROOM 402 BALANCE:   7,560 + 18,000 + 1,800 + 7,500 + 1,125 = 35,985  ← dinner WRONGLY HERE
```

## Event C: Mr. Fernando Requests Room Upgrade → Moves to Room 403

```
Mr. Fernando is upgraded from Room 401 (Executive) to Room 403 (Suite LKR 35,000/night).
He has already been charged for Night 1 + Night 2 at the old rate.
Night 2 rate will be adjusted (prorated or corrected by manager).

ACTION: Full Folio Transfer — ALL of Room 401's charges move to Room 403.

SP called: Folio_T_RoomToRoomTransfer
  @ReservationHeaderIds = JSON: [{ ReservationHeaderId: 6001 }]
  @TransferToRoomId = 403
  @FolioNo = 0  (0 = transfer all folios)
  @UserId = front desk agent
```

## What the SP Does — Record by Record

```
DATABASE OPERATIONS:

For each FolioChargers record on RES-6001 (Room 401):

  FolioDetailId 10001 (Room Charge Night 1  22,000 DR):
    → Mark IsTransferred = true, TransferRefFolioDetailID = 10021 (new)
    → INSERT new FolioDetailId 10021: RES-6001, RoomId=403, 22,000 DR, TransferRef=10001

  FolioDetailId 10002 (Room Tax Night 1  2,200 DR):
    → Mark IsTransferred = true
    → INSERT new FolioDetailId 10022: 2,200 DR, RoomId=403

  FolioDetailId 10003 (Dinner Night 1  6,800 DR):
    → Mark IsTransferred = true
    → INSERT new FolioDetailId 10023: 6,800 DR, RoomId=403

  FolioDetailId 10004 (VAT Dinner Night 1  1,020 DR):
    → Mark IsTransferred = true
    → INSERT new FolioDetailId 10024: 1,020 DR, RoomId=403

  FolioDetailId 10005 (Room Charge Night 2  22,000 DR):
    → Mark IsTransferred = true
    → INSERT new FolioDetailId 10025: 22,000 DR, RoomId=403

  FolioDetailId 10006 (Room Tax Night 2  2,200 DR):
    → Mark IsTransferred = true
    → INSERT new FolioDetailId 10026: 2,200 DR, RoomId=403

ReservationHeaders RES-6001:
  RoomId updated from 401 → 403
  All future postings go to Room 403
```

## Guest Ledger Immediately After Transfer

```
╔══════════════════════════════════════════════════════════════════════╗
║  ROOM 401 — Mr. Kasun Fernando — RES-6001  [TRANSFERRED OUT]        ║
╠══════════════════════════════════════════════════════════════════════╣
║  Date   Ref          Description              DR          CR        ║
╠══════════════════════════════════════════════════════════════════════╣
║  10 Oct RC-401-001   Room Charge Night 1    22,000.00               ║
║                      [TRANSFERRED TO RM 403]            22,000.00   ║
║  10 Oct RC-401-001   Room Tax Night 1        2,200.00               ║
║                      [TRANSFERRED TO RM 403]             2,200.00   ║
║  10 Oct EP-2024-501  Dinner Night 1          6,800.00               ║
║                      [TRANSFERRED TO RM 403]             6,800.00   ║
║  10 Oct EP-2024-501  VAT on Dinner Night 1   1,020.00               ║
║                      [TRANSFERRED TO RM 403]             1,020.00   ║
║  11 Oct RC-401-002   Room Charge Night 2    22,000.00               ║
║                      [TRANSFERRED TO RM 403]            22,000.00   ║
║  11 Oct RC-401-002   Room Tax Night 2        2,200.00               ║
║                      [TRANSFERRED TO RM 403]             2,200.00   ║
╠══════════════════════════════════════════════════════════════════════╣
║                      TOTAL DR:              56,220.00               ║
║                      TOTAL CR (transfers):  56,220.00               ║
║                      BALANCE:                    0.00  ✓            ║
║                                                                      ║
║  *** ROOM 401 IS NOW VACANT — Mr. Fernando is in Room 403 ***       ║
╚══════════════════════════════════════════════════════════════════════╝

╔══════════════════════════════════════════════════════════════════════╗
║  ROOM 403 — Mr. Kasun Fernando — RES-6001  [TRANSFERRED IN]         ║
╠══════════════════════════════════════════════════════════════════════╣
║  Date   Ref          Description              DR          CR        ║
╠══════════════════════════════════════════════════════════════════════╣
║  10 Oct RC-401-001   Room Charge Night 1                            ║
║                      [FROM RM 401]          22,000.00               ║
║  10 Oct RC-401-001   Room Tax Night 1                               ║
║                      [FROM RM 401]           2,200.00               ║
║  10 Oct EP-2024-501  Dinner Night 1                                 ║
║                      [FROM RM 401]           6,800.00               ║
║  10 Oct EP-2024-501  VAT Dinner Night 1                             ║
║                      [FROM RM 401]           1,020.00               ║
║  11 Oct RC-401-002   Room Charge Night 2                            ║
║                      [FROM RM 401]          22,000.00               ║
║  11 Oct RC-401-002   Room Tax Night 2                               ║
║                      [FROM RM 401]           2,200.00               ║
╠══════════════════════════════════════════════════════════════════════╣
║  NOTE: Wrong dinner (EP-511) still on Room 402 — not fixed yet       ║
╠══════════════════════════════════════════════════════════════════════╣
║                      BALANCE DUE:           56,220.00               ║
╚══════════════════════════════════════════════════════════════════════╝
```

## Event D: Fix Wrong Dinner — Transfer from Room 402 to Room 403

```
The dinner (EP-2024-511, LKR 8,625 total) was on Room 402 — it belongs to Mr. Fernando
who is now in Room 403.

SP called: Folio_T_LineItemRoomToRoomTransfer
  @FolioDetailIdsJson = [10010, 10011]   (dinner + VAT records on Room 402)
  @TransferToRoomId = 403
```

```
DATABASE:
  FolioDetailId 10010 (Dinner 7,500 on RES-6002 / Room 402):
    → IsTransferred = true
    → INSERT FolioDetailId 10027: RES-6001, Room 403, 7,500 DR, TransferRef=10010

  FolioDetailId 10011 (VAT 1,125 on RES-6002 / Room 402):
    → IsTransferred = true
    → INSERT FolioDetailId 10028: RES-6001, Room 403, 1,125 DR, TransferRef=10011

  NOTE: The new records are on RES-6001 (Mr. Fernando) not RES-6002 (Ms. Wijesinghe)
        because the charge belongs to Mr. Fernando — this is a cross-reservation transfer
```

## Complete Ledger After All Night 2 Events

```
╔══════════════════════════════════════════════════════════════════════╗
║  ROOM 401 — Mr. Kasun Fernando — RES-6001  [VACANT — TRANSFERRED]   ║
╠══════════════════════════════════════════════════════════════════════╣
║  All 6 charge lines transferred to Room 403                          ║
║  BALANCE:  0.00  ✓  (room is empty, guest is in 403)                ║
╚══════════════════════════════════════════════════════════════════════╝

╔══════════════════════════════════════════════════════════════════════╗
║  ROOM 402 — Ms. Dilini Wijesinghe — RES-6002                        ║
╠══════════════════════════════════════════════════════════════════════╣
║  Date   Ref          Description              DR          CR        ║
╠══════════════════════════════════════════════════════════════════════╣
║  10 Oct ADV-2024-301 Advance Deposit                    15,000.00   ║
║  10 Oct RC-402-001   Room Charge Night 1    18,000.00               ║
║  10 Oct RC-402-001   Room Tax Night 1        1,800.00               ║
║  10 Oct EP-2024-502  Lunch                   2,400.00               ║
║  10 Oct EP-2024-502  VAT on Lunch              360.00               ║
║  11 Oct RC-402-002   Room Charge Night 2    18,000.00               ║
║  11 Oct RC-402-002   Room Tax Night 2        1,800.00               ║
║  11 Oct EP-2024-511  Wrong Dinner [XFER→403] 7,500.00               ║
║                      [TRANSFERRED TO RM 403]             7,500.00   ║
║  11 Oct EP-2024-511  Wrong Dinner VAT [XFER] 1,125.00               ║
║                      [TRANSFERRED TO RM 403]             1,125.00   ║
╠══════════════════════════════════════════════════════════════════════╣
║                      NET BALANCE DUE:       22,360.00               ║
║  (Dinner & VAT transferred out — correctly removed from her folio)  ║
╚══════════════════════════════════════════════════════════════════════╝

╔══════════════════════════════════════════════════════════════════════╗
║  ROOM 403 — Mr. Kasun Fernando — RES-6001  [CURRENT ROOM]           ║
╠══════════════════════════════════════════════════════════════════════╣
║  Date   Ref          Description              DR          CR        ║
╠══════════════════════════════════════════════════════════════════════╣
║  10 Oct RC-401-001   Room Night 1 [from 401] 22,000.00               ║
║  10 Oct RC-401-001   Room Tax N1  [from 401]  2,200.00               ║
║  10 Oct EP-2024-501  Dinner N1    [from 401]  6,800.00               ║
║  10 Oct EP-2024-501  VAT Dinner   [from 401]  1,020.00               ║
║  11 Oct RC-401-002   Room Night 2 [from 401] 22,000.00               ║
║  11 Oct RC-401-002   Room Tax N2  [from 401]  2,200.00               ║
║  11 Oct EP-2024-511  Dinner N2    [from 402]  7,500.00               ║
║  11 Oct EP-2024-511  VAT Dinner N2[from 402]  1,125.00               ║
╠══════════════════════════════════════════════════════════════════════╣
║                      BALANCE DUE:            64,845.00               ║
╚══════════════════════════════════════════════════════════════════════╝
```

---

# ACT 3 — NIGHT 3 (12 Oct) — Spa + More Charges

## Room 403 — Spa + Night 3 Charge (Correct — Suite Rate)

```
Night Audit runs — Room 403 (Suite):
  RC-403-003  Room Charge Night 3  35,000 DR  (new suite rate)
  RC-403-003  Room Tax Night 3      3,500 DR

Spa Treatment:
  EP-2024-521  Spa + Massage        12,000 DR
  EP-2024-521  VAT on Spa            1,800 DR
```

## Room 402 — Night 3 + Ms. Wijesinghe Adds More

```
Night Audit:
  RC-402-003  Room Charge Night 3  18,000 DR
  RC-402-003  Room Tax Night 3      1,800 DR

Room Service (Ms. Wijesinghe):
  EP-2024-522  Room Service Dinner   3,500 DR
  EP-2024-522  VAT on Room Service     525 DR
```

## Guest Ledger After Night 3

```
╔══════════════════════════════════════════════════════════════════════╗
║  ROOM 402 — Ms. Dilini Wijesinghe — RES-6002                        ║
╠══════════════════════════════════════════════════════════════════════╣
║  Date   Ref          Description              DR          CR        ║
╠══════════════════════════════════════════════════════════════════════╣
║  10 Oct ADV-2024-301 Advance Deposit                    15,000.00   ║
║  10 Oct RC-402-001   Room N1                18,000.00               ║
║  10 Oct RC-402-001   Tax N1                  1,800.00               ║
║  10 Oct EP-2024-502  Lunch N1                2,400.00               ║
║  10 Oct EP-2024-502  VAT Lunch                 360.00               ║
║  11 Oct RC-402-002   Room N2                18,000.00               ║
║  11 Oct RC-402-002   Tax N2                  1,800.00               ║
║  11 Oct EP-2024-511  Dinner[XFER OUT→403]    7,500.00               ║
║  11 Oct              [Transfer out]                      7,500.00   ║
║  11 Oct EP-2024-511  VAT Dinner[XFER OUT]    1,125.00               ║
║  11 Oct              [Transfer out]                      1,125.00   ║
║  12 Oct RC-402-003   Room N3                18,000.00               ║
║  12 Oct RC-402-003   Tax N3                  1,800.00               ║
║  12 Oct EP-2024-522  Room Service N3         3,500.00               ║
║  12 Oct EP-2024-522  VAT Room Service          525.00               ║
╠══════════════════════════════════════════════════════════════════════╣
║  TOTAL DR:  74,810.00   TOTAL CR:  23,625.00                        ║
║  BALANCE DUE:  51,185.00                                            ║
╚══════════════════════════════════════════════════════════════════════╝

╔══════════════════════════════════════════════════════════════════════╗
║  ROOM 403 — Mr. Kasun Fernando — RES-6001                           ║
╠══════════════════════════════════════════════════════════════════════╣
║  Date   Ref          Description              DR          CR        ║
╠══════════════════════════════════════════════════════════════════════╣
║  10 Oct RC-401-001   Room N1 [from 401]      22,000.00               ║
║  10 Oct RC-401-001   Tax N1  [from 401]       2,200.00               ║
║  10 Oct EP-2024-501  Dinner N1[from 401]      6,800.00               ║
║  10 Oct EP-2024-501  VAT Din  [from 401]      1,020.00               ║
║  11 Oct RC-401-002   Room N2 [from 401]      22,000.00               ║
║  11 Oct RC-401-002   Tax N2  [from 401]       2,200.00               ║
║  11 Oct EP-2024-511  Dinner N2[from 402]      7,500.00               ║
║  11 Oct EP-2024-511  VAT Din  [from 402]      1,125.00               ║
║  12 Oct RC-403-003   Room N3 [SUITE]         35,000.00               ║
║  12 Oct RC-403-003   Tax N3                   3,500.00               ║
║  12 Oct EP-2024-521  Spa                     12,000.00               ║
║  12 Oct EP-2024-521  VAT Spa                  1,800.00               ║
╠══════════════════════════════════════════════════════════════════════╣
║  BALANCE DUE:  117,145.00                                           ║
╚══════════════════════════════════════════════════════════════════════╝
```

---

# ACT 4 — 13 Oct — Ms. Wijesinghe Early Checkout + Folio Split

## Ms. Wijesinghe Checks Out (13 Oct — originally booked to 13 Oct, on time)

```
Cashier runs CalculateFolioChargersToBill:
  Total DR : 74,810.00
  Total CR : 23,625.00  (advance 15,000 + transfers out 8,625)
  Balance  : 51,185.00

Ms. Wijesinghe pays:
  LKR 36,185 by Credit Card
  LKR 15,000 already covered by advance

Total settled: 51,185.00

SP: Save_Folio
```

## Room 402 Final Ledger — Zero Balance

```
╔══════════════════════════════════════════════════════════════════════╗
║  ROOM 402 — Ms. Dilini Wijesinghe — RES-6002  [CHECKED OUT]         ║
╠══════════════════════════════════════════════════════════════════════╣
║  Date   Ref          Description              DR          CR        ║
╠══════════════════════════════════════════════════════════════════════╣
║  10 Oct ADV-2024-301 Advance Deposit                    15,000.00   ║
║  10 Oct RC-402-001   Room N1                18,000.00               ║
║  10 Oct RC-402-001   Tax N1                  1,800.00               ║
║  10 Oct EP-2024-502  Lunch N1                2,400.00               ║
║  10 Oct EP-2024-502  VAT Lunch                 360.00               ║
║  11 Oct RC-402-002   Room N2                18,000.00               ║
║  11 Oct RC-402-002   Tax N2                  1,800.00               ║
║  11 Oct EP-2024-511  Dinner[XFER OUT→403]    7,500.00               ║
║  11 Oct              [Transfer out]                      7,500.00   ║
║  11 Oct EP-2024-511  VAT[XFER OUT→403]       1,125.00               ║
║  11 Oct              [Transfer out]                      1,125.00   ║
║  12 Oct RC-402-003   Room N3                18,000.00               ║
║  12 Oct RC-402-003   Tax N3                  1,800.00               ║
║  12 Oct EP-2024-522  Room Service            3,500.00               ║
║  12 Oct EP-2024-522  VAT Room Svc              525.00               ║
║  13 Oct ADV-2024-301 Advance Applied                    15,000.00   ║
║  13 Oct INV-6201     Credit Card Payment                36,185.00   ║
╠══════════════════════════════════════════════════════════════════════╣
║  TOTAL DR:  74,810.00    TOTAL CR:  74,810.00                       ║
║  BALANCE:        0.00  ✓  SETTLED                                   ║
║  Invoice: INV-2024-6201                                             ║
╚══════════════════════════════════════════════════════════════════════╝
```

---

# ACT 5 — NIGHT 3 AUDIT + FOLIO SPLIT FOR MR. FERNANDO (Room 403)

## Mr. Fernando Requests Folio Split for Checkout (14 Oct)

```
Mr. Fernando's situation:
  - Night 1 + Night 2: Room 401 rate (22,000/night)
  - Night 3:           Room 403 Suite rate (35,000/night)
  - Extras (dinners, spa): He pays personally
  - Company (Lanka Finance Ltd): Pays room charges only

FOLIO SPLIT:
  FOLIO 1 → Room charges only     → Lanka Finance Ltd (City Ledger)
  FOLIO 2 → All F&B and Extras    → Mr. Fernando personally (Cash + Card)

SP: FolioSplit_T_Update
  Folio 1: PostingCategoryId = 1 (Room)
  Folio 2: PostingCategoryId = 2,3,4 (F&B, Spa, Misc)
```

## Night 4 Room Charge Posted to Correct Folio

```
Night Audit 13 Oct (Night 4 for Mr. Fernando in Suite):
  RC-403-004  Room Charge Night 4  35,000 DR → Folio 1
  RC-403-004  Tax Night 4           3,500 DR → Folio 1
```

---

# ACT 6 — 14 Oct — Mr. Fernando Checkout — Final Settlement

## Room 403 — Both Folios at Checkout

```
╔══════════════════════════════════════════════════════════════════════╗
║  ROOM 403 — Mr. Kasun Fernando — RES-6001  [CHECKOUT 14 OCT]        ║
║                                                                      ║
║  FOLIO 1 — ROOM CHARGES  (Lanka Finance Ltd — City Ledger)           ║
╠══════════════════════════════════════════════════════════════════════╣
║  Date   Ref          Description              DR          CR        ║
╠══════════════════════════════════════════════════════════════════════╣
║  10 Oct RC-401-001   Room N1 [from 401]      22,000.00               ║
║  10 Oct RC-401-001   Tax N1  [from 401]       2,200.00               ║
║  11 Oct RC-401-002   Room N2 [from 401]      22,000.00               ║
║  11 Oct RC-401-002   Tax N2  [from 401]       2,200.00               ║
║  12 Oct RC-403-003   Room N3 [Suite]         35,000.00               ║
║  12 Oct RC-403-003   Tax N3                   3,500.00               ║
║  13 Oct RC-403-004   Room N4 [Suite]         35,000.00               ║
║  13 Oct RC-403-004   Tax N4                   3,500.00               ║
╠══════════════════════════════════════════════════════════════════════╣
║  BALANCE FOLIO 1:   125,400.00                                      ║
║  Settled by: City Ledger — Lanka Finance Ltd                        ║
║  Invoice: INV-2024-6301                                             ║
╠══════════════════════════════════════════════════════════════════════╣
║                                                                      ║
║  FOLIO 2 — PERSONAL EXTRAS  (Mr. Fernando — Personal)               ║
╠══════════════════════════════════════════════════════════════════════╣
║  Date   Ref          Description              DR          CR        ║
╠══════════════════════════════════════════════════════════════════════╣
║  10 Oct EP-2024-501  Dinner N1  [from 401]    6,800.00               ║
║  10 Oct EP-2024-501  VAT Dinner [from 401]    1,020.00               ║
║  11 Oct EP-2024-511  Dinner N2  [from 402]    7,500.00               ║
║  11 Oct EP-2024-511  VAT Dinner [from 402]    1,125.00               ║
║  12 Oct EP-2024-521  Spa                     12,000.00               ║
║  12 Oct EP-2024-521  VAT Spa                  1,800.00               ║
╠══════════════════════════════════════════════════════════════════════╣
║  BALANCE FOLIO 2:    30,245.00                                      ║
║  Settled by: Cash (20,000) + Credit Card (10,245)                   ║
║  Invoice: INV-2024-6302                                             ║
╚══════════════════════════════════════════════════════════════════════╝
```

## Settlement SP Calls

```
Folio 1: Save_Folio
  FolioNo = 1, PaymentTypeId = 5 (City Ledger), CompanyId = 701, Amount = 125,400

Folio 2: Save_Folio — Split payment
  FolioNo = 2
  BillPaymentDetails = [
    { PaymentTypeId: 1 (Cash),   Amount: 20,000.00 },
    { PaymentTypeId: 2 (Card),   Amount: 10,245.00 }
  ]
  Total = 30,245.00
```

## Room 403 Final Settled State

```
╔══════════════════════════════════════════════════════════════════════╗
║  ROOM 403 — Mr. Kasun Fernando — FINAL SETTLED LEDGER               ║
╠══════════════════════════════════════════════════════════════════════╣
║  FOLIO 1 — Room Charges (Company)                                   ║
╠══════════════════════════════════════════════════════════════════════╣
║  Room N1 [401→403]        22,000   ║  City Ledger Lanka Finance     ║
║  Tax N1  [401→403]         2,200   ║        125,400.00    CR        ║
║  Room N2 [401→403]        22,000   ║                                ║
║  Tax N2  [401→403]         2,200   ║                                ║
║  Room N3 [Suite]          35,000   ║                                ║
║  Tax N3                    3,500   ║                                ║
║  Room N4 [Suite]          35,000   ║                                ║
║  Tax N4                    3,500   ║                                ║
║  ─────────────────────────────────────────────────────────────────  ║
║  TOTAL DR: 125,400  TOTAL CR: 125,400  BALANCE: 0.00 ✓             ║
╠══════════════════════════════════════════════════════════════════════╣
║  FOLIO 2 — Extras (Personal)                                        ║
╠══════════════════════════════════════════════════════════════════════╣
║  Dinner N1 [401→403]       6,800   ║  Cash           20,000.00 CR  ║
║  VAT Din   [401→403]       1,020   ║  Card           10,245.00 CR  ║
║  Dinner N2 [402→403]       7,500   ║                               ║
║  VAT Din   [402→403]       1,125   ║                               ║
║  Spa                      12,000   ║                               ║
║  VAT Spa                   1,800   ║                               ║
║  ─────────────────────────────────────────────────────────────────  ║
║  TOTAL DR:  30,245  TOTAL CR:  30,245  BALANCE:  0.00 ✓            ║
╚══════════════════════════════════════════════════════════════════════╝
```

---

# THE COMPLETE HOTEL PICTURE — ALL ROOMS RECONCILED

```
╔══════════════════════════════════════════════════════════════════════════╗
║              COMPLETE HOTEL REVENUE RECONCILIATION                       ║
║            Reservation Period: 10 Oct – 14 Oct 2024                      ║
╠══════════════════════════════════════════════════════════════════════════╣
║                                                                          ║
║  ROOM 401 — Mr. Fernando (RES-6001) — Old room before upgrade           ║
║  ─────────────────────────────────────────────────────────────────────  ║
║  All charges transferred to Room 403. Net = 0.00 ✓                      ║
║  This room is correctly EMPTY in the ledger.                             ║
║                                                                          ║
║  ROOM 402 — Ms. Wijesinghe (RES-6002) — Checked out 13 Oct              ║
║  ─────────────────────────────────────────────────────────────────────  ║
║  Room Revenue:    3 nights × 18,000      =    54,000.00                  ║
║  Room Tax:        3 nights × 1,800       =     5,400.00                  ║
║  F&B (Lunch N1):                         =     2,400.00                  ║
║  VAT on Lunch:                           =       360.00                  ║
║  F&B transferred OUT (Fernando dinner):  =    (8,625.00)                 ║
║  Room Service N3 + VAT:                  =     4,025.00                  ║
║  ─────────────────────────────────────────                               ║
║  Net revenue from Room 402:              =    57,560.00                  ║
║  Settled by:  Advance 15,000 + Card 36,185 + Advance applied 15,000     ║
║  BALANCE:  0.00 ✓                                                        ║
║                                                                          ║
║  ROOM 403 — Mr. Fernando (RES-6001) — Final room after upgrade           ║
║  ─────────────────────────────────────────────────────────────────────  ║
║  FOLIO 1 (Room charges + transferred from 401):                          ║
║    Room 401 N1 + Tax  (from 401):        =    24,200.00                  ║
║    Room 401 N2 + Tax  (from 401):        =    24,200.00                  ║
║    Room 403 N3 + Tax  (Suite):           =    38,500.00                  ║
║    Room 403 N4 + Tax  (Suite):           =    38,500.00                  ║
║    ─────────────────────────────────────                                 ║
║    Folio 1 Total:                        =   125,400.00                  ║
║    Settled: City Ledger Lanka Finance                                    ║
║    BALANCE: 0.00 ✓                                                       ║
║                                                                          ║
║  FOLIO 2 (Extras + transferred from 401 + 402):                          ║
║    Dinner N1 + VAT    (from 401):        =     7,820.00                  ║
║    Dinner N2 + VAT    (from 402):        =     8,625.00                  ║
║    Spa + VAT:                            =    13,800.00                  ║
║    ─────────────────────────────────────                                 ║
║    Folio 2 Total:                        =    30,245.00                  ║
║    Settled: Cash 20,000 + Card 10,245                                    ║
║    BALANCE: 0.00 ✓                                                       ║
║                                                                          ║
╠══════════════════════════════════════════════════════════════════════════╣
║                                                                          ║
║  TOTAL HOTEL REVENUE — ALL ROOMS COMBINED:                               ║
║  ─────────────────────────────────────────────────────────────────────  ║
║  Room Revenue:                                                           ║
║    Mr. Fernando: N1+N2 (22k×2) + N3+N4 (35k×2) = 114,000.00            ║
║    Ms. Wijesinghe: N1+N2+N3 (18k×3)             =  54,000.00            ║
║    TOTAL ROOM REVENUE:                           = 168,000.00            ║
║                                                                          ║
║  Room Tax (10%):                                 =  16,800.00            ║
║                                                                          ║
║  F&B Revenue:                                                            ║
║    Dinner N1 (Fernando):    6,800                                        ║
║    Dinner N2 (Fernando):    7,500                                        ║
║    Lunch N1 (Wijesinghe):   2,400                                        ║
║    Room Svc (Wijesinghe):   3,500                                        ║
║    TOTAL F&B:                                    =  20,200.00            ║
║                                                                          ║
║  F&B VAT (15%):                                  =   3,030.00            ║
║                                                                          ║
║  Spa Revenue:               12,000                                       ║
║  Spa VAT (15%):              1,800                                       ║
║                                                                          ║
║  TOTAL ALL REVENUE:                              = 221,830.00            ║
║                                                                          ║
║  HOW SETTLED:                                                            ║
║    Advance (Ms. Wijesinghe — consumed):           15,000.00              ║
║    Credit Card (Ms. Wijesinghe checkout):         36,185.00              ║
║    City Ledger — Lanka Finance (outstanding):    125,400.00              ║
║    Cash (Mr. Fernando personal):                  20,000.00              ║
║    Credit Card (Mr. Fernando personal):           10,245.00              ║
║    ──────────────────────────────────────────                            ║
║    TOTAL SETTLED + OUTSTANDING:                  206,830.00              ║
║                                                                          ║
║  ← DIFFERENCE of 15,000 = ADVANCE that was on Room 402                  ║
║    Advance Liability consumed = reduces the outstanding.                 ║
║    Net: 221,830 revenue = 206,830 cash/card/city ledger + 15,000 advance ║
║    221,830 = 221,830  ✓  BALANCED                                        ║
╚══════════════════════════════════════════════════════════════════════════╝
```

---

# THE TRANSFER AUDIT TRAIL IN THE DATABASE

This is what an auditor sees when they trace every transfer:

```
FolioChargers Audit Trail — Room Transfer Records

FolioDetailId  ResHeaderId  RoomId  Amount  DRCR  Transferred  TransferRefId  Where Went / From
─────────────────────────────────────────────────────────────────────────────────────────────────
10001          6001(Rm401)  401     22,000  D     YES  →10021   Room 401 N1 → transferred to 403
10002          6001(Rm401)  401      2,200  D     YES  →10022   Room Tax N1 → transferred to 403
10003          6001(Rm401)  401      6,800  D     YES  →10023   Dinner N1   → transferred to 403
10004          6001(Rm401)  401      1,020  D     YES  →10024   VAT Din N1  → transferred to 403
10005          6001(Rm401)  401     22,000  D     YES  →10025   Room N2     → transferred to 403
10006          6001(Rm401)  401      2,200  D     YES  →10026   Tax N2      → transferred to 403
10010          6002(Rm402)  402      7,500  D     YES  →10027   Wrong dinner → transferred to 403
10011          6002(Rm402)  402      1,125  D     YES  →10028   VAT wrong   → transferred to 403
─────────────────────────────────────────────────────────────────────────────────────────────────
10021          6001(Rm403)  403     22,000  D     NO   ←10001   Room N1 received from 401
10022          6001(Rm403)  403      2,200  D     NO   ←10002   Tax N1 received from 401
10023          6001(Rm403)  403      6,800  D     NO   ←10003   Dinner N1 received from 401
10024          6001(Rm403)  403      1,020  D     NO   ←10004   VAT received from 401
10025          6001(Rm403)  403     22,000  D     NO   ←10005   Room N2 received from 401
10026          6001(Rm403)  403      2,200  D     NO   ←10006   Tax N2 received from 401
10027          6001(Rm403)  403      7,500  D     NO   ←10010   Dinner received from 402
10028          6001(Rm403)  403      1,125  D     NO   ←10011   VAT received from 402
─────────────────────────────────────────────────────────────────────────────────────────────────

AUDIT RULE: For every transferred-out record, there is exactly one transferred-in record.
            Total transferred out = Total transferred in = ALWAYS BALANCED.
            Nothing created. Nothing destroyed. Only moved.
```

---

# THE ZERO BALANCE FLOWCHART

```mermaid
flowchart TD
    subgraph RM401["ROOM 401 — Mr. Fernando (Old Room)"]
        A401[6 charges posted\nTotal: 56,220 DR]
        B401[ALL transferred to Room 403\n56,220 CR via transfer]
        C401[BALANCE: 0.00 ✓\nRoom is vacant]
    end

    subgraph RM402["ROOM 402 — Ms. Wijesinghe"]
        A402[Charges posted\nDinner wrongly posted here 8,625]
        B402[Dinner transferred OUT to 403\n8,625 CR via transfer]
        C402[Advance 15,000 CR]
        D402[Card payment 36,185 CR]
        E402[BALANCE: 0.00 ✓\nChecked out 13 Oct]
    end

    subgraph RM403["ROOM 403 — Mr. Fernando (New Room)"]
        A403[Received ALL from Room 401\n56,220 DR via transfer]
        B403[Received wrong dinner from 402\n8,625 DR via transfer]
        C403[Own charges: Suite N3+N4, Spa\n91,800 DR direct]
        D403_F1[FOLIO 1: Room only\n125,400 DR\nCity Ledger 125,400 CR\n= 0.00 ✓]
        D403_F2[FOLIO 2: Extras only\n30,245 DR\nCash 20,000 + Card 10,245 CR\n= 0.00 ✓]
    end

    A401 --> B401 --> C401
    B401 -->|transfer| A403
    A402 --> B402
    B402 -->|transfer| B403
    A402 --> C402
    A402 --> D402 --> E402
    A403 --> D403_F1
    B403 --> D403_F2
    C403 --> D403_F1
    C403 --> D403_F2

    style C401 fill:#90EE90
    style E402 fill:#90EE90
    style D403_F1 fill:#90EE90
    style D403_F2 fill:#90EE90
```

---

# KEY RULES THAT MAKE THIS WORK

```
RULE 1 — TRANSFER IS A MOVEMENT, NEVER A CREATION
  Every debit that leaves one room must arrive at another room.
  Database: TransferRefFolioDetailID links source ↔ destination.
  Audit check: COUNT transferred-out = COUNT transferred-in always.

RULE 2 — EACH FOLIO MUST REACH ZERO INDEPENDENTLY
  Folio 1 reaches 0 when company pays it.
  Folio 2 reaches 0 when guest pays it.
  System blocks checkout until BOTH are zero.

RULE 3 — ADVANCE IS A LIABILITY UNTIL CONSUMED
  Hotel holds advance as a debt (owes service to guest).
  When stay is delivered, advance converts to payment.
  GL: DR Advance Liability → CR Guest Ledger Control.

RULE 4 — ORIGIN RECORDS ARE NEVER DELETED
  Room 401 records still exist in FolioChargers — IsTransferred = true.
  Room 402 dinner record still exists — IsTransferred = true.
  Any auditor can trace the full history of every cent.

RULE 5 — WRONG ROOM → TRANSFER, NOT VOID + REPOST
  Never void a posting just to fix the room.
  Void removes the charge from hotel revenue.
  Transfer moves it — revenue stays the same.

RULE 6 — SPLIT FOLIOS SEPARATE PAYER RESPONSIBILITY
  Room: company's folio → company settles
  Extras: guest's folio → guest settles
  Each party receives their own invoice.
  No confusion. No disputes.
```