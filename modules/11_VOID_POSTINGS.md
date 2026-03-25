# Module 11 — Void Postings
**Revenue Type:** Void Postings (Reversed Charges)
**Source Tables:** ExtraPostingDetails (IsVoided or deleted rows), FolioDetails
**Rules:** RULE-EP-003
**Status:** Rules Defined | PRD Written | Dev: Pending

---

## 1. WHAT IS A VOID POSTING?

A void posting is the **cancellation of a previously posted charge**.
When a charge is voided:
- The original charge is nullified
- The net effect must be zero (original + reversal = 0)
- An audit trail must exist showing what was voided, when, and by whom

Common void scenarios:
- Wrong item posted by mistake (wrong room, wrong amount)
- Duplicate posting (same charge posted twice)
- Wrong charge code used (F&B posted as room revenue)
- Manager authorized void after guest complaint

---

## 2. CURRENT SYSTEM PROCESS (How It Works Today)

```
Step 1 — Void Requested
  Manager approves void of a posted charge.

Step 2 — Void Executed (PROBLEM)
  ExtraPostingDetails row is PHYSICALLY DELETED (ISSUE-003)
  → No IsVoided column
  → No audit trail: who voided, when, why
  → Workaround: Some voided items moved to Admin_ExtraPostingIssues

Step 3 — Alternative (Some Cases)
  In some scenarios (partially fixed), a REVERSAL entry is posted instead:
  New ExtraPostingDetails row:
    DRCR          = opposite of original (D→C or C→D)
    ChargeAmount  = same amount as original
    Remarks       = "Void of [original reference]"
  → Net effect = 0 (original charge + reversal = zero)

Step 4 — FolioWisePostingBreakUp Impact
  If the voided posting was a room charge, the BreakUp may still show the
  old amount because BreakUp recalculates from FolioDetails (ISSUE-001).
  → If void happens AFTER BreakUp was calculated, BreakUp is stale
```

---

## 3. IDENTIFIED ISSUES (Current System)

| Issue ID | Severity | Description |
|----------|----------|-------------|
| ISSUE-003 | HIGH | Hard delete for voids — no IsVoided flag, no audit trail |
| ISSUE-001 | CRITICAL | If void happens after BreakUp calculation, BreakUp row is stale |

---

## 4. CORRECT PROCESS (What the New System Will Do)

### 4.1 Detecting Voids

The system must handle two void patterns because the DB has both:

**Pattern A — Soft Delete (after schema fix):**
```
ExtraPostingDetails.IsVoided = 1
→ Row exists but is flagged as voided
→ System excludes from revenue calculation
→ Checks for matching reversal entry
```

**Pattern B — Hard Delete (historical data before schema fix):**
```
Row no longer exists in table
→ System detects via: FolioWisePostingBreakUp shows revenue
  but no matching ExtraPostingDetails row exists to explain it
→ OR Admin_ExtraPostingIssues has an entry for this posting
→ System flags as potential voided posting (cannot confirm without audit log)
```

### 4.2 Validation Rules Applied

```
RULE-EP-003: Voided posting must have matching reversal
  Pattern A (soft delete):
    → Find ExtraPostingDetails WHERE IsVoided = 1
    → Look for reversal: same ChargeCodeId, same FolioHeaderId,
      DRCR opposite, same amount, posted on same or next day
    → If no reversal: FLAG UnbalancedVoid, Severity=HIGH

  Pattern B (hard delete):
    → Cannot directly detect (row is gone)
    → Indirect detection: compare BreakUp revenue to sum of FolioDetails
      If BreakUp > FolioDetails: revenue was posted then deleted
    → FLAG with description: "Possible deleted posting — BreakUp revenue exceeds FolioDetails sum"

  When reversal EXISTS:
    → Both original and reversal cancel out (net = 0)
    → Neither is written to GL_Entries as active revenue
    → GL_Corrections: VoidPairBalanced (informational)
```

### 4.3 Effect on Running Balance

```
Correctly voided posting (original + reversal):
  Net effect = 0 → does not affect guest balance

Unbalanced void (original deleted, no reversal):
  This revenue was posted in BreakUp but the detail row is gone
  → BreakUp still shows the amount
  → GL_Entry will use BreakUp amount (treating it as valid)
  → Issue is FLAGGED for human review
  → Human must confirm: was this correctly voided (and BreakUp needs recalculation)?
                        or was this an incorrect deletion?
```

### 4.4 Writing Void Results to Guest Ledger

```
Scenario A — Balanced void (original + reversal both present):
  → Neither row written as GL_Entry
  → One GL_Corrections record: VoidPairBalanced

Scenario B — Unbalanced void:
  → Original posting written as GL_Entry (from BreakUp value)
  → GL_IssueLog: UnbalancedVoid
  → Processing continues — balance includes the voided amount until human resolves
```

---

## 5. ACCEPTANCE CRITERIA

### E-VP-01: Detect soft-deleted (IsVoided=1) postings
- Exclude from active revenue calculation
- Check for matching reversal

### E-VP-02: Detect unbalanced voids
- Void without reversal → GL_IssueLog: UnbalancedVoid, Severity=HIGH

### E-VP-03: Detect possible hard-deleted postings
- BreakUp revenue > sum of FolioDetails for same folio+date → FLAG

### E-VP-04: Balanced void pair — confirm and log
- Original + reversal = 0 → GL_Corrections: VoidPairBalanced

### E-VP-05: Apply admin corrections from Admin_ExtraPostingIssues
- Admin corrections for voided entries → AUTO-CORRECT (Module 03)

---

## 6. OPEN QUESTIONS

| # | Question | Owner |
|---|----------|-------|
| OQ-VP-01 | Has the IsVoided column been added to ExtraPostingDetails yet? If not, when? | Dev investigation |
| OQ-VP-02 | Is there any log table for deletions from ExtraPostingDetails (trigger-based logging)? | Dev investigation |
| OQ-VP-03 | When a void is posted as a reversal entry, is the original row's ID stored in the reversal's Remarks or a specific column? | Dev investigation |

---

## 7. RELATED FILES

| File | Purpose |
|------|---------|
| [ISSUES_ANALYSIS.md](../ISSUES_ANALYSIS.md) | ISSUE-003 |
| [PROCESSING_RULES.md](../rules/PROCESSING_RULES.md) | RULE-EP-003 |
| [03_EXTRA_POSTINGS.md](03_EXTRA_POSTINGS.md) | Void handling within extra postings pipeline |
