# 29 — Centralized Posting Engine: Room Revenue, Tax, Advance Refund, Extra Bills, Rebates, Discounts

> How modern systems post EVERY type of charge through ONE engine.
> The ChargeCode table drives all behavior — category, tax, GL account.
> From room revenue to rebate: same SP, different ChargeCode.

---

## The Central Idea — One Engine, All Types

```
OLD APPROACH (most legacy systems including current):
  SP_Post_RoomCharge(...)       ← separate SP per type
  SP_Post_FnB(...)
  SP_Post_Tax(...)
  SP_Post_Rebate(...)
  SP_Post_Discount(...)
  SP_Post_Settlement(...)
  → 6+ SPs, each with slightly different logic
  → Tax logic duplicated or inconsistent
  → GL mapping scattered
  → Add a new charge type = write a new SP

MODERN APPROACH:
  SP_Folio_Post(@FolioHeaderId, @ChargeCodeId, @Amount, @BusinessDate, ...)
  → ONE SP handles everything
  → ChargeCode record tells the SP: what category, what taxes, what GL accounts
  → Add a new charge type = add a ChargeCode row (no code change)
  → Tax logic in ONE place
  → GL mapping in ONE place
```

---

## Part 1: The Configuration Tables — Setup Before Any Posting

### TaxType — Every Government Tax Defined Once

```sql
CREATE TABLE TaxType (
    TaxTypeId           INT           IDENTITY(1,1) PRIMARY KEY,
    PropertyId          INT           NOT NULL REFERENCES Property(PropertyId),
    TaxTypeCode         VARCHAR(20)   NOT NULL,   -- 'VAT', 'SVC', 'LEVY', 'TDL'
    TaxTypeName         VARCHAR(100)  NOT NULL,   -- 'Value Added Tax', 'Service Charge'
    TaxAuthority        VARCHAR(100)  NULL,        -- 'Inland Revenue Dept', 'Municipality'

    -- How is the tax calculated?
    CalculationMethod   VARCHAR(20)   NOT NULL,
    -- EXCLUSIVE_PCT  : tax = base × rate%       (e.g. 10,000 × 12% = 1,200)
    -- INCLUSIVE_PCT  : tax extracted from total  (e.g. 10,000 total → extract 12%)
    -- FIXED_AMOUNT   : fixed per night/person    (e.g. LKR 200 per room night)
    -- COMPOUND_PCT   : rate applied on (base + prior taxes)

    Rate                DECIMAL(8,4)  NOT NULL,   -- 12.0000 for 12%, 200 for fixed
    CalculationSequence INT           NOT NULL,   -- order when compound (SvcChg=1, VAT=2)

    -- What does it apply to?
    ApplyOnBase         VARCHAR(30)   NOT NULL DEFAULT 'CHARGE_AMOUNT',
    -- CHARGE_AMOUNT          : tax on the net charge amount
    -- CHARGE_PLUS_PRIOR_TAX  : tax on (charge + taxes with lower sequence)

    -- GL
    GLLiabilityAccountCode VARCHAR(20) NOT NULL,  -- Tax Payable GL account
    GLExpenseAccountCode   VARCHAR(20) NULL,      -- (rare) if hotel bears the tax

    -- Control
    IsActive            BIT           NOT NULL DEFAULT 1,
    EffectiveFrom       DATE          NOT NULL,
    EffectiveTo         DATE          NULL        -- NULL = no end date
);

-- Example data:
-- TaxTypeCode='SVC', Rate=9, Sequence=1, Method=EXCLUSIVE_PCT → Service Charge 9%
-- TaxTypeCode='VAT', Rate=12, Sequence=2, Method=EXCLUSIVE_PCT, ApplyOn=CHARGE_PLUS_PRIOR_TAX → VAT 12% on (room + SVC)
-- TaxTypeCode='TDL', Rate=200, Sequence=3, Method=FIXED_AMOUNT → Tourism Dev Levy LKR 200/night
```

### TaxProfile — Group Taxes Together

```sql
CREATE TABLE TaxProfile (
    TaxProfileId        INT           IDENTITY(1,1) PRIMARY KEY,
    PropertyId          INT           NOT NULL,
    TaxProfileName      VARCHAR(100)  NOT NULL,  -- 'Standard Room Tax', 'F&B Tax', 'No Tax'
    Description         VARCHAR(200)  NULL
);

CREATE TABLE TaxProfileDetail (
    TaxProfileDetailId  INT           IDENTITY(1,1) PRIMARY KEY,
    TaxProfileId        INT           NOT NULL REFERENCES TaxProfile(TaxProfileId),
    TaxTypeId           INT           NOT NULL REFERENCES TaxType(TaxTypeId),
    IsActive            BIT           NOT NULL DEFAULT 1
);

-- Example profiles:
-- Profile 'Room Tax'   → SVC 9% + VAT 12% + TDL 200 fixed
-- Profile 'F&B Tax'   → SVC 10% + VAT 12%
-- Profile 'No Tax'    → (empty — for tax-exempt charge codes)
-- Profile 'Tax Only'  → VAT 12% only (no service charge)
```

### ChargeCode — The Heart of the System

```sql
CREATE TABLE ChargeCode (
    ChargeCodeId        INT           IDENTITY(1,1) PRIMARY KEY,
    PropertyId          INT           NOT NULL REFERENCES Property(PropertyId),
    ChargeCodeNo        VARCHAR(20)   NOT NULL,  -- '1001', 'ROOM-STD', 'FNB-REST'
    ChargeCodeName      VARCHAR(100)  NOT NULL,  -- 'Standard Room Revenue'
    ChargeCodeCategory  CHAR(1)       NOT NULL,  -- R/F/O/T/P/M/K/J/X/Y/N/Q/Z/A

    -- Tax behavior
    TaxProfileId        INT           NULL REFERENCES TaxProfile(TaxProfileId),
    -- NULL = no tax (e.g. payments, transfers, adjustments)
    -- Points to profile = calculate those taxes automatically

    IsTaxInclusive      BIT           NOT NULL DEFAULT 0,
    -- 0 = EXCLUSIVE: tax added ON TOP (post charge + tax separately)
    -- 1 = INCLUSIVE: tax extracted FROM amount (1 row posted, tax extracted)

    -- GL behavior
    GLRevenueAccountCode   VARCHAR(20) NULL,  -- DR side (A/R In-House charges this)
    GLContraAccountCode    VARCHAR(20) NULL,  -- CR side (Revenue account credited)
    DefaultDRCR            CHAR(1)     NOT NULL DEFAULT 'D',
    -- Charges = D (increase guest balance)
    -- Credits = C (reduce guest balance)

    -- Control
    RequiresApproval    BIT           NOT NULL DEFAULT 0,
    RequiresReason      BIT           NOT NULL DEFAULT 0,
    AllowManualPosting  BIT           NOT NULL DEFAULT 1,
    AllowNightAudit     BIT           NOT NULL DEFAULT 0,
    -- Only night-audit codes can be posted by the night audit SP

    MaxAmountPerPosting DECIMAL(18,2) NULL,  -- limit on manual postings
    IsActive            BIT           NOT NULL DEFAULT 1
);
```

### Example ChargeCode Records

```
ChargeCodeNo  Name                    Cat  TaxProfile          DefaultDRCR  NightAudit
────────────  ──────────────────────  ───  ──────────────────  ───────────  ──────────
1001          Standard Room Revenue   R    Room Tax (SVC+VAT)  D            YES
1002          Deluxe Room Revenue     R    Room Tax (SVC+VAT)  D            YES
1010          F&B — Restaurant        F    F&B Tax (SVC+VAT)   D            NO
1020          Laundry                 O    Room Tax            D            NO
1030          Minibar                 O    No Tax              D            NO
1040          Telephone               O    No Tax              D            NO
2001          Settlement — Cash       P    NULL                C            NO
2002          Settlement — VISA       P    NULL                C            NO
3001          Advance Deposit Applied A    NULL                C            NO
3002          Advance Deposit Refund  Q    NULL                D            NO
4001          Discount — Room Rate    K    NULL                C            YES (auto)
4002          Management Allowance    J    NULL                C            NO
4003          Complimentary Offset    Z    NULL                C            YES (auto)
5001          Tax Removal             M    NULL                C            NO
6001          Transfer Out            X    NULL                C            NO
6002          Transfer In             Y    NULL                D            NO
```

---

## Part 2: The Centralized Posting Engine

```mermaid
flowchart TD
    CALL(["Any posting event calls:\nFolio_Post_Charge(\n  @FolioHeaderId,\n  @ChargeCodeId,\n  @Amount,\n  @BusinessDate,\n  @PostedByUserId,\n  @Description,\n  @ParentChargeId [optional]\n)"])

    CALL --> V1{Folio exists\nand is OPEN?}
    V1 -- No --> ERR1["ERROR: Folio not found\nor already settled"]
    V1 -- Yes --> V2

    V2{Business date\nopen?\nNot closed by\nnight audit?}
    V2 -- No --> ERR2["ERROR: Cannot post\nto closed date"]
    V2 -- Yes --> V3

    V3{ChargeCode\nActive?\nAllowManualPosting\nor AllowNightAudit?}
    V3 -- No --> ERR3["ERROR: Invalid charge code\nor not allowed"]
    V3 -- Yes --> V4

    V4{Amount exceeds\nMaxAmountPerPosting?}
    V4 -- Yes --> V5{RequiresApproval?}
    V5 -- Yes --> ERR4["ERROR: Requires\nmanager approval"]
    V5 -- No --> STEP1
    V4 -- No --> STEP1

    STEP1["Read ChargeCode:\nCategory, TaxProfileId,\nDefaultDRCR, GL accounts"]

    STEP1 --> STEP2["INSERT FolioTransaction\n(main charge row)\nAmount = @Amount\nDRCR = ChargeCode.DefaultDRCR\nCategory = ChargeCode.ChargeCodeCategory"]

    STEP2 --> STEP3{TaxProfileId\nIS NOT NULL?}

    STEP3 -- No Tax --> STEP5
    STEP3 -- Has Tax --> STEP4["Calculate and INSERT\ntax rows\n(one per TaxType\nin profile)"]

    STEP4 --> STEP5["UPDATE FolioBalance\nCurrentBalance += signed amount\n(main + all taxes)"]

    STEP5 --> STEP6["INSERT GLPostingQueue\n(one row per GL account affected)"]

    STEP6 --> STEP7["RETURN:\nFolioTransactionId\nTaxRows inserted\nNewBalance"]
```

---

## Part 3: The Full Posting Engine SP

```sql
CREATE PROCEDURE Folio_Post_Charge
    @FolioHeaderId      INT,
    @ChargeCodeId       INT,
    @Amount             DECIMAL(18,2),   -- always the NET charge amount
    @BusinessDate       DATE,
    @PostedByUserId     INT,
    @Description        VARCHAR(200)     = NULL,
    @ParentChargeId     INT              = NULL,
    @IsNightAuditPost   BIT              = 0,
    @FCCurrencyCode     CHAR(3)          = NULL,
    @AmountFC           DECIMAL(18,4)    = NULL,
    @ExchangeRate       DECIMAL(12,6)    = NULL
AS
BEGIN
    SET NOCOUNT ON;
    BEGIN TRANSACTION;

    -- ─────────────────────────────────────────────────────────────────────
    -- STEP 1: VALIDATE
    -- ─────────────────────────────────────────────────────────────────────

    -- Check folio is open and not locked
    IF NOT EXISTS (
        SELECT 1 FROM FolioHeader
        WHERE FolioHeaderId = @FolioHeaderId
          AND Status = 'O'
          AND IsLocked = 0
    )
    BEGIN
        ROLLBACK;
        RAISERROR('Folio is not open or is locked.', 16, 1);
        RETURN;
    END

    -- Check business date is open
    DECLARE @PropertyId INT;
    SELECT @PropertyId = PropertyId FROM FolioHeader WHERE FolioHeaderId = @FolioHeaderId;

    IF NOT EXISTS (
        SELECT 1 FROM HotelBusinessDate
        WHERE PropertyId = @PropertyId
          AND CurrentBusinessDate = @BusinessDate
          AND DayEndStatus = 'OPEN'
    )
    BEGIN
        ROLLBACK;
        RAISERROR('Business date is closed. Cannot post to a closed date.', 16, 1);
        RETURN;
    END

    -- ─────────────────────────────────────────────────────────────────────
    -- STEP 2: READ CHARGE CODE CONFIGURATION
    -- ─────────────────────────────────────────────────────────────────────

    DECLARE
        @Category           CHAR(1),
        @TaxProfileId       INT,
        @DefaultDRCR        CHAR(1),
        @RequiresApproval   BIT,
        @AllowNightAudit    BIT,
        @AllowManual        BIT,
        @GLRevAccount       VARCHAR(20),
        @GLContraAccount    VARCHAR(20);

    SELECT
        @Category           = ChargeCodeCategory,
        @TaxProfileId       = TaxProfileId,
        @DefaultDRCR        = DefaultDRCR,
        @RequiresApproval   = RequiresApproval,
        @AllowNightAudit    = AllowNightAudit,
        @AllowManual        = AllowManualPosting,
        @GLRevAccount       = GLRevenueAccountCode,
        @GLContraAccount    = GLContraAccountCode
    FROM ChargeCode
    WHERE ChargeCodeId = @ChargeCodeId AND IsActive = 1;

    IF @Category IS NULL
    BEGIN
        ROLLBACK;
        RAISERROR('ChargeCode not found or inactive.', 16, 1);
        RETURN;
    END

    -- Night audit can only post AllowNightAudit codes
    IF @IsNightAuditPost = 1 AND @AllowNightAudit = 0
    BEGIN
        ROLLBACK;
        RAISERROR('This charge code cannot be posted by night audit.', 16, 1);
        RETURN;
    END

    -- Manual posting can only post AllowManualPosting codes
    IF @IsNightAuditPost = 0 AND @AllowManual = 0
    BEGIN
        ROLLBACK;
        RAISERROR('This charge code cannot be posted manually.', 16, 1);
        RETURN;
    END

    -- ─────────────────────────────────────────────────────────────────────
    -- STEP 3: INSERT MAIN TRANSACTION ROW
    -- ─────────────────────────────────────────────────────────────────────

    DECLARE @MainChargeId INT;
    DECLARE @SignedAmount  DECIMAL(18,2);

    -- Amount sign follows DRCR: D = positive (charge), C = negative (credit)
    SET @SignedAmount = CASE WHEN @DefaultDRCR = 'D' THEN ABS(@Amount)
                             ELSE                        -ABS(@Amount) END;

    INSERT INTO FolioChargers (
        FolioHeaderId,
        PropertyId,
        ChargeCodeId,
        ChargeCodeCategory,
        BusinessDate,
        TransactionDate,
        Amount,               -- signed
        Description,
        IsNightAuditPosting,
        IsVoided,
        ParentChargeId,
        FCCurrencyCode,
        AmountFC,
        ExchangeRate,
        ExchangeRateSource,
        GLPosted,
        PostedByUserId,
        PostedOn
    )
    VALUES (
        @FolioHeaderId,
        @PropertyId,
        @ChargeCodeId,
        @Category,
        @BusinessDate,
        GETDATE(),
        @SignedAmount,
        COALESCE(@Description, (SELECT ChargeCodeName FROM ChargeCode WHERE ChargeCodeId = @ChargeCodeId)),
        @IsNightAuditPost,
        0,
        @ParentChargeId,
        @FCCurrencyCode,
        @AmountFC,
        @ExchangeRate,
        CASE WHEN @FCCurrencyCode IS NOT NULL THEN 'POSTED' ELSE NULL END,
        0,
        @PostedByUserId,
        GETDATE()
    );

    SET @MainChargeId = SCOPE_IDENTITY();

    -- Running total (starts at main charge, grows as taxes added)
    DECLARE @TotalPostedAmount DECIMAL(18,2) = @SignedAmount;

    -- ─────────────────────────────────────────────────────────────────────
    -- STEP 4: CALCULATE AND INSERT TAX ROWS
    -- (only for DR charges that have a TaxProfile)
    -- ─────────────────────────────────────────────────────────────────────

    IF @TaxProfileId IS NOT NULL AND @DefaultDRCR = 'D'
    BEGIN
        DECLARE @TaxTypeId          INT,
                @TaxTypeCode        VARCHAR(20),
                @TaxRate            DECIMAL(8,4),
                @TaxMethod          VARCHAR(30),
                @TaxSequence        INT,
                @ApplyOnBase        VARCHAR(30),
                @TaxGLAccount       VARCHAR(20),
                @RunningBase        DECIMAL(18,2),
                @TaxAmount          DECIMAL(18,2),
                @TaxChargeCodeId    INT;

        DECLARE tax_cursor CURSOR FOR
            SELECT
                tt.TaxTypeId,
                tt.TaxTypeCode,
                tt.Rate,
                tt.CalculationMethod,
                tt.CalculationSequence,
                tt.ApplyOnBase,
                tt.GLLiabilityAccountCode
            FROM TaxProfileDetail tpd
            JOIN TaxType tt ON tpd.TaxTypeId = tt.TaxTypeId
            WHERE tpd.TaxProfileId = @TaxProfileId
              AND tpd.IsActive = 1
              AND tt.IsActive = 1
              AND tt.EffectiveFrom <= @BusinessDate
              AND (tt.EffectiveTo IS NULL OR tt.EffectiveTo >= @BusinessDate)
            ORDER BY tt.CalculationSequence;

        -- Running base for compound taxes:
        --   Sequence 1 (SvcChg): base = net charge (e.g. 10,000)
        --   Sequence 2 (VAT):    base = net charge + SvcChg (if CHARGE_PLUS_PRIOR_TAX)
        SET @RunningBase = ABS(@Amount);  -- start with net charge

        DECLARE @CumulativeTax DECIMAL(18,2) = 0;

        OPEN tax_cursor;
        FETCH NEXT FROM tax_cursor INTO
            @TaxTypeId, @TaxTypeCode, @TaxRate, @TaxMethod,
            @TaxSequence, @ApplyOnBase, @TaxGLAccount;

        WHILE @@FETCH_STATUS = 0
        BEGIN
            -- Determine base for this tax
            DECLARE @ThisBase DECIMAL(18,2);

            IF @ApplyOnBase = 'CHARGE_PLUS_PRIOR_TAX'
                SET @ThisBase = ABS(@Amount) + @CumulativeTax;
            ELSE
                SET @ThisBase = ABS(@Amount);  -- just the charge amount

            -- Calculate tax amount
            IF @TaxMethod IN ('EXCLUSIVE_PCT', 'COMPOUND_PCT')
                SET @TaxAmount = ROUND(@ThisBase * @TaxRate / 100, 2);
            ELSE IF @TaxMethod = 'INCLUSIVE_PCT'
                SET @TaxAmount = ROUND(@ThisBase - (@ThisBase / (1 + @TaxRate / 100)), 2);
            ELSE IF @TaxMethod = 'FIXED_AMOUNT'
                SET @TaxAmount = @TaxRate;  -- fixed LKR per posting

            SET @CumulativeTax = @CumulativeTax + @TaxAmount;

            -- Find the ChargeCode for this tax type (Category = 'T')
            SELECT @TaxChargeCodeId = ChargeCodeId
            FROM ChargeCode
            WHERE PropertyId = @PropertyId
              AND ChargeCodeCategory = 'T'
              AND ChargeCodeNo LIKE '%' + @TaxTypeCode + '%'
              AND IsActive = 1;

            -- Insert tax row
            INSERT INTO FolioChargers (
                FolioHeaderId, PropertyId,
                ChargeCodeId, ChargeCodeCategory,
                BusinessDate, TransactionDate,
                Amount,
                Description,
                IsNightAuditPosting, IsVoided,
                ParentChargeId,
                FCCurrencyCode, AmountFC, ExchangeRate,
                GLPosted, PostedByUserId, PostedOn
            )
            VALUES (
                @FolioHeaderId, @PropertyId,
                @TaxChargeCodeId, 'T',
                @BusinessDate, GETDATE(),
                @TaxAmount,   -- positive = DR (same direction as parent charge)
                @TaxTypeCode + ' ' + CAST(@TaxRate AS VARCHAR)
                    + CASE @TaxMethod WHEN 'FIXED_AMOUNT' THEN ' (Fixed)' ELSE '%' END,
                @IsNightAuditPost, 0,
                @MainChargeId,   -- ParentChargeId points to main charge
                @FCCurrencyCode,
                CASE WHEN @AmountFC IS NOT NULL
                     THEN ROUND(@AmountFC * @TaxRate / 100, 4) END,
                @ExchangeRate,
                0, @PostedByUserId, GETDATE()
            );

            SET @TotalPostedAmount = @TotalPostedAmount + @TaxAmount;

            FETCH NEXT FROM tax_cursor INTO
                @TaxTypeId, @TaxTypeCode, @TaxRate, @TaxMethod,
                @TaxSequence, @ApplyOnBase, @TaxGLAccount;
        END

        CLOSE tax_cursor;
        DEALLOCATE tax_cursor;
    END

    -- ─────────────────────────────────────────────────────────────────────
    -- STEP 5: UPDATE FOLIO BALANCE
    -- ─────────────────────────────────────────────────────────────────────

    UPDATE FolioBalance
    SET CurrentBalance = CurrentBalance + @TotalPostedAmount,
        LastUpdatedOn  = GETDATE(),
        LastTransactionId = @MainChargeId
    WHERE FolioHeaderId = @FolioHeaderId;

    -- ─────────────────────────────────────────────────────────────────────
    -- STEP 6: QUEUE GL POSTING
    -- ─────────────────────────────────────────────────────────────────────

    -- For every charge posted, create GL queue rows
    -- The centralized GL mapping reads from GLAccountMapping by Category
    INSERT INTO GLPostingQueue (
        PropertyId, FolioChargerId, BusinessDate,
        GLAccountCode, DRCR, Amount, Narration, ModName, Status, QueuedOn
    )
    -- DR side: A/R In-House Guests (guest owes more)
    SELECT
        @PropertyId, @MainChargeId, @BusinessDate,
        m.GLAccountCode, 'D', ABS(@SignedAmount),
        'Folio Posting — ' + cc.ChargeCodeName,
        'H', 'PENDING', GETDATE()
    FROM ChargeCode cc
    JOIN GLAccountMapping m ON m.BlockCode = 'INH'   -- A/R In-House
    WHERE cc.ChargeCodeId = @ChargeCodeId

    UNION ALL

    -- CR side: Revenue account (hotel earned money)
    SELECT
        @PropertyId, @MainChargeId, @BusinessDate,
        @GLContraAccount, 'C', ABS(@SignedAmount),
        'Revenue — ' + cc.ChargeCodeName,
        'H', 'PENDING', GETDATE()
    FROM ChargeCode cc
    WHERE cc.ChargeCodeId = @ChargeCodeId
      AND @GLContraAccount IS NOT NULL;

    COMMIT TRANSACTION;

    -- Return result
    SELECT
        @MainChargeId           AS FolioChargerId,
        @TotalPostedAmount      AS TotalAmountPosted,
        (SELECT CurrentBalance FROM FolioBalance WHERE FolioHeaderId = @FolioHeaderId)
                                AS NewFolioBalance;
END
```

---

## Part 4: How Every Posting Type Uses This Same SP

### Room Revenue (Night Audit calls this)

```sql
-- Night audit posts room charge for each in-house reservation
EXEC Folio_Post_Charge
    @FolioHeaderId    = 1001,
    @ChargeCodeId     = 1001,   -- 'Standard Room Revenue' (Category=R, TaxProfile=Room Tax)
    @Amount           = 10000,  -- room rate for tonight
    @BusinessDate     = '2026-03-16',
    @PostedByUserId   = 0,      -- system user
    @IsNightAuditPost = 1;

-- What happens inside:
--   Main row:  +10,000  Category='R'  Room Revenue        (DR)
--   Tax row 1: + 900    Category='T'  Service Charge 9%   (DR)  ParentChargeId=main
--   Tax row 2: + 1,308  Category='T'  VAT 12% on 10,900   (DR)  ParentChargeId=main
--   Tax row 3: + 200    Category='T'  Tourism Dev Levy     (DR)  ParentChargeId=main
--
--   FolioBalance += 12,408
--
--   GL queued:
--     DR A/R In-House     10,000
--     CR Room Revenue     10,000
--     DR A/R In-House        900  (for SvcChg)
--     CR SvcChg Payable      900
--     DR A/R In-House      1,308  (for VAT)
--     CR VAT Payable        1,308
--     DR A/R In-House        200  (for TDL)
--     CR TDL Payable         200
```

### F&B / Restaurant Charge

```sql
EXEC Folio_Post_Charge
    @FolioHeaderId    = 1001,
    @ChargeCodeId     = 1010,  -- 'F&B — Restaurant' (Category=F, TaxProfile=F&B Tax)
    @Amount           = 4500,
    @BusinessDate     = '2026-03-16',
    @PostedByUserId   = 12,
    @Description      = 'Dinner — Table 7 — Check #2891';

-- What happens:
--   Main row:  +4,500  Category='F'  F&B Restaurant     (DR)
--   Tax row 1: +  450  Category='T'  SvcChg 10%         (DR)
--   Tax row 2: +  594  Category='T'  VAT 12% on 4,950   (DR)
--
--   FolioBalance += 5,544
```

### Discount on Room Charge

```sql
EXEC Folio_Post_Charge
    @FolioHeaderId    = 1001,
    @ChargeCodeId     = 4001,  -- 'Discount — Room Rate' (Category=K, no tax profile)
    @Amount           = 2000,  -- discount amount
    @BusinessDate     = '2026-03-16',
    @PostedByUserId   = 5,
    @ParentChargeId   = 201,   -- the room charge being discounted
    @Description      = 'Corporate Rate Adjustment — Ministry Rate';

-- What happens:
--   Main row:  -2,000  Category='K'  Discount   (CR — DefaultDRCR='C')
--   No tax rows (TaxProfileId IS NULL for discounts)
--
--   FolioBalance -= 2,000
--
--   GL queued:
--     DR  A/R In-House    2,000  CR  (reduces A/R — guest owes less)
--     CR  Discount Expense 2,000 DR  (cost of discount shown in P&L)

-- NOTE: Whether to reverse the TAX on the discount depends on policy:
--   Policy A: Discount reduces base → tax also reduces
--     → Post additional negative tax rows via a separate call with TaxProfile
--   Policy B: Discount is post-tax → tax unchanged
--     → No tax rows (what the code above does)
-- Both are valid. Must be consistent.
```

### Rebate / Management Allowance (Service Recovery)

```sql
EXEC Folio_Post_Charge
    @FolioHeaderId    = 1001,
    @ChargeCodeId     = 4002,  -- 'Management Allowance' (Category=J, no tax)
    @Amount           = 5000,
    @BusinessDate     = '2026-03-16',
    @PostedByUserId   = 3,
    @Description      = 'Service Recovery — AC malfunction Room 205 — 2 nights';

-- What happens:
--   Main row:  -5,000  Category='J'  Rebate/Allowance  (CR)
--   No taxes
--   FolioBalance -= 5,000
--
--   GL queued:
--     DR A/R In-House      5,000 CR
--     CR Allowances/Rebates 5,000 DR  (P&L expense line)
```

### Advance Deposit Applied at Check-In

```sql
EXEC Folio_Post_Charge
    @FolioHeaderId    = 1001,
    @ChargeCodeId     = 3001,  -- 'Advance Deposit Applied' (Category=A, no tax)
    @Amount           = 50000, -- the LKR received when deposit was paid
    @BusinessDate     = '2026-03-16',
    @PostedByUserId   = 8,
    @Description      = 'Advance Deposit Applied — Paid Jan-15 (USD 500 @ 100)';

-- What happens:
--   Main row: -50,000  Category='A'  Advance Deposit Applied  (CR)
--   No taxes (deposit application is not a revenue event)
--   FolioBalance -= 50,000
--
--   GL queued:
--     DR Advance Deposit Liability  50,000  (discharged)
--     CR A/R In-House               50,000  (reduces what guest owes)
```

### Advance Deposit Refund (Hotel Returns Money to Guest)

```sql
EXEC Folio_Post_Charge
    @FolioHeaderId    = 1001,
    @ChargeCodeId     = 3002,  -- 'Advance Deposit Refund' (Category=Q, no tax)
    @Amount           = 50000,
    @BusinessDate     = '2026-03-16',
    @PostedByUserId   = 3,
    @Description      = 'Advance Deposit Refund — Cancellation (no penalty)';

-- What happens:
--   Main row: +50,000  Category='Q'  Refund  (DR — DefaultDRCR='D')
--   FolioBalance += 50,000  ← balance goes POSITIVE = hotel owes guest 50,000
--
--   GL queued:
--     DR Advance Deposit Liability  50,000  (discharged)
--     CR Bank/Cash Account          50,000  (money paid out)
--
-- Front desk sees: FolioBalance = +50,000 with flag ⚠ CREDIT
-- Must physically return cash/transfer to guest before closing folio
```

### Tax Removal (After Day End)

```sql
EXEC Folio_Post_Charge
    @FolioHeaderId    = 1001,
    @ChargeCodeId     = 5001,  -- 'Tax Removal' (Category=M, no tax)
    @Amount           = 900,   -- the SvcChg amount to remove
    @BusinessDate     = '2026-03-16',  -- current date (not original March 10)
    @PostedByUserId   = 2,
    @ParentChargeId   = 102,   -- the original tax row being reversed
    @Description      = 'Tax Exemption — Ministry of Tourism — SvcChg Mar-10';

-- What happens:
--   Main row: -900  Category='M'  Tax Removal  (CR)
--   No new taxes
--   FolioBalance -= 900
--
--   GL queued:
--     DR SvcChg Payable   900  (government liability reduced)
--     CR A/R In-House     900  (guest owes 900 less)
```

---

## Part 5: How Taxes Are Calculated — Three Methods in Detail

```
METHOD 1: EXCLUSIVE PERCENTAGE (most common for hotels)

  Room Rate = 10,000
  Service Charge 9% EXCLUSIVE:
    Tax = 10,000 × 9% = 900
    Guest pays: 10,000 + 900 = 10,900

  VAT 12% on CHARGE_ONLY:
    Tax = 10,000 × 12% = 1,200
    Guest pays: 10,000 + 900 + 1,200 = 12,100

  VAT 12% on CHARGE_PLUS_PRIOR_TAX (compound):
    Tax = (10,000 + 900) × 12% = 10,900 × 12% = 1,308
    Guest pays: 10,000 + 900 + 1,308 = 12,208

─────────────────────────────────────────────────────────────────────────────

METHOD 2: INCLUSIVE PERCENTAGE (price includes tax — must extract)

  Quoted Rate = 10,000 (all-inclusive, VAT 12% included)
  Extract VAT:
    Base = 10,000 / 1.12 = 8,928.57
    Tax  = 10,000 - 8,928.57 = 1,071.43

  FolioChargers rows:
    +8,928.57  Category='R'  Room Revenue (net)
    +1,071.43  Category='T'  VAT (extracted)
    TOTAL = 10,000.00  ✓

─────────────────────────────────────────────────────────────────────────────

METHOD 3: FIXED AMOUNT PER POSTING

  Tourism Development Levy = LKR 200 per room night (regardless of room rate)
  Room Rate = 10,000 or 50,000 — levy is always 200

  FolioChargers row:
    +200  Category='T'  Tourism Dev Levy (Fixed)
```

### The Tax Calculation Function

```sql
CREATE FUNCTION dbo.CalculateTax (
    @BaseAmount         DECIMAL(18,2),
    @TaxRate            DECIMAL(8,4),
    @CalculationMethod  VARCHAR(30),
    @PriorTaxAmount     DECIMAL(18,2) = 0
)
RETURNS DECIMAL(18,2)
AS
BEGIN
    DECLARE @TaxAmount DECIMAL(18,2);

    SET @TaxAmount = CASE @CalculationMethod
        WHEN 'EXCLUSIVE_PCT'
            THEN ROUND(@BaseAmount * @TaxRate / 100, 2)
        WHEN 'COMPOUND_PCT'
            THEN ROUND((@BaseAmount + @PriorTaxAmount) * @TaxRate / 100, 2)
        WHEN 'INCLUSIVE_PCT'
            THEN ROUND(@BaseAmount - (@BaseAmount / (1 + @TaxRate / 100)), 2)
        WHEN 'FIXED_AMOUNT'
            THEN @TaxRate   -- Rate column stores the fixed amount
        ELSE 0
    END;

    RETURN @TaxAmount;
END;
```

---

## Part 6: The Complete Table Structure — All Tables in This Process

```mermaid
erDiagram

    TaxType {
        int     TaxTypeId           PK
        string  TaxTypeCode
        string  TaxTypeName
        string  CalculationMethod
        decimal Rate
        int     CalculationSequence
        string  ApplyOnBase
        string  GLLiabilityAccountCode
        date    EffectiveFrom
        date    EffectiveTo
    }

    TaxProfile {
        int     TaxProfileId    PK
        string  TaxProfileName
    }

    TaxProfileDetail {
        int     TaxProfileDetailId  PK
        int     TaxProfileId        FK
        int     TaxTypeId           FK
        bit     IsActive
    }

    ChargeCode {
        int     ChargeCodeId        PK
        string  ChargeCodeNo
        string  ChargeCodeName
        char    ChargeCodeCategory
        int     TaxProfileId        FK
        bit     IsTaxInclusive
        string  GLRevenueAccountCode
        string  GLContraAccountCode
        char    DefaultDRCR
        bit     RequiresApproval
        bit     AllowNightAudit
        bit     AllowManualPosting
    }

    FolioHeader {
        int     FolioHeaderId   PK
        int     ReservationId   FK
        char    Status
        bit     IsLocked
        string  InvoiceNo
    }

    FolioChargers {
        int      FolioChargerId     PK
        int      FolioHeaderId      FK
        int      ChargeCodeId       FK
        char     ChargeCodeCategory
        date     BusinessDate
        decimal  Amount
        char     DRCR
        string   Description
        bit      IsNightAuditPosting
        bit      IsVoided
        int      ParentChargeId     FK
        bool     GLPosted
    }

    FolioBalance {
        int     FolioBalanceId  PK
        int     FolioHeaderId   FK
        decimal CurrentBalance
    }

    GLPostingQueue {
        int     QueueId         PK
        int     FolioChargerId  FK
        string  GLAccountCode
        char    DRCR
        decimal Amount
        string  Status
    }

    GLAccountMapping {
        int     MappingId           PK
        string  BlockCode
        char    ChargeCodeCategory
        int     TaxTypeId           FK
        string  GLAccountCode
        char    DefaultDRCR
    }

    ChargeCode         ||--o{ FolioChargers      : "defines"
    TaxProfile         ||--o{ TaxProfileDetail   : "contains"
    TaxType            ||--o{ TaxProfileDetail   : "in"
    TaxProfile         ||--o{ ChargeCode         : "applied by"
    FolioHeader        ||--o{ FolioChargers      : "has"
    FolioChargers      }o--o| FolioChargers      : "parent"
    FolioHeader        ||--|| FolioBalance       : "balance"
    FolioChargers      ||--o{ GLPostingQueue     : "queues"
    GLAccountMapping   ||--o{ GLPostingQueue     : "maps to"
    TaxType            ||--o{ GLAccountMapping   : "GL account"
```

---

## Part 7: What Happens on the Folio After All Postings

```
FOLIO STATEMENT — Room 205 | Guest: Klaus Müller | 10-Mar to 14-Mar

  ──────────────────────────────────────────────────────────────────────
  DATE     DESCRIPTION                           AMOUNT     BALANCE
  ──────────────────────────────────────────────────────────────────────
  10-Mar   Room Charge (Standard)                +10,000    10,000
  10-Mar   Service Charge 9%                     +   900    10,900
  10-Mar   VAT 12% (compound on 10,900)          + 1,308    12,208
  10-Mar   Tourism Dev Levy (fixed)              +   200    12,408
  10-Mar   Dinner — Restaurant                   + 4,500    16,908
  10-Mar   Service Charge 10% (F&B)              +   450    17,358
  10-Mar   VAT 12% on F&B 4,950                 +   594    17,952
  11-Mar   Room Charge                           +10,000    27,952
  11-Mar   Service Charge 9%                     +   900    28,852
  11-Mar   VAT 12%                               + 1,308    30,160
  11-Mar   Tourism Dev Levy                      +   200    30,360
  11-Mar   Corporate Discount — Room Rate        - 2,000    28,360
  11-Mar   Minibar                               +   850    29,210
  12-Mar   Room Charge                           +10,000    39,210
  12-Mar   Service Charge 9%                     +   900    40,110
  12-Mar   VAT 12%                               + 1,308    41,418
  12-Mar   Tourism Dev Levy                      +   200    41,618
  12-Mar   Management Allowance (AC complaint)   - 5,000    36,618
  12-Mar   Tax Removal — SvcChg Mar-10           -   900    35,718
  13-Mar   Room Charge                           +10,000    45,718
  13-Mar   Service Charge 9%                     +   900    46,618
  13-Mar   VAT 12%                               + 1,308    47,926
  13-Mar   Tourism Dev Levy                      +   200    48,126
  13-Mar   Advance Deposit Applied (USD 500@100) -50,000    -1,874  ← CREDIT
  ──────────────────────────────────────────────────────────────────────
  BALANCE DUE:                                             -1,874
  ⚠ CREDIT BALANCE — Hotel owes guest LKR 1,874
  ──────────────────────────────────────────────────────────────────────

  FolioBalance.CurrentBalance = -1,874
  Front desk: refund 1,874 to guest OR apply to additional charges
```

### The Query That Builds This Display

```sql
SELECT
    fc.BusinessDate,
    fc.Description,
    fc.Amount,
    SUM(fc.Amount) OVER (
        PARTITION BY fc.FolioHeaderId
        ORDER BY fc.BusinessDate, fc.PostedOn, fc.FolioChargerId
        ROWS BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW
    ) AS RunningBalance
FROM FolioChargers fc
WHERE fc.FolioHeaderId = @FolioHeaderId
  AND fc.IsVoided = 0
ORDER BY fc.BusinessDate, fc.PostedOn, fc.FolioChargerId;
```

---

## Part 8: The Night Audit Batch — How It Calls the Engine

```sql
-- Night audit iterates all in-house reservations and calls the same engine
CREATE PROCEDURE NightAudit_Post_All_RoomCharges
    @PropertyId     INT,
    @BusinessDate   DATE,
    @AuditUserId    INT
AS
BEGIN
    SET NOCOUNT ON;

    -- Cursor over all INHOUSE reservations with open folios
    DECLARE @FolioHeaderId  INT,
            @ReservationId  INT,
            @RoomRate       DECIMAL(18,2),
            @RateChargeCode INT;

    DECLARE res_cursor CURSOR FOR
        SELECT
            fh.FolioHeaderId,
            rh.ReservationId,
            COALESCE(rrr.OverrideRate, rrr.RoomRate) AS RoomRate,
            cc.ChargeCodeId
        FROM ReservationHeader rh
        JOIN FolioHeader fh       ON rh.ReservationId = fh.ReservationId
        JOIN ReservationRoomRate rrr ON rh.ReservationId = rrr.ReservationId
                                     AND rrr.BusinessDate = @BusinessDate
        JOIN RatePlan rp          ON rh.RatePlanId = rp.RatePlanId
        JOIN ChargeCode cc        ON cc.PropertyId = @PropertyId
                                  AND cc.AllowNightAudit = 1
                                  AND cc.ChargeCodeCategory = 'R'
                                  AND cc.RatePlanId = rh.RatePlanId  -- rate-specific code
        WHERE rh.PropertyId = @PropertyId
          AND rh.Status = 'INHOUSE'
          AND fh.Status = 'O'
          AND fh.IsTaxExempt = 0;  -- exempt folios handled separately

    OPEN res_cursor;
    FETCH NEXT FROM res_cursor INTO @FolioHeaderId, @ReservationId, @RoomRate, @RateChargeCode;

    WHILE @@FETCH_STATUS = 0
    BEGIN
        -- Call the SAME posting engine for every room
        EXEC Folio_Post_Charge
            @FolioHeaderId    = @FolioHeaderId,
            @ChargeCodeId     = @RateChargeCode,
            @Amount           = @RoomRate,
            @BusinessDate     = @BusinessDate,
            @PostedByUserId   = @AuditUserId,
            @IsNightAuditPost = 1;

        -- Log each posting in NightAuditLog
        INSERT INTO NightAuditLog (PropertyId, BusinessDate, Step, Status, Message, RunOn)
        VALUES (@PropertyId, @BusinessDate, 'ROOM_CHARGE',
                'OK', 'Room charge posted — FolioHeaderId=' + CAST(@FolioHeaderId AS VARCHAR),
                GETDATE());

        FETCH NEXT FROM res_cursor INTO @FolioHeaderId, @ReservationId, @RoomRate, @RateChargeCode;
    END

    CLOSE res_cursor;
    DEALLOCATE res_cursor;
END
```

---

## Part 9: The Big Picture — One Engine, Everything Flows Through It

```
POSTING SOURCE              CHARGE CODE USED          WHAT HAPPENS
──────────────────────────  ───────────────────────   ──────────────────────────────────────────
Night audit (auto)          Room Revenue (1001)        Room + all taxes posted (SVC+VAT+TDL)
POS interface               F&B Restaurant (1010)      F&B + F&B taxes posted
POS interface               Minibar (1030)             F&B, no tax
Front desk manual           Laundry (1020)             Extra + taxes
Front desk manual           Advance Deposit (3001)     CR row, no tax, AdvDeposit marked APPLIED
Front desk manual           Discount (4001)            CR row, no tax
Front desk manual           Allowance (4002)           CR row, no tax, reason required
Manager override            Tax Removal (5001)         CR row, Category M, no new tax
Front desk                  Settlement Cash (2001)     CR row, folio closes
Front desk                  City Ledger Transfer (6001) CR row, CityLedgerAccount created
Night audit (auto)          Complimentary Offset (4003) CR row offsets comp room rate

EVERY ONE goes through:
  → Same SP
  → Same validation logic
  → Same tax calculation engine
  → Same FolioBalance update
  → Same GL queue

Add a new charge type:  INSERT a ChargeCode row.  Zero code changes.
Change a tax rate:      UPDATE TaxType.Rate.     Zero code changes.
Map to new GL account:  UPDATE GLAccountMapping.  Zero code changes.
```

---

*File: 29_Centralized_Posting_Engine_Room_Revenue_Tax_Refund_Rebate_Discount.md*
*Created: 2026-03-16*
*Project: Scienter Hotel ERP — Posting Engine Design*
*One SP handles all posting types. ChargeCode configuration drives all behavior.*
