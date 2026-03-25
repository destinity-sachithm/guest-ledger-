# GL Correction Logic — When Issues Are Found
**Version:** 1.0 | Date: 2026-03-24
**Author:** BA Agent

---

## WHEN TO GENERATE GL CORRECTIONS

When the POS investigation finds an issue, the system should suggest the correct GL action:

---

### SCENARIO 1: Voided in FO but POS still active
**Diagnosis:** "Voided in FO but still active in POS — POS void sync issue"
**What happened:** Bill was transferred to room, then voided in FO, but POS never got the void signal
**GL Impact:** Revenue was removed from FO/Guest Ledger, but POS still shows the sale
**Correction needed:**
- **POS side:** Void the bill in POS (sync issue — POS team must void manually)
- **GL side:** If GL already posted the revenue (from night audit before void), need a **GL REVERSAL** entry
- **Message to user:** "GL Reversal needed: Reverse revenue of {Amount} for order {OrderNo}. POS bill must also be voided manually."

```
GL Entry:
  DR: Revenue Account (reverse the original credit)     {Amount}
  CR: Guest Ledger / In-House Account (reverse debit)   {Amount}
  Narration: "Reversal - POS bill {OrderNo} voided in FO, POS sync pending"
```

---

### SCENARIO 2: Exists in POS but never posted to FO (Missing in FO)
**Diagnosis:** "POS bill exists and is active, but never posted to FO — Bill To Room failed"
**What happened:** POS posted bill to room but FO never received it (transfer failed)
**GL Impact:** Revenue exists in POS but not in Guest Ledger — guest not charged
**Correction needed:**
- **FO side:** Post the extra charge to the reservation manually
- **GL side:** Revenue should be **ADDED** to GL when FO posting is done
- **Message to user:** "Missing FO posting: Post charge of {Amount} from POS bill {OrderNo} to reservation. Guest was not charged for this bill."

---

### SCENARIO 3: Exists in FO but not in POS (Missing in POS)
**Diagnosis:** "FO has posting but POS has no Bill To Room record — manual posting or POS data missing"
**What happened:** Charge was posted to FO manually (not via POS Bill To Room), or POS data was purged
**GL Impact:** Revenue is in Guest Ledger, POS may not have the corresponding sale
**Correction needed:**
- **Verify:** Was this a manual posting? Check who created it (UserId)
- **If legitimate:** No GL correction needed — revenue is correct in FO
- **If error:** Void the FO posting, which will generate a GL reversal
- **Message to user:** "FO posting exists without POS source. Verify if this is a manual charge. If error, void the posting."

---

### SCENARIO 4: Amount mismatch between POS and FO
**Diagnosis:** "Amount mismatch: POS={X}, FO={Y}"
**What happened:** Bill amount was modified after transfer, or partial void occurred
**GL Impact:** GL has wrong revenue amount
**Correction needed:**
- **If POS > FO:** FO under-charged. Need to post the difference.
- **If FO > POS:** FO over-charged. Need to reverse the difference.
- **Message to user:** "Amount difference of {Diff}. POS shows {PosAmt}, FO shows {FoAmt}. Adjust FO posting by {Diff}."

```
If POS > FO (under-charged):
  GL Entry:
    DR: Guest Ledger / In-House Account   {Diff}
    CR: Revenue Account                    {Diff}
    Narration: "Correction - POS bill {OrderNo} under-posted to FO by {Diff}"

If FO > POS (over-charged):
  GL Entry:
    DR: Revenue Account                    {Diff}
    CR: Guest Ledger / In-House Account    {Diff}
    Narration: "Correction - POS bill {OrderNo} over-posted to FO by {Diff}"
```

---

### SCENARIO 5: Voided in both FO and POS — OK
**Diagnosis:** "Voided in both FO and POS — OK, no action needed"
**Correction needed:** None — both systems agree
**Message to user:** "No action needed. Both FO and POS agree this bill was voided."

---

## CORRECTION DISPLAY FORMAT

For each issue, show:

```
┌─────────────────────────────────────────────────┐
│ ⚠ GL Correction Suggested                       │
│                                                  │
│ Order: S04569                                    │
│ Amount: 2,063.49                                 │
│ Type: GL REVERSAL                                │
│                                                  │
│ Action Required:                                 │
│ 1. Reverse GL revenue of 2,063.49                │
│ 2. Void POS bill S04569 manually                 │
│                                                  │
│ Narration: "Reversal - POS bill S04569           │
│ voided in FO, POS sync pending"                  │
└─────────────────────────────────────────────────┘
```

---

## FUTURE: AUTO-GENERATE GL ENTRIES

In a later phase, the system can:
1. Generate the correction entry automatically
2. Insert into a staging table (GL_CorrectionEntries)
3. User reviews and approves
4. Approved entries posted to eFinancials_Accounting

For now: **display the suggestion only** — user acts manually.
