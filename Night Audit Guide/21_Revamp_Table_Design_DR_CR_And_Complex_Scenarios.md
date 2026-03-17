# 21 — Revamp: Correct DR/CR Table Design + Every Complex Scenario

> Problem: Current system does not use DR/CR correctly in Folio and Posting tables.
> This file: What tables to build, how to handle every complex scenario, how to show folio.

---

## The Core Problem With the Current Design

```
CURRENT SYSTEM (wrong approach):
─────────────────────────────────────────────────────────────────────────────
FolioChargers stores:
  ChargeAmount = 8,500     DRCR = 'D'   ← just a label, not enforced
  ChargeAmount = -10,000   DRCR = 'C'   ← sometimes negative amount used
  ChargeAmount = 10,000    DRCR = 'C'   ← sometimes positive with DRCR flag

  There is NO consistent rule. The balance is calculated by:
    SUM(CASE WHEN DRCR='D' THEN Amount ELSE -Amount END)
  ...but only IF amount is always stored positive.
  If some amounts are stored negative, this formula is wrong.

  Transfers: done by a SP that copies/moves rows — no linked pair
  Voids: sometimes delete the row, sometimes mark IsVoid=1
  Edits: UPDATE the existing row — destroys the audit trail

CORRECT APPROACH (what we need to revamp to):
─────────────────────────────────────────────────────────────────────────────
  RULE 1: Amount is ALWAYS stored as POSITIVE
  RULE 2: Direction is ALWAYS stored in DRCR column ('D' or 'C')
  RULE 3: Balance = SUM(CASE WHEN DRCR='D' THEN Amount ELSE -Amount END)
  RULE 4: NEVER delete a transaction — always reverse with an opposite entry
  RULE 5: NEVER edit an amount — void + repost
  RULE 6: Transfers = two linked rows, always opposite DRCR, always same amount
```

---

## The Correct Table Design (Revamped)

### Table 1: FolioHeader (one per billing account)

```sql
CREATE TABLE FolioHeader (
    FolioHeaderId       BIGINT          NOT NULL PRIMARY KEY,
    PropertyId          INT             NOT NULL,
    ReservationId       BIGINT          NOT NULL,
    RoomId              INT             NOT NULL,
    OriginalRoomId      INT             NOT NULL,  -- room at check-in time
    FolioNo             INT             NOT NULL,  -- 1, 2, 3... per reservation
    FolioCompanyName    NVARCHAR(200)   NULL,
    FolioGuestName      NVARCHAR(200)   NULL,
    FolioAddress        NVARCHAR(500)   NULL,
    InvoiceNo           NVARCHAR(50)    NULL,      -- set when settled
    Status              CHAR(1)         NOT NULL DEFAULT 'O',
    --   O = Open
    --   S = Settled (invoice generated)
    --   V = Voided
    IsLocked            BIT             NOT NULL DEFAULT 0,
    CreatedUserId       INT             NOT NULL,
    CreatedOn           DATETIME        NOT NULL DEFAULT GETDATE()
);
```

### Table 2: FolioTransaction (the main ledger — replaces FolioChargers)

```sql
CREATE TABLE FolioTransaction (
    FolioTransactionId      BIGINT          NOT NULL PRIMARY KEY,
    FolioHeaderId           BIGINT          NOT NULL,
    PropertyId              INT             NOT NULL,

    -- What the transaction is
    PostingTypeId           INT             NOT NULL,   -- Room/FnB/Payment/Tax/etc
    ChargeCodeId            INT             NOT NULL,
    ChargeCodeCategory      CHAR(1)         NOT NULL,
    --   R = Room Revenue
    --   F = F&B / Restaurant
    --   O = Other / Extra
    --   T = Tax
    --   P = Payment (Cash/Card)
    --   A = Advance Deposit
    --   X = Transfer (internal movement)
    --   N = Night Audit System posting
    --   J = Adjustment / Rebate
    --   M = Tax Removal

    -- The amount — ALWAYS POSITIVE, direction in DRCR
    DRCR                    CHAR(1)         NOT NULL,   -- 'D' = Debit, 'C' = Credit
    Amount                  DECIMAL(18,4)   NOT NULL,   -- always >= 0
    BaseAmount              DECIMAL(18,4)   NOT NULL,   -- in property base currency
    CurrencyId              INT             NOT NULL,
    ConversionRate          DECIMAL(18,6)   NOT NULL DEFAULT 1,

    -- When
    BusinessDate            DATE            NOT NULL,   -- hotel business date
    ChargeDate              DATE            NOT NULL,   -- actual calendar date
    PostedOn                DATETIME        NOT NULL DEFAULT GETDATE(),

    -- Description
    Narration               NVARCHAR(500)   NOT NULL DEFAULT '',
    Remarks                 NVARCHAR(500)   NULL,

    -- Linking (the key fields for complex scenarios)
    LinkedTransactionId     BIGINT          NULL,
    --   For TRANSFERS: links the Transfer-OUT to its Transfer-IN pair (and vice versa)
    --   Both rows point to each other

    ParentTransactionId     BIGINT          NULL,
    --   For VOIDS/REVERSALS: points to the original transaction being reversed
    --   For TAX REMOVAL: points to the original tax transaction

    RootTransactionId       BIGINT          NULL,
    --   Always points to the very first transaction in a chain
    --   Void of a void: ParentId = void row, RootId = original row

    -- Status
    IsVoided                BIT             NOT NULL DEFAULT 0,
    VoidedByUserId          INT             NULL,
    VoidedOn                DATETIME        NULL,
    VoidReason              NVARCHAR(500)   NULL,

    -- Who posted
    UserId                  INT             NOT NULL,

    CONSTRAINT FK_FT_FolioHeader FOREIGN KEY (FolioHeaderId) REFERENCES FolioHeader(FolioHeaderId),
    CONSTRAINT CK_DRCR CHECK (DRCR IN ('D','C')),
    CONSTRAINT CK_Amount CHECK (Amount >= 0)
);
```

### Table 3: FolioTransactionTax (tax breakdown per charge)

```sql
CREATE TABLE FolioTransactionTax (
    Id                      BIGINT          NOT NULL PRIMARY KEY IDENTITY,
    FolioTransactionId      BIGINT          NOT NULL,   -- the charge this tax belongs to
    PropertyId              INT             NOT NULL,
    TaxTypeId               INT             NOT NULL,
    TaxTypeName             NVARCHAR(100)   NOT NULL,
    TaxRate                 DECIMAL(8,4)    NOT NULL,
    TaxAmount               DECIMAL(18,4)   NOT NULL,   -- always positive
    BaseAmount              DECIMAL(18,4)   NOT NULL,
    DRCR                    CHAR(1)         NOT NULL,   -- same as parent transaction
    BusinessDate            DATE            NOT NULL,

    CONSTRAINT FK_FTT_FolioTransaction FOREIGN KEY (FolioTransactionId)
        REFERENCES FolioTransaction(FolioTransactionId)
);
```

### Table 4: FolioBalance (pre-calculated current balance)

```sql
CREATE TABLE FolioBalance (
    FolioHeaderId       BIGINT          NOT NULL PRIMARY KEY,
    PropertyId          INT             NOT NULL,
    CurrentBalance      DECIMAL(18,2)   NOT NULL DEFAULT 0,
    -- Positive = guest owes hotel
    -- Negative = hotel owes guest (credit position)
    LastTransactionId   BIGINT          NULL,
    LastUpdatedOn       DATETIME        NOT NULL DEFAULT GETDATE(),

    CONSTRAINT FK_FB_FolioHeader FOREIGN KEY (FolioHeaderId)
        REFERENCES FolioHeader(FolioHeaderId)
);
-- Updated on every INSERT/Void to FolioTransaction
-- Rule: CurrentBalance = SUM(CASE DRCR='D' THEN Amount ELSE -Amount END) WHERE IsVoided=0
```

### Table 5: FolioNightlySnapshot (frozen nightly history)

```sql
CREATE TABLE FolioNightlySnapshot (
    FolioHeaderId       BIGINT          NOT NULL,
    PropertyId          INT             NOT NULL,
    BusinessDate        DATE            NOT NULL,
    OpeningBalance      DECIMAL(18,2)   NOT NULL DEFAULT 0,
    RoomRevenue         DECIMAL(18,2)   NOT NULL DEFAULT 0,
    FBRevenue           DECIMAL(18,2)   NOT NULL DEFAULT 0,
    OtherRevenue        DECIMAL(18,2)   NOT NULL DEFAULT 0,
    TaxCharged          DECIMAL(18,2)   NOT NULL DEFAULT 0,
    Payments            DECIMAL(18,2)   NOT NULL DEFAULT 0,
    ClosingBalance      DECIMAL(18,2)   NOT NULL DEFAULT 0,
    CreatedOn           DATETIME        NOT NULL DEFAULT GETDATE(),

    CONSTRAINT PK_FNS PRIMARY KEY (FolioHeaderId, BusinessDate)
);
-- Written ONCE per folio per night by Night Audit
-- Never updated after writing — frozen history
```

---

## The Balance Formula — The One Rule Everything Depends On

```sql
-- LIVE BALANCE (accurate, used for folio display):
SELECT
    SUM(CASE WHEN DRCR = 'D' THEN Amount ELSE -Amount END) AS CurrentBalance
FROM FolioTransaction
WHERE FolioHeaderId = @FolioHeaderId
  AND IsVoided = 0

-- RUNNING BALANCE PER ROW (for folio statement display):
SELECT
    FolioTransactionId,
    BusinessDate,
    Narration,
    CASE WHEN DRCR = 'D' THEN Amount ELSE 0 END     AS Debit,
    CASE WHEN DRCR = 'C' THEN Amount ELSE 0 END     AS Credit,
    SUM(CASE WHEN DRCR='D' THEN Amount ELSE -Amount END)
        OVER (ORDER BY BusinessDate ASC, FolioTransactionId ASC
              ROWS UNBOUNDED PRECEDING)              AS RunningBalance
FROM FolioTransaction
WHERE FolioHeaderId = @FolioHeaderId
  AND IsVoided = 0
ORDER BY BusinessDate, FolioTransactionId
```

---

## Complex Scenario 1: Room Transfer (Guest Moves Rooms)

Guest moves from Room 101 to Room 210 mid-stay.

```
What happens to the FOLIO:
  Option A (simple): FolioHeader.RoomId is updated to 210. All future charges go to Room 210.
                     Historical charges stay on the same FolioHeader.
                     The folio moves WITH the guest.

  Option B (split):  Old FolioHeader stays on Room 101 (historical).
                     New FolioHeader created for Room 210 (future).
                     Guest has TWO folios — can pay separately.

MOST SYSTEMS USE OPTION A. Your system likely does too.
```

**SP: RoomTransfer_Execute**

```sql
CREATE PROCEDURE RoomTransfer_Execute
    @ReservationId      BIGINT,
    @OldRoomId          INT,
    @NewRoomId          INT,
    @UserId             INT,
    @PropertyId         INT
AS
BEGIN
    -- Step 1: Get the active FolioHeader for this reservation
    DECLARE @FolioHeaderId BIGINT
    SELECT @FolioHeaderId = FolioHeaderId
    FROM FolioHeader
    WHERE ReservationId = @ReservationId
      AND Status = 'O'
      AND PropertyId = @PropertyId

    -- Step 2: Update FolioHeader to new room
    UPDATE FolioHeader
    SET RoomId = @NewRoomId
    WHERE FolioHeaderId = @FolioHeaderId

    -- Step 3: Update Reservation room assignment
    UPDATE Reservations
    SET RoomId = @NewRoomId
    WHERE Id = @ReservationId

    -- Step 4: Log the room change (audit trail)
    INSERT INTO RoomChangeLog (ReservationId, OldRoomId, NewRoomId, ChangedByUserId, ChangedOn)
    VALUES (@ReservationId, @OldRoomId, @NewRoomId, @UserId, GETDATE())

    -- NOTE: FolioTransaction rows are NOT touched.
    -- They still show BusinessDate they were posted — that is correct.
    -- The folio will show all charges regardless of which room they were posted on.
END
```

**Folio display after room transfer:**
```
FOLIO — Guest: Arjun Mendis

Date        Description              Debit    Credit   Balance
──────────────────────────────────────────────────────────────
09-Mar-26   Room Charge (Rm 101)     8,500             8,500
10-Mar-26   Room Charge (Rm 101)     8,500            17,000
10-Mar-26   Dinner - Restaurant      3,200            20,200
            [Room changed to 210 on 11-Mar]
11-Mar-26   Room Charge (Rm 210)     8,500            28,700
12-Mar-26   Room Charge (Rm 210)     8,500            37,200
──────────────────────────────────────────────────────────────
CURRENT BALANCE:                                      37,200
```

---

## Complex Scenario 2: Charge Transfer (Folio-to-Folio Transfer)

Dinner charge on Room 101 (Arjun) is transferred to Room 201 (Anoma).
Amount: LKR 3,200

```
TWO rows are inserted — one on each folio. They are LINKED.

Row A (Room 101 — Arjun):
  FolioHeaderId = 101's folio
  DRCR = 'C'                ← CREDIT — reduces Arjun's balance
  Amount = 3,200
  ChargeCodeCategory = 'X'  ← Transfer
  Narration = 'Transfer OUT → Room 201 | Dinner [Ref: FT#4421]'
  LinkedTransactionId = Row B's Id

Row B (Room 201 — Anoma):
  FolioHeaderId = 201's folio
  DRCR = 'D'                ← DEBIT — increases Anoma's balance
  Amount = 3,200
  ChargeCodeCategory = 'X'  ← Transfer
  Narration = 'Transfer IN ← Room 101 | Dinner [Ref: FT#4421]'
  LinkedTransactionId = Row A's Id
```

**SP: ChargeTransfer_Execute**

```sql
CREATE PROCEDURE ChargeTransfer_Execute
    @SourceFolioTransactionId   BIGINT,   -- the original charge to transfer
    @TargetFolioHeaderId        BIGINT,   -- destination folio
    @UserId                     INT,
    @PropertyId                 INT
AS
BEGIN
    BEGIN TRANSACTION

    -- Get original transaction details
    DECLARE @Amount         DECIMAL(18,4)
    DECLARE @ChargeCodeId   INT
    DECLARE @PostingTypeId  INT
    DECLARE @Narration      NVARCHAR(500)
    DECLARE @BusinessDate   DATE
    DECLARE @SourceFolioId  BIGINT

    SELECT
        @Amount         = Amount,
        @ChargeCodeId   = ChargeCodeId,
        @PostingTypeId  = PostingTypeId,
        @Narration      = Narration,
        @BusinessDate   = BusinessDate,
        @SourceFolioId  = FolioHeaderId
    FROM FolioTransaction
    WHERE FolioTransactionId = @SourceFolioTransactionId
      AND IsVoided = 0

    -- Generate IDs for the two new transfer rows
    DECLARE @TransferOutId  BIGINT = NEXT VALUE FOR FolioTransactionSeq
    DECLARE @TransferInId   BIGINT = NEXT VALUE FOR FolioTransactionSeq

    -- Insert Transfer OUT on source folio (Credit — reduces balance)
    INSERT INTO FolioTransaction (
        FolioTransactionId, FolioHeaderId, PropertyId,
        PostingTypeId, ChargeCodeId, ChargeCodeCategory,
        DRCR, Amount, BaseAmount, CurrencyId, ConversionRate,
        BusinessDate, ChargeDate, PostedOn, Narration,
        LinkedTransactionId, ParentTransactionId, RootTransactionId,
        IsVoided, UserId
    ) VALUES (
        @TransferOutId, @SourceFolioId, @PropertyId,
        @PostingTypeId, @ChargeCodeId, 'X',
        'C', @Amount, @Amount, 1, 1,
        @BusinessDate, GETDATE(), GETDATE(),
        'Transfer OUT → Folio [' + CAST(@TargetFolioHeaderId AS NVARCHAR) + '] | ' + @Narration,
        @TransferInId,          -- linked to its pair
        @SourceFolioTransactionId,  -- parent = original charge
        @SourceFolioTransactionId,  -- root = original charge
        0, @UserId
    )

    -- Insert Transfer IN on target folio (Debit — increases balance)
    INSERT INTO FolioTransaction (
        FolioTransactionId, FolioHeaderId, PropertyId,
        PostingTypeId, ChargeCodeId, ChargeCodeCategory,
        DRCR, Amount, BaseAmount, CurrencyId, ConversionRate,
        BusinessDate, ChargeDate, PostedOn, Narration,
        LinkedTransactionId, ParentTransactionId, RootTransactionId,
        IsVoided, UserId
    ) VALUES (
        @TransferInId, @TargetFolioHeaderId, @PropertyId,
        @PostingTypeId, @ChargeCodeId, 'X',
        'D', @Amount, @Amount, 1, 1,
        @BusinessDate, GETDATE(), GETDATE(),
        'Transfer IN ← Folio [' + CAST(@SourceFolioId AS NVARCHAR) + '] | ' + @Narration,
        @TransferOutId,             -- linked to its pair
        @SourceFolioTransactionId,  -- parent = original charge
        @SourceFolioTransactionId,  -- root = original charge
        0, @UserId
    )

    -- Update pre-calculated balances
    UPDATE FolioBalance SET CurrentBalance = CurrentBalance - @Amount
    WHERE FolioHeaderId = @SourceFolioId

    UPDATE FolioBalance SET CurrentBalance = CurrentBalance + @Amount
    WHERE FolioHeaderId = @TargetFolioHeaderId

    COMMIT TRANSACTION
END
```

**Folio display after transfer:**

```
Room 101 — Arjun Mendis:
Date        Description                        Debit    Credit   Balance
───────────────────────────────────────────────────────────────────────
12-Mar-26   Room Charge                        8,500             8,500
12-Mar-26   Dinner - Main Restaurant           3,200            11,700
12-Mar-26   Transfer OUT → Room 201 (Anoma)              3,200   8,500
            [Original: Dinner - Main Restaurant]
───────────────────────────────────────────────────────────────────────
BALANCE:                                                          8,500

Room 201 — Anoma Wickrama:
Date        Description                        Debit    Credit   Balance
───────────────────────────────────────────────────────────────────────
12-Mar-26   Room Charge                        8,500             8,500
12-Mar-26   Transfer IN ← Room 101 (Arjun)    3,200            11,700
            [Original: Dinner - Main Restaurant]
───────────────────────────────────────────────────────────────────────
BALANCE:                                                         11,700
```

**How to TRACE the transfer:**
```sql
-- Find what was transferred and where it went
SELECT
    ft.FolioTransactionId,
    fh.RoomId,
    ft.DRCR,
    ft.Amount,
    ft.Narration,
    ft.LinkedTransactionId,
    ft.ParentTransactionId
FROM FolioTransaction ft
JOIN FolioHeader fh ON fh.FolioHeaderId = ft.FolioHeaderId
WHERE ft.RootTransactionId = @OriginalDinnerChargeId

-- Returns 3 rows:
-- Row 1: Original dinner charge (DR 3,200, Room 101)
-- Row 2: Transfer OUT (CR 3,200, Room 101) ← LinkedId = Row 3
-- Row 3: Transfer IN  (DR 3,200, Room 201) ← LinkedId = Row 2
```

---

## Complex Scenario 3: Night Charge Posting (Room Rate)

Night audit posts room rate for every in-house guest.

**SP: NightAudit_PostRoomCharges**

```sql
-- For EACH in-house reservation on @BusinessDate:

-- Step 1: Post the base room charge (DEBIT on guest folio)
INSERT INTO FolioTransaction (
    FolioTransactionId, FolioHeaderId, PropertyId,
    PostingTypeId, ChargeCodeId, ChargeCodeCategory,
    DRCR, Amount, BaseAmount, CurrencyId, ConversionRate,
    BusinessDate, ChargeDate, Narration,
    IsVoided, UserId
) VALUES (
    @NewTransId, @FolioHeaderId, @PropertyId,
    @RoomChargePostingTypeId, @RoomChargeCodeId, 'R',
    'D', @RoomRateNetAmount, @RoomRateBaseAmount, @CurrencyId, @Rate,
    @BusinessDate, @BusinessDate, 'Room Charge - Night of ' + CAST(@BusinessDate AS NVARCHAR),
    0, @SystemUserId   -- system user for night audit
)

-- Step 2: Post tax rows for this charge
-- For EACH applicable tax type:
INSERT INTO FolioTransactionTax (
    FolioTransactionId, PropertyId, TaxTypeId, TaxTypeName,
    TaxRate, TaxAmount, BaseAmount, DRCR, BusinessDate
) VALUES (
    @NewTransId, @PropertyId, @TaxTypeId, @TaxTypeName,
    @TaxRate, @TaxAmount, @TaxBaseAmount, 'D', @BusinessDate
)

-- Step 3: Post TAX as a separate FolioTransaction row (visible on folio)
INSERT INTO FolioTransaction (
    FolioTransactionId, FolioHeaderId, PropertyId,
    PostingTypeId, ChargeCodeId, ChargeCodeCategory,
    DRCR, Amount, BaseAmount, CurrencyId, ConversionRate,
    BusinessDate, ChargeDate, Narration,
    ParentTransactionId, RootTransactionId,
    IsVoided, UserId
) VALUES (
    @TaxTransId, @FolioHeaderId, @PropertyId,
    @TaxPostingTypeId, @TaxChargeCodeId, 'T',
    'D', @TaxAmount, @TaxBaseAmount, @CurrencyId, @Rate,
    @BusinessDate, @BusinessDate, 'Tax on Room Charge (' + @TaxTypeName + ' ' + CAST(@TaxRate*100 AS NVARCHAR) + '%)',
    @NewTransId,   -- parent = the room charge
    @NewTransId,   -- root = the room charge
    0, @SystemUserId
)

-- Step 4: Update FolioBalance
UPDATE FolioBalance
SET CurrentBalance = CurrentBalance + @RoomRateNetAmount + @TaxAmount
WHERE FolioHeaderId = @FolioHeaderId
```

**Folio display showing tax as separate row:**

```
Date        Description                        Debit    Credit   Balance
───────────────────────────────────────────────────────────────────────
12-Mar-26   Room Charge (Night of 12-Mar)      7,080             7,080
12-Mar-26     └ Service Tax (9%)                 637             7,717
12-Mar-26     └ VAT (12%)                        849             8,566
───────────────────────────────────────────────────────────────────────
```

---

## Complex Scenario 4: Edit a Posting (NEVER edit directly)

Manager wants to correct a room service charge: was posted as 2,500, should be 2,200.

**WRONG approach (destroys audit trail):**
```sql
UPDATE FolioTransaction SET Amount = 2200 WHERE FolioTransactionId = @Id
-- This makes the original posting disappear. No one can see it was 2,500.
-- NEVER do this.
```

**CORRECT approach (void + repost):**

```sql
-- Step 1: Void the original transaction
UPDATE FolioTransaction
SET IsVoided = 1, VoidedByUserId = @UserId, VoidedOn = GETDATE(),
    VoidReason = 'Correction — original amount was wrong'
WHERE FolioTransactionId = @OriginalId

-- Step 2: Insert reversal (opposite DRCR, same amount as original)
INSERT INTO FolioTransaction (..., DRCR, Amount, ChargeCodeCategory,
    ParentTransactionId, RootTransactionId, Narration)
VALUES (..., 'C', 2500, 'O',
    @OriginalId, @OriginalId,
    'REVERSAL of FC#' + CAST(@OriginalId AS NVARCHAR) + ' — Correction')

-- Step 3: Insert correct amount as new charge
INSERT INTO FolioTransaction (..., DRCR, Amount, ChargeCodeCategory,
    ParentTransactionId, RootTransactionId, Narration)
VALUES (..., 'D', 2200, 'O',
    @OriginalId, @OriginalId,
    'Room Service Charge [Corrected from 2,500]')

-- Step 4: Update FolioBalance: was 2,500, now 2,200 → net change = -300
UPDATE FolioBalance SET CurrentBalance = CurrentBalance - 300
WHERE FolioHeaderId = @FolioHeaderId
```

**Folio display after correction (two display modes):**

```
MODE A — Clean view (hide voided, show net):
Date        Description                        Debit    Credit   Balance
───────────────────────────────────────────────────────────────────────
12-Mar-26   Room Service (corrected)           2,200             2,200
───────────────────────────────────────────────────────────────────────

MODE B — Audit view (show all including voided):
Date        Description                        Debit    Credit   Balance
───────────────────────────────────────────────────────────────────────
12-Mar-26   Room Service ~~2,500~~ [VOIDED]    2,500 ▒▒           2,500
12-Mar-26   REVERSAL of above                            2,500        0
12-Mar-26   Room Service (corrected)           2,200             2,200
───────────────────────────────────────────────────────────────────────
```

---

## Complex Scenario 5: Tax Removal for Last Night Before Checkout

Guest is checking out today. Manager wants to remove the Service Tax from LAST NIGHT only.

**Example:**
- Room 030 — Guest Hallavainio, checking out 13-Mar
- Last night (12-Mar) room charge: LKR 7,080 net + Service Tax LKR 637 + VAT LKR 849
- Manager removes Service Tax (637) for last night as a courtesy

```sql
CREATE PROCEDURE TaxRemoval_ForSpecificNight
    @FolioHeaderId      BIGINT,
    @BusinessDate       DATE,     -- the night to remove tax from (12-Mar)
    @TaxTypeId          INT,      -- which tax to remove
    @Reason             NVARCHAR(500),
    @UserId             INT,
    @PropertyId         INT
AS
BEGIN
    BEGIN TRANSACTION

    -- Step 1: Find the original tax transaction for that night
    DECLARE @OriginalTaxTransId     BIGINT
    DECLARE @OriginalTaxAmount      DECIMAL(18,4)

    SELECT TOP 1
        @OriginalTaxTransId  = ft.FolioTransactionId,
        @OriginalTaxAmount   = ft.Amount
    FROM FolioTransaction ft
    JOIN FolioTransactionTax ftt ON ftt.FolioTransactionId = ft.FolioTransactionId
    WHERE ft.FolioHeaderId      = @FolioHeaderId
      AND ft.BusinessDate       = @BusinessDate
      AND ft.ChargeCodeCategory = 'T'         -- Tax category
      AND ftt.TaxTypeId         = @TaxTypeId
      AND ft.IsVoided           = 0

    IF @OriginalTaxTransId IS NULL
    BEGIN
        RAISERROR('No tax transaction found for this date and tax type', 16, 1)
        ROLLBACK
        RETURN
    END

    -- Step 2: Insert Tax Removal row (CREDIT = reduces guest balance)
    DECLARE @RemovalId BIGINT = NEXT VALUE FOR FolioTransactionSeq

    INSERT INTO FolioTransaction (
        FolioTransactionId, FolioHeaderId, PropertyId,
        PostingTypeId, ChargeCodeId, ChargeCodeCategory,
        DRCR, Amount, BaseAmount, CurrencyId, ConversionRate,
        BusinessDate, ChargeDate, PostedOn, Narration,
        ParentTransactionId, RootTransactionId,
        IsVoided, UserId
    )
    SELECT
        @RemovalId, FolioHeaderId, PropertyId,
        PostingTypeId, ChargeCodeId, 'M',   -- M = Tax Removal category
        'C',                                -- CREDIT = reduces balance
        Amount, BaseAmount, CurrencyId, ConversionRate,
        BusinessDate, GETDATE(), GETDATE(),
        'Tax Removal — ' + @Reason + ' [Ref: FT#' + CAST(@OriginalTaxTransId AS NVARCHAR) + ']',
        @OriginalTaxTransId,  -- parent = original tax row
        @OriginalTaxTransId,  -- root = original tax row
        0, @UserId
    FROM FolioTransaction
    WHERE FolioTransactionId = @OriginalTaxTransId

    -- Step 3: Update FolioBalance (tax removed = balance decreases)
    UPDATE FolioBalance
    SET CurrentBalance = CurrentBalance - @OriginalTaxAmount
    WHERE FolioHeaderId = @FolioHeaderId

    COMMIT TRANSACTION
END
```

**Folio display after tax removal:**

```
Date        Description                              Debit    Credit   Balance
─────────────────────────────────────────────────────────────────────────────
11-Mar-26   Room Charge                              7,080            87,080
11-Mar-26     └ Service Tax (9%)                      637            87,717
11-Mar-26     └ VAT (12%)                             849            88,566
12-Mar-26   Room Charge                              7,080            95,646
12-Mar-26     └ Service Tax (9%)                      637            96,283
12-Mar-26     └ VAT (12%)                             849            97,132
12-Mar-26   Tax Removal — Service Tax                           637    96,495
              [Mgr courtesy, last night, Ref: FT#...]
─────────────────────────────────────────────────────────────────────────────
BALANCE DUE:                                                          96,495
```

**How the folio knows which tax was removed:**
```sql
-- The ParentTransactionId on the tax removal row links back to the
-- original Service Tax row (FT#...). So the folio can show:
--   "Tax Removal — Service Tax (9%) — 12-Mar night — Ref FT#4892"
-- And the auditor can click to see what was removed and why.
```

---

## Complex Scenario 6: Loading the Folio (Bill / Invoice Display)

This is what the front desk screen and the printed invoice both use.

**SP: Folio_Load_ForDisplay**

```sql
CREATE PROCEDURE Folio_Load_ForDisplay
    @FolioHeaderId      BIGINT,
    @ShowVoided         BIT = 0   -- 0 = clean view, 1 = audit view
AS
BEGIN
    -- Section 1: Header info
    SELECT
        fh.FolioHeaderId,
        fh.FolioNo,
        fh.FolioGuestName,
        fh.FolioCompanyName,
        fh.FolioAddress,
        fh.InvoiceNo,
        fh.Status,
        r.ReservationNo,
        rm.RoomCode,
        r.ArrivalDate,
        r.DepartureDate,
        fb.CurrentBalance
    FROM FolioHeader fh
    JOIN Reservations r  ON r.Id = fh.ReservationId
    JOIN Rooms rm         ON rm.Id = fh.RoomId
    JOIN FolioBalance fb  ON fb.FolioHeaderId = fh.FolioHeaderId
    WHERE fh.FolioHeaderId = @FolioHeaderId

    -- Section 2: Transaction rows with running balance
    SELECT
        ft.FolioTransactionId,
        ft.BusinessDate,
        ft.ChargeDate,
        cc.ChargeCodeName                           AS Description,
        ft.Narration,
        ft.ChargeCodeCategory,
        ft.DRCR,
        CASE WHEN ft.DRCR = 'D' THEN ft.Amount
             ELSE 0 END                             AS Debit,
        CASE WHEN ft.DRCR = 'C' THEN ft.Amount
             ELSE 0 END                             AS Credit,

        -- Running balance (window function)
        SUM(CASE WHEN ft.DRCR = 'D' THEN ft.Amount
                 ELSE -ft.Amount END)
            OVER (ORDER BY ft.BusinessDate ASC,
                           ft.FolioTransactionId ASC
                  ROWS UNBOUNDED PRECEDING)         AS RunningBalance,

        ft.IsVoided,
        ft.ParentTransactionId,
        ft.LinkedTransactionId

    FROM FolioTransaction ft
    JOIN ChargeCode cc ON cc.Id = ft.ChargeCodeId
    WHERE ft.FolioHeaderId = @FolioHeaderId
      AND (ft.IsVoided = 0 OR @ShowVoided = 1)
    ORDER BY ft.BusinessDate ASC, ft.FolioTransactionId ASC

    -- Section 3: Summary totals for invoice
    SELECT
        SUM(CASE WHEN ChargeCodeCategory = 'R' AND DRCR = 'D' AND IsVoided = 0
                 THEN Amount ELSE 0 END)    AS RoomRevenue,
        SUM(CASE WHEN ChargeCodeCategory = 'F' AND DRCR = 'D' AND IsVoided = 0
                 THEN Amount ELSE 0 END)    AS FBRevenue,
        SUM(CASE WHEN ChargeCodeCategory = 'O' AND DRCR = 'D' AND IsVoided = 0
                 THEN Amount ELSE 0 END)    AS OtherRevenue,
        SUM(CASE WHEN ChargeCodeCategory = 'T' AND DRCR = 'D' AND IsVoided = 0
                 THEN Amount ELSE 0 END)    AS TaxCharged,
        SUM(CASE WHEN ChargeCodeCategory = 'M' AND DRCR = 'C' AND IsVoided = 0
                 THEN Amount ELSE 0 END)    AS TaxRemoved,
        SUM(CASE WHEN ChargeCodeCategory = 'P' AND DRCR = 'C' AND IsVoided = 0
                 THEN Amount ELSE 0 END)    AS PaymentsReceived,
        SUM(CASE WHEN ChargeCodeCategory = 'A' AND DRCR = 'C' AND IsVoided = 0
                 THEN Amount ELSE 0 END)    AS AdvanceApplied,
        SUM(CASE WHEN IsVoided = 0
                 THEN CASE WHEN DRCR='D' THEN Amount ELSE -Amount END
                 ELSE 0 END)               AS ClosingBalance
    FROM FolioTransaction
    WHERE FolioHeaderId = @FolioHeaderId
END
```

---

## How the Full Invoice Looks (Final Printed Bill)

```
══════════════════════════════════════════════════════════════════════════════
  GRAND OCEAN HOTEL
  FOLIO / INVOICE                                  Invoice No: INV-2026-04521
  Guest: Arjun Mendis           Room: 101          Folio No: 1
  Company: —                    Arrival: 09-Mar    Departure: 13-Mar
══════════════════════════════════════════════════════════════════════════════

  Date        Description                              Debit      Credit
  ──────────────────────────────────────────────────────────────────────
  11-Mar-26   Advance Payment                                  10,000.00
  12-Mar-26   Room Charge                              7,080.00
  12-Mar-26     Service Tax (9%)                         637.00
  12-Mar-26     VAT (12%)                                849.00
  12-Mar-26   Dinner — Main Restaurant                 3,200.00
  12-Mar-26   Transfer OUT → Rm 201 (Anoma)                    3,200.00
  13-Mar-26   Room Charge                              7,080.00
  13-Mar-26     Service Tax (9%)                         637.00
  13-Mar-26     VAT (12%)                                849.00
  13-Mar-26   Laundry                                    800.00
  ──────────────────────────────────────────────────────────────────────

  SUMMARY
  ─────────────────────────────────────────────────────────────────────
  Room Revenue (net):                                       14,160.00
  Food & Beverage:                                               0.00
  Other Charges:                                              800.00
  Service Tax:                                             1,274.00
  VAT:                                                     1,698.00
  Transfer (net):                                              0.00
  ─────────────────────────────────────────────────────────────────────
  TOTAL CHARGES:                                           17,932.00
  Advance Payment:                                        -10,000.00
  ─────────────────────────────────────────────────────────────────────
  BALANCE DUE:                                              7,932.00
══════════════════════════════════════════════════════════════════════════
```

---

## The Complete Design Rules Summary

```
RULE 1: Amount always positive. Direction always in DRCR ('D' or 'C').
RULE 2: Balance = SUM(D rows) - SUM(C rows). Always works. No exceptions.
RULE 3: Never delete a transaction. Set IsVoided=1 + insert reversal.
RULE 4: Never edit an amount. Void + reverse + repost.
RULE 5: Transfers = two linked rows. Same amount. Opposite DRCR. LinkedTransactionId points both ways.
RULE 6: Every correction/void/removal keeps ParentTransactionId → can always trace chain.
RULE 7: FolioBalance is pre-calculated. Updated on every insert/void. Used for fast In-House List.
RULE 8: Folio display recalculates live from transactions. Never trust only FolioBalance for display.
RULE 9: Tax is a separate row (ChargeCodeCategory='T'). Linked to its parent charge. Can be removed individually.
RULE 10: Folio screen has TWO modes — Clean (IsVoided=0 only) and Audit (all rows visible).
```

---

*File: 21_Revamp_Table_Design_DR_CR_And_Complex_Scenarios.md*
*Created: 2026-03-13*
*Project: Scienter Hotel ERP — Guest Ledger Module*
