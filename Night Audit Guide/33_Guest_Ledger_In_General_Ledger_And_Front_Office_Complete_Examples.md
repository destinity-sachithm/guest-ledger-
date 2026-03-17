# 33 — Guest Ledger: What It Is in the General Ledger and What Front Office Sees

> Starting fresh from first principles.
> Complete examples. Real numbers. Every complex scenario.
> How the front office sees it. How the general ledger sees it. How they connect.

---

## Part 1: What the Guest Ledger Actually Is

### In the Hotel

A hotel has three pots of money owed to it at any moment:

| Ledger | Who owes it | Status |
|---|---|---|
| **Guest Ledger** | Guests currently in-house | They are still here — folio is open |
| **City Ledger** | Companies, travel agents | Guest checked out — company will pay later |
| **Advance Deposit Ledger** | Future guests | Paid before arrival — hotel owes the stay |

The **Guest Ledger** is the running tab of every guest who is in the hotel right now.
Every charge posted to a room adds to their tab. Every payment reduces it.
When the guest checks out and pays, their balance leaves the Guest Ledger — either to zero (paid) or to City Ledger (company billing).

### In the General Ledger

The General Ledger has an account called the **Guest Ledger Control Account**.
It is an Asset account — it represents money the hotel is owed by in-house guests.

```
Account 1200: Guest Ledger (Asset — Accounts Receivable: Transient)
```

Every charge posted to any guest folio is a **debit** to this account.
Every payment collected from a guest is a **credit** to this account.

The balance of Account 1200 at the end of any business date **must exactly equal**
the sum of all open folio balances across all in-house guests.

If they do not match — there is a GL reconciliation break. This is a serious error.

### The Connection

```
Front Office sees:                    General Ledger sees:
--------------------------            -------------------------
Room 101 - John Smith  18,500         Account 1200
Room 102 - Anna Lee    24,000         Opening Balance:  0
Room 201 - Park Corp   55,000         + All charges:  97,500 DR
Room 303 - Ahmed Ali   0 (paid out)   - All payments: 55,000 CR
                                      Balance:        42,500
Total:                 97,500
(After Park Corp pays 55,000 → 42,500)
```

The detail lives in the Front Office (folio by folio).
The total lives in the General Ledger (one control account).
They must always agree.

---

## Part 2: What Happens at Night Audit (Day End)

Night audit is the process that closes one business date and opens the next.

During night audit, for every in-house guest:

**Step 1 — Post room charges**
The system posts tonight's room charge to every in-house folio.

**Step 2 — Post taxes on room charges**
Service charge, VAT, and other taxes are calculated and posted.

**Step 3 — Write the GL journal**
The system writes journal entries to the General Ledger for everything posted today.

**Step 4 — Take a snapshot**
The Guest Ledger balance at this moment is recorded.
This is the "closing balance" for this business date.
It becomes the "opening balance" for tomorrow.

**Step 5 — Roll the date**
Hotel date advances from March 15 to March 16.

---

## Part 3: What Front Office Sees When Selecting a Date

When a Front Office Manager opens the Guest Ledger Report for **March 15**:

They see a frozen snapshot of that night's position — as it was at the moment night audit completed for March 15.

### The Guest Ledger Report Has Two Levels:

**Level 1 — Summary (one row per in-house guest)**

| Room | Guest | Opening Bal | Room Rev | F&B | Extras | Rebates | Tax Removal | Payments | Closing Bal |
|---|---|---|---|---|---|---|---|---|---|
| 101 | John Smith | 19,525 | 15,000 | 3,748 | 0 | −2,000 | 0 | 0 | 36,273 |
| 102 | Anna Lee | 0 | 22,000 | 0 | 5,500 | 0 | 0 | −10,000 | 17,500 |
| 201 | Park Corp | 38,000 | 45,000 | 12,000 | 0 | 0 | −3,600 | 0 | 91,400 |
| 301 | Mohamed Al-Farsi | 0 | 18,000 | 0 | 0 | 0 | 0 | −18,000 | 0 |
| **TOTAL** | | **57,525** | **100,000** | **15,748** | **5,500** | **−2,000** | **−3,600** | **−28,000** | **145,173** |

**Level 2 — Detail (every transaction for a guest on that date)**

For Room 101 — John Smith — March 15:

| Time | Description | DR | CR | Balance |
|---|---|---|---|---|
| Opening | Balance brought forward | | | 19,525 |
| 00:01 | Room Charge Night of 15 Mar | 15,000 | | 34,525 |
| 00:01 | Service Charge 10% | 1,500 | | 36,025 |
| 00:01 | VAT 15% on 16,500 | 2,475 | | 38,500 |
| 13:22 | Restaurant — Lunch | 2,800 | | 41,300 |
| 13:22 | SC on Lunch 10% | 280 | | 41,580 |
| 13:22 | VAT on Lunch+SC 15% | 462 | | 42,042 |
| 13:22 | F&B Rebate (Manager Approved) | | 2,000 | 40,042 |
| 19:45 | Mini Bar | 206 | | 40,248 |
| 19:45 | SC on Mini Bar | 20.60 | | 40,268.60 |
| 19:45 | VAT on Mini Bar+SC 15% | 33.90 | | 40,302.50 |
| **Closing** | **Balance carried forward** | | | **40,302.50** |

*(Note: the summary row showed 36,273 — this example is for illustration; exact amounts follow the tax calculation.)*

---

## Part 4: Complex Scenarios — Complete Examples

---

### Scenario A: Simple In-House Guest — Full Stay Trace

**Guest:** John Smith
**Room:** 101 (Deluxe, rack rate LKR 15,000/night)
**Dates:** Check-in March 13 → Check-out March 17 (4 nights)
**Tax:** 10% Service Charge + 15% VAT (VAT applied on room rate + service charge)

#### March 13 (arrival night)

Night audit posts:

| Transaction | Amount | Type |
|---|---|---|
| Room Charge — Night of 13 Mar | 15,000 DR | Room Revenue |
| Service Charge 10% | 1,500 DR | Service Charge |
| VAT 15% on 16,500 | 2,475 DR | VAT Payable |
| **Closing Balance March 13** | **18,975** | |

GL Journal — March 13:
```
DR  1200  Guest Ledger          18,975
    CR  4100  Room Revenue               15,000
    CR  4200  Service Charge Revenue      1,500
    CR  2300  VAT Payable                 2,475
```

#### March 14

John has lunch (LKR 2,800 + 10% SC + 15% VAT):
- Lunch: 2,800
- SC: 280
- VAT: 462

Night audit posts room charge again.

| Transaction | Amount | Balance |
|---|---|---|
| Opening | | 18,975 |
| Lunch posted from POS | 2,800 DR | 21,775 |
| Lunch SC | 280 DR | 22,055 |
| Lunch VAT | 462 DR | 22,517 |
| Room Charge — Night of 14 Mar | 15,000 DR | 37,517 |
| Service Charge 10% | 1,500 DR | 39,017 |
| VAT on room 15% | 2,475 DR | 41,492 |
| **Closing Balance March 14** | **41,492** | |

#### March 15 (the selected date in our report)

John upgrades to Suite mid-day. Rate becomes 25,000/night.
He also visits the spa (LKR 5,000 + SC + VAT).
Front desk manager gives a 2,000 rebate on the lunch from yesterday (dispute resolved today).

| Transaction | Amount | Balance |
|---|---|---|
| Opening | | 41,492 |
| Spa Charge | 5,000 DR | 46,492 |
| Spa SC 10% | 500 DR | 46,992 |
| Spa VAT 15% | 825 DR | 47,817 |
| Rebate — F&B Dispute (CR) | 2,000 CR | 45,817 |
| Room Charge — Night of 15 Mar (Suite rate) | 25,000 DR | 70,817 |
| Suite SC 10% | 2,500 DR | 73,317 |
| Suite VAT 15% | 4,125 DR | 77,442 |
| **Closing Balance March 15** | **77,442** | |

The Guest Ledger Report for March 15 shows John Smith at **77,442** closing balance.
The GL account 1200 includes this 77,442 in its total.

---

### Scenario B: Foreign Currency Guest (FC Rate, CHECKIN_LOCK Policy)

**Guest:** Ahmed Hassan
**Room:** 302 (USD 150/night, rate locked at check-in rate)
**Check-in rate:** 1 USD = LKR 310
**LKR equivalent at check-in:** LKR 46,500/night
**Dates:** March 13 → March 16 (3 nights)
**Tax:** 10% SC + 15% VAT

By March 15, the exchange rate has changed to 1 USD = LKR 325.
But the CHECKIN_LOCK policy means every night is posted at LKR 310 — the check-in rate.

#### March 15 (selected date)

| Transaction | FC Amount | LKR Rate | LKR Amount | Balance |
|---|---|---|---|---|
| Opening (from March 14) | | | | 101,430 |
| Room Charge — Night of 15 Mar | USD 150 | 310 | 46,500 DR | 147,930 |
| SC 10% | USD 15 | 310 | 4,650 DR | 152,580 |
| VAT 15% on USD 165 | USD 24.75 | 310 | 7,672.50 DR | 160,252.50 |
| **Closing Balance March 15** | | | **160,252.50** | |

**What the Front Office report shows for this guest:**

| Column | Value |
|---|---|
| Currency | USD / LKR |
| FC Room Rate | USD 150.00 |
| Exchange Rate Used | 310.00 |
| LKR Room Rate | 46,500.00 |
| FC Closing Balance | USD 517.34 |
| LKR Closing Balance | 160,252.50 |

The folio header shows the rate is LOCKED at 310. Even if the current rate is 325,
the posting uses 310. The guest's LKR bill is predictable from check-in.

**GL Journal — March 15:**
```
DR  1200  Guest Ledger          58,822.50   (room + SC + VAT in LKR)
    CR  4100  Room Revenue               46,500.00
    CR  4200  Service Charge Revenue      4,650.00
    CR  2300  VAT Payable                 7,672.50
```

The GL never sees USD directly. Everything in GL is LKR.
The USD amounts are displayed on the guest folio but never enter GL accounting.

---

### Scenario C: Room Transfer Mid-Stay

**Guest:** Sarah Kim
**Original Room:** 203 (Superior, LKR 12,000/night)
**New Room:** 401 (Deluxe, LKR 18,000/night)
**Transfer Date:** March 15 (front desk transfers at 14:00)

**What happened to the folio:**

Before transfer — Folio shows charges at Room 203 rate:
- March 13: 12,000 + SC 1,200 + VAT 1,980 = 15,180
- March 14: 12,000 + SC 1,200 + VAT 1,980 = 15,180 + some F&B
- Opening March 15: let us say 32,580

After the room transfer at 14:00 on March 15:
The FOLIO does NOT change for past nights. March 13 and 14 stay at 12,000.
The transfer just reassigns the reservation to Room 401 going forward.

Night audit on March 15 posts at the NEW room rate (18,000) for Room 401:

| Transaction | Amount | Balance |
|---|---|---|
| Opening (from March 14 at old room) | | 32,580 |
| Room Charge — Night of 15 Mar (Room 401, 18,000) | 18,000 DR | 50,580 |
| SC 10% | 1,800 DR | 52,380 |
| VAT 15% on 19,800 | 2,970 DR | 55,350 |
| **Closing Balance March 15** | **55,350** | |

**What the Guest Ledger Report Shows for March 15 — Sarah Kim:**

```
Room: 401 (transferred from 203 on 15 Mar 14:00)
Guest: Sarah Kim
Opening Balance:     32,580.00
Room Revenue:        18,000.00  ← New room rate
Service Charge:       1,800.00
VAT:                  2,970.00
Closing Balance:     55,350.00
```

The opening balance carries the history from Room 203.
The current room shows 401.
The report is honest — the closing balance includes all history regardless of room.

**What if the night audit posted at the wrong rate (Problem 5 from File 30)?**

If the DayEnd_T_VerifiedRoomRate table still had 12,000 (old room rate) and was not updated after the transfer:

Night audit posts:
- Room Charge: 12,000 (WRONG — should be 18,000)
- SC: 1,200
- VAT: 1,980

Closing Balance: 47,760 (understated by 8,790)

The Guest Ledger report shows 47,760. The actual charge should be 55,350.
Sarah checks out the next day and is charged 6,000 less than she should be.
Hotel loses 6,000 in room revenue. This is the real consequence of Problem 5.

---

### Scenario D: Company City Ledger Guest — Tax Removal

**Guest:** Ministry of Tourism (company account, tax exempt)
**Room:** 501 (LKR 35,000/night, government rate)
**Billing:** City Ledger to company account
**Tax Exemption:** All government bookings — VAT exempt (not service charge exempt)

#### What Posts During Stay

Night audit posts charges normally (all taxes post first):
- Room: 35,000
- SC 10%: 3,500
- VAT 15% on 38,500: 5,775

Before checkout, front desk applies the tax exemption (TaxRemoval):
- VAT Reversal: (5,775) CR per night × 2 nights = (11,550) CR

| Transaction | Amount | Balance |
|---|---|---|
| Opening March 15 | | 44,275 |
| Room Charge — Night of 15 Mar | 35,000 DR | 79,275 |
| SC 10% | 3,500 DR | 82,775 |
| VAT 15% | 5,775 DR | 88,550 |
| VAT Reversal — Tax Exemption (15 Mar) | 5,775 CR | 82,775 |
| **Closing Balance March 15** | **82,775** | |

**The DayEndSummaryGuestLedger for March 15 shows:**

| Column | Amount |
|---|---|
| Opening Balance | 44,275 |
| Room Revenue | 35,000 |
| Service Charge (in ExtraRev) | 3,500 |
| Tax (in ExtraRev) | 5,775 |
| Tax Removal | −5,775 |
| Settlements | 0 |
| Closing Balance | 82,775 |

At checkout, the Ministry of Tourism's balance is transferred to City Ledger:
The folio balance goes to zero in Guest Ledger.
The same amount appears in City Ledger (Accounts Receivable — Companies).

**GL Journal at Tax Removal:**
```
DR  2300  VAT Payable            5,775    ← Government does not owe this
    CR  1200  Guest Ledger               5,775    ← Guest owes less
```

**GL Journal at City Ledger Transfer (checkout):**
```
DR  1300  City Ledger / AR Companies    82,775
    CR  1200  Guest Ledger                      82,775
```

The Guest Ledger balance falls to zero.
The City Ledger balance rises by 82,775.
Total AR (Guest + City) is unchanged. Money moved between pots.

---

### Scenario E: Group Booking — Multiple Rooms, Master Folio

**Group:** Wedding Party "Perera Group"
**Rooms:** 101, 102, 103, 104 (all at group rate LKR 14,000/night)
**Master Folio:** Room 100 (dummy room — group master)
**Billing:** All room charges to master folio, extras to individual folios

#### How the Group Ledger Looks on March 15

**Master Folio (Room 100 — Group Master):**

| Transaction | Amount | Balance |
|---|---|---|
| Opening (4 rooms × 2 nights = already posted) | | 158,760 |
| Room 101 Night of 15 Mar | 14,000 DR | 172,760 |
| Room 101 SC | 1,400 DR | 174,160 |
| Room 101 VAT | 2,310 DR | 176,470 |
| Room 102 Night of 15 Mar | 14,000 DR | 190,470 |
| Room 102 SC | 1,400 DR | 191,870 |
| Room 102 VAT | 2,310 DR | 194,180 |
| Room 103 Night of 15 Mar | 14,000 DR | 208,180 |
| Room 103 SC | 1,400 DR | 209,580 |
| Room 103 VAT | 2,310 DR | 211,890 |
| Room 104 Night of 15 Mar | 14,000 DR | 225,890 |
| Room 104 SC | 1,400 DR | 227,290 |
| Room 104 VAT | 2,310 DR | 229,600 |
| Advance Deposit Applied | 50,000 CR | 179,600 |
| **Closing Balance March 15 (Master)** | **179,600** | |

**Individual Folio — Room 102 (Mr. Perera Jr. — extras only):**

| Transaction | Amount | Balance |
|---|---|---|
| Opening | | 0 |
| Room Service — Breakfast | 3,500 DR | 3,500 |
| SC on Breakfast | 350 DR | 3,850 |
| VAT on Breakfast | 623 DR | 4,473 |
| Minibar | 1,200 DR | 5,673 |
| SC on Minibar | 120 DR | 5,793 |
| VAT on Minibar | 194 DR | 5,987 |
| **Closing Balance March 15 (Room 102)** | **5,987** | |

**Guest Ledger Report for March 15 — Group View:**

| Folio | Room | Guest | Opening | Charges | Credits | Closing |
|---|---|---|---|---|---|---|
| Master | 100 | Perera Group | 158,760 | 70,840 | 50,000 | 179,600 |
| Individual | 101 | Ms. Perera | 0 | 2,450 | 0 | 2,450 |
| Individual | 102 | Mr. Perera Jr. | 0 | 5,987 | 0 | 5,987 |
| Individual | 103 | Mr. Jayawardena | 0 | 8,100 | 0 | 8,100 |
| Individual | 104 | Ms. Wickrama | 0 | 3,200 | 0 | 3,200 |
| **GROUP TOTAL** | | | **158,760** | **82,577** | **50,000** | **199,337** |

The hotel-wide Guest Ledger total includes ALL these rows — master and individual — as separate open folios.

---

### Scenario F: Advance Deposit Guest — How It Appears

**Guest:** Rajiv Patel
**Booking:** March 15 arrival, paid USD 300 advance at booking (rate was 1 USD = 290)
**LKR Advance Received:** 87,000 (at booking rate)
**Check-in Rate:** 1 USD = 310
**Room Rate:** USD 200/night

#### Before Check-In (March 1 — deposit received)

The advance deposit does NOT go to Guest Ledger.
It goes to the **Advance Deposit Ledger** (a liability account — hotel owes the stay).

GL Journal at deposit receipt:
```
DR  1100  Cash / Bank            87,000
    CR  2100  Advance Deposits Received    87,000
```

Guest Ledger: no entry yet. Rajiv is not in-house.

#### March 15 — Rajiv Checks In

Check-in does two things:
1. Folio is created in Guest Ledger (zero balance)
2. The advance deposit is moved from Advance Deposit Ledger to Guest Ledger as a credit

The USD 300 advance was received at rate 290 (LKR 87,000).
The system applies it at the RECEIPT RATE (IFRS IAS 21 standard) — LKR 87,000.
Even though today's rate is 310, the advance stays at 87,000 LKR as a credit.

After night audit posts March 15 room charge:
- Room: USD 200 × 310 = LKR 62,000
- SC 10%: LKR 6,200
- VAT 15%: LKR 10,230

| Transaction | Amount | Balance |
|---|---|---|
| Advance Deposit Applied | 87,000 CR | −87,000 |
| Room Charge — Night of 15 Mar | 62,000 DR | −25,000 |
| SC | 6,200 DR | −18,800 |
| VAT | 10,230 DR | −8,570 |
| **Closing Balance March 15** | **−8,570** | |

**Closing balance is negative (−8,570).**
This means the hotel OWES the guest money — the deposit more than covers tonight's charges.
This is normal for a first night when the advance was substantial.

As the stay continues, this negative balance will rise toward zero and eventually become positive (guest owes money).

**Guest Ledger Report March 15 — Rajiv Patel:**

| Column | Value |
|---|---|
| Opening Balance | −87,000 (deposit credit) |
| Room Revenue | 62,000 |
| Service Charge | 6,200 |
| VAT | 10,230 |
| Payments / Deposits | −87,000 (already applied at check-in) |
| Closing Balance | **−8,570** |

The GL account 1200 (Guest Ledger) carries a −8,570 for this guest.
The GL account 2100 (Advance Deposits) is now zero for this guest.
GL journal at check-in (deposit transfer):
```
DR  2100  Advance Deposits Received    87,000
    CR  1200  Guest Ledger                     87,000
```

---

### Scenario G: Partial Payment — Balance Remaining

**Guest:** Chen Wei
**Room:** 205 (LKR 20,000/night + taxes)
**Situation on March 15:** Guest pays LKR 50,000 partial payment (cash).
Balance remains open.

Night audit March 15 also posts the room charge.

| Transaction | Amount | Balance |
|---|---|---|
| Opening (from March 14) | | 72,600 |
| Partial Cash Payment received at 16:00 | 50,000 CR | 22,600 |
| Room Charge — Night of 15 Mar | 20,000 DR | 42,600 |
| SC 10% | 2,000 DR | 44,600 |
| VAT 15% on 22,000 | 3,300 DR | 47,900 |
| **Closing Balance March 15** | **47,900** | |

**GL Journal — Payment received:**
```
DR  1100  Cash                   50,000
    CR  1200  Guest Ledger               50,000
```

**GL Journal — Night Audit room charge:**
```
DR  1200  Guest Ledger          25,300
    CR  4100  Room Revenue               20,000
    CR  4200  Service Charge Revenue      2,000
    CR  2300  VAT Payable                 3,300
```

Guest Ledger report shows Chen Wei at 47,900. He is still in-house. The tab continues.

---

### Scenario H: Full Checkout on March 15

**Guest:** Mohammed Al-Farsi
**Room:** 301
**Checkout:** March 15, 11:00
**Balance at checkout:** 48,600

Guest pays by credit card. Folio closes.

What happens in Guest Ledger:

| Transaction | Amount | Balance |
|---|---|---|
| Opening | | 48,600 |
| Credit Card Payment — Full | 48,600 CR | 0 |
| **Closing Balance March 15** | **0** | |

After checkout, Room 301 guest no longer appears in the CURRENT Guest Ledger.
But in the March 15 DATE REPORT, Room 301 shows with its activity including the final payment.

The DayEndSummaryGuestLedger for March 15 shows Room 301 row with:
- Opening: 48,600
- Settlements: −48,600
- Closing: 0

GL Journal at checkout payment:
```
DR  1500  Credit Card Receivable    48,600
    CR  1200  Guest Ledger                  48,600
```

The Guest Ledger is now zero for this guest. The money moved to Credit Card Receivable
(waiting for the bank to settle).

---

## Part 5: The Hotel-Wide Guest Ledger Report for March 15 (All Guests Combined)

After day end completes for March 15, the Front Office Manager opens:
**Guest Ledger Report → Select Date: March 15**

**Header section:**
```
GUEST LEDGER — BUSINESS DATE: MARCH 15, 2026
Property: Scienter Grand Hotel
Night Audit Completed: March 16, 00:47
```

**Summary row (DayEndSummaryGuestLedger level):**

| Column | Amount (LKR) |
|---|---|
| **Opening Balance (from March 14 close)** | **482,350** |
| + Room Revenue | 190,000 |
| + F&B | 47,835 |
| + Extra Revenue (Spa, Minibar, etc.) | 22,400 |
| − Rebates | −2,000 |
| − Discounts | −5,000 |
| − Tax Removal (VAT exemptions) | −11,550 |
| − Deposits Applied | −87,000 |
| − Settlements (payments & checkout) | −48,600 |
| **Closing Balance (end of March 15)** | **588,435** |

**This 588,435 = balance of GL Account 1200 at end of March 15.**

If the GL trial balance for March 15 shows Account 1200 at 588,435 — the books reconcile.
If the GL shows anything different — there is a break to investigate.

**Per-guest detail (each row in the report):**

| Room | Guest | Open | RoomRev | FnB | Extra | Rebate | TaxRmv | Deposit | Settlement | Close |
|---|---|---|---|---|---|---|---|---|---|---|
| 101 | John Smith | 41,492 | 25,000 | 5,987 | 5,000 | −2,000 | 0 | 0 | 0 | 75,479 |
| 100 | Perera Group | 158,760 | 56,000 | 0 | 0 | 0 | 0 | −50,000 | 0 | 164,760 |
| 101–104 | Perera Indiv. | 0 | 0 | 19,737 | 0 | 0 | 0 | 0 | 0 | 19,737 |
| 205 | Chen Wei | 72,600 | 25,300 | 0 | 0 | 0 | 0 | 0 | −50,000 | 47,900 |
| 302 | Ahmed Hassan | 101,430 | 58,822 | 0 | 0 | 0 | 0 | 0 | 0 | 160,252 |
| 401 | Sarah Kim | 32,580 | 25,300 | 0 | 0 | 0 | 0 | 0 | 0 | 57,880 |
| 205 | Rajiv Patel | −87,000 | 78,430 | 0 | 0 | 0 | 0 | 0 | 0 | −8,570 |
| 501 | Ministry Tourism | 44,275 | 44,275 | 0 | 0 | 0 | −11,550 | 0 | 0 | 77,000 |
| 301 | Al-Farsi | 48,600 | 0 | 0 | 0 | 0 | 0 | 0 | −48,600 | 0 |
| **TOTAL** | | **412,737** | **313,134** | **25,724** | **5,000** | **−2,000** | **−11,550** | **−50,000** | **−98,600** | **594,445** |

*(Numbers shown are illustrative — exact totals depend on all guests on that night)*

---

## Part 6: The General Ledger Side on March 15

On the same night, the GL receives these journal entries (in aggregate):

**From Night Audit — Room Revenue:**
```
DR  1200  Guest Ledger           190,000
    CR  4100  Room Revenue                190,000
```

**From Night Audit — Service Charges:**
```
DR  1200  Guest Ledger            19,000
    CR  4200  Service Charge Revenue       19,000
```

**From Night Audit — VAT:**
```
DR  1200  Guest Ledger            31,350
    CR  2300  VAT Payable                  31,350
```

**From Extra Postings — F&B (POS charges):**
```
DR  1200  Guest Ledger            47,835
    CR  4300  F&B Revenue                  47,835
    (taxes included proportionally in DR above)
```

**From Tax Removal (Ministry of Tourism):**
```
DR  2300  VAT Payable             11,550
    CR  1200  Guest Ledger                 11,550
```

**From Payments Received:**
```
DR  1100  Cash                    50,000   (Chen Wei partial)
DR  1500  Credit Card Receivable  48,600   (Al-Farsi checkout)
    CR  1200  Guest Ledger                 98,600
```

**From Advance Deposit Transfer (Rajiv Patel check-in):**
```
DR  2100  Advance Deposits        87,000
    CR  1200  Guest Ledger                 87,000
```

**Net movement in Account 1200 for March 15:**

| | Amount |
|---|---|
| Opening balance | 482,350 |
| + All charges posted (DR) | 288,185 |
| − All credits (CR: payments, deposits, tax removal) | 176,090 |
| **Closing balance** | **594,445** |

**594,445 = sum of all open folio closing balances = Guest Ledger Control Account balance.**

The General Ledger, the Night Audit snapshot, and the Front Office Report all show the same number. This is a balanced set of books.

---

## Part 7: What "Selecting a Date" Actually Means

When you select March 15 in the Guest Ledger report six months later (on September 10):

You are not running a live query. You are reading the frozen snapshot.

The system reads the DayEndSummaryGuestLedger rows where `BusinessDate = March 15`.
Those rows were written once, when night audit completed for March 15. They never change.

This is why the snapshot matters. If there is no snapshot (DayEndSummaryGuestLedger not written, or written incorrectly), selecting March 15 in September shows wrong or empty data.

The frozen snapshot also means: if someone corrected a posting on March 16 for a March 15 charge (posted a reversal + correction on the current date), the March 15 snapshot does not change. The correction appears on March 16. The March 15 report is immutable history.

This is correct accounting. An auditor reading March 15 gets the true picture of what was in the hotel's books at the close of March 15, not what someone corrected later.

---

## Summary: The Three Things the Guest Ledger Is

| Perspective | What it is |
|---|---|
| **Hotel Accounting** | The running tab for all in-house guests — money the hotel is owed right now |
| **General Ledger** | Account 1200 — Asset (AR Transient) — control account, must equal sum of all open folio balances |
| **Front Office Report** | Per-guest, per-date breakdown of every charge, credit, and movement — frozen snapshot at each business date close |

All three see the same money. Just at different levels of detail.

---

*File: 33_Guest_Ledger_In_General_Ledger_And_Front_Office_Complete_Examples.md*
*Created: 2026-03-16*
*Project: Scienter Hotel ERP — Conceptual Guide*
*Scope: Guest Ledger from first principles — accounting, GL, and Front Office perspective*
