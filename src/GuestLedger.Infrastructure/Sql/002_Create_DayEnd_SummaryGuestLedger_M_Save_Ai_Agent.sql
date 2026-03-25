-- =============================================
-- SP: DayEnd_SummaryGuestLedger_M_Save_Ai_Agent
-- Same logic as DayEnd_SummaryGuestLedger_M_Save
-- OPTIMIZATIONS (logic unchanged):
--   1. Pre-load ChargeCodes by RevenueType (avoid querying ChargeCodes ~10 times per reservation)
--   2. Pre-load RoomDetails for room code lookup (avoid per-reservation RoomDetails query)
--   3. Use #tempFolioDetails for "bills not in folio" check (avoid hitting FolioDetails/History per reservation)
--   4. Pre-load opening balances for all reservations at once
-- CHANGES from original:
--   - Inserts into DayEndSummaryGuestLedger_AiAgents
--   - Soft-delete instead of hard delete
--   - Added @RunId parameter
--   - Opening balance: AI table first, fallback to original
-- =============================================
USE [HotelResWeb]
GO

IF EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'DayEnd_SummaryGuestLedger_M_Save_Ai_Agent') AND type = N'P')
    DROP PROCEDURE DayEnd_SummaryGuestLedger_M_Save_Ai_Agent
GO

CREATE PROCEDURE [dbo].[DayEnd_SummaryGuestLedger_M_Save_Ai_Agent]
    @HotelDate  DATE,
    @UserId     INT,
    @PropertyId INT,
    @RunId      UNIQUEIDENTIFIER
AS
BEGIN

    DECLARE @HotelDateYesterday DATE
    SET @HotelDateYesterday = DATEADD(D,-1,@HotelDate)

    -- Soft-delete existing AI records for this date/property
    UPDATE DayEndSummaryGuestLedger_AiAgents
    SET IsActive = 0, DeactivatedAt = GETDATE()
    WHERE CONVERT(DATE, BusinessDate) = CONVERT(DATE, @HotelDate)
      AND PropertyId = @PropertyId
      AND IsActive = 1

    SET NOCOUNT ON;
    SET DATEFORMAT DMY

    DECLARE
    @BusinessDate   datetime,
    @RoomID         int,
    @RoomNo         varchar(50),
    @ReservationHeaderID    bigint,
    @ReservationNo  varchar(50),
    @GRCNO          varchar(50),
    @GuestName      varchar(300),
    @OpeningBalance money,
    @RoomRev        money,
    @Discount       money,
    @FnB            money,
    @ExtraRev       money,
    @Rebates        money,
    @Deposits       money,
    @DepositRefund  money,
    @PostingIn      money,
    @PostingOut     money,
    @Settlements    money,
    @ClosingBalance money,
    @SystemDate     datetime,
    @TaxRemoval     Money,
    @GainOrLoss     MONEY

    -- =============================================
    -- OPTIMIZATION 1: Pre-load ChargeCodes by RevenueType ONCE
    -- (Original queries ChargeCodes ~10 times per reservation inside the loop)
    -- =============================================
    CREATE TABLE #CC_R (Id INT NOT NULL)
    CREATE TABLE #CC_F (Id INT NOT NULL)
    CREATE TABLE #CC_E (Id INT NOT NULL)
    CREATE TABLE #CC_D (Id INT NOT NULL)
    CREATE TABLE #CC_A (Id INT NOT NULL)

    INSERT INTO #CC_R SELECT Id FROM ChargeCodes WITH(NOLOCK) WHERE RevenueType = 'R'
    INSERT INTO #CC_F SELECT Id FROM ChargeCodes WITH(NOLOCK) WHERE RevenueType = 'F'
    INSERT INTO #CC_E SELECT Id FROM ChargeCodes WITH(NOLOCK) WHERE RevenueType = 'E'
    INSERT INTO #CC_D SELECT Id FROM ChargeCodes WITH(NOLOCK) WHERE RevenueType = 'D'
    INSERT INTO #CC_A SELECT Id FROM ChargeCodes WITH(NOLOCK) WHERE RevenueType = 'A'

    -- =============================================
    -- OPTIMIZATION 2: Pre-load RoomDetails ONCE (for room code lookup inside loop)
    -- =============================================
    SELECT Id AS RoomId, RoomCode, ISNULL(ConciderForOccupancy, 0) AS ConciderForOccupancy, PropertyId
    INTO #tempRoomDetailsLookup
    FROM RoomDetails WITH(NOLOCK)
    WHERE PropertyId = @PropertyId

    -- =============================================
    -- Load Folio data (same as original)
    -- =============================================
    IF OBJECT_ID(N'tempdb..#tempFolioHeader') IS NOT NULL DROP TABLE #tempFolioHeader

    SELECT X.*
    INTO #tempFolioHeader
    FROM
    (
        SELECT *
        FROM FolioHeader with (nolock)
        WHERE FolioHeaderID IN (
            SELECT FolioHeaderID FROM FolioDetails with (nolock)
            WHERE CONVERT(DATE,ChargeDate) = CONVERT(DATE,@HotelDate)
        ) AND PropertyID=@PropertyId
        UNION
        SELECT *
        FROM FolioHeaderHistory with (nolock)
        WHERE FolioHeaderID IN (
            SELECT FolioHeaderID FROM FolioDetailsHistory with (nolock)
            WHERE CONVERT(DATE,ChargeDate) = CONVERT(DATE,@HotelDate)
        ) AND PropertyID=@PropertyId
    ) AS X

    IF OBJECT_ID(N'tempdb..#tempFolioDetails') IS NOT NULL DROP TABLE #tempFolioDetails

    SELECT X.*
    INTO #tempFolioDetails
    FROM
    (
        SELECT * FROM FolioDetails with (nolock)
        WHERE CONVERT(DATE,ChargeDate) = CONVERT(DATE,@HotelDate)
        UNION
        SELECT * FROM FolioDetailsHistory with (nolock)
        WHERE CONVERT(DATE,ChargeDate) = CONVERT(DATE,@HotelDate)
    ) AS X

    IF OBJECT_ID(N'tempdb..#tempFoliowiseTaxDetails') IS NOT NULL DROP TABLE #tempFoliowiseTaxDetails

    SELECT X.*
    INTO #tempFoliowiseTaxDetails
    FROM
    (
        SELECT * FROM FoliowiseTaxDetails with (nolock)
        WHERE FolioDetailID IN (SELECT FolioDetailID FROM #tempFolioDetails)
        UNION
        SELECT * FROM FoliowiseTaxDetailsHistory with (nolock)
        WHERE FolioDetailID IN (SELECT FolioDetailID FROM #tempFolioDetails)
    ) AS X

    IF OBJECT_ID(N'tempdb..#tempInhouseReservationHeadersGuestLedger') IS NOT NULL DROP TABLE #tempInhouseReservationHeadersGuestLedger

    -- =============================================
    -- OPTIMIZATION 3: Pre-load ALL RefDocNos that exist in folios (for "bills not in folio" check)
    -- (Original queries FolioDetails + FolioDetailsHistory + FolioHeader + FolioHeaderHistory per reservation)
    -- =============================================
    SELECT DISTINCT A.RefDocNo
    INTO #tempAllFolioRefDocNos
    FROM FolioDetails A WITH(NOLOCK)
    INNER JOIN FolioHeader B WITH(NOLOCK) ON A.FolioHeaderID = B.FolioHeaderID
    WHERE B.PropertyID = @PropertyId
    UNION
    SELECT DISTINCT A.RefDocNo
    FROM FolioDetailsHistory A WITH(NOLOCK)
    INNER JOIN FolioHeaderHistory B WITH(NOLOCK) ON A.FolioHeaderID = B.FolioHeaderID
    WHERE B.PropertyID = @PropertyId

    -- =============================================
    -- Build reservation list (same logic as original, unchanged)
    -- =============================================
    CREATE TABLE #TempTableForGettingLastReservationDetailsOFDummyRooms
    (
        ReservationHeaderId INT,
        ReservationDate DATE,
        RoomId INT
    )

    INSERT INTO #TempTableForGettingLastReservationDetailsOFDummyRooms
    (ReservationHeaderId, ReservationDate, RoomId)
    SELECT DISTINCT
    B.ReservationHeaderId, MAX(B.ReservationDate), B.RoomId
    FROM CheckedOutReservationHeaders A with (nolock)
    INNER JOIN CheckedOutReservationDetails B with (nolock) ON B.ReservationHeaderId = A.Id
    INNER JOIN RoomDetails C with (nolock) ON C.Id = B.RoomId
    WHERE CONVERT(DATE,@HotelDate) BETWEEN CONVERT(DATE,A.Arrival) AND CONVERT(DATE,A.CheckOutTxnDateTime)
    AND A.PropertyId=@PropertyId AND C.ConciderForOccupancy = 0
    GROUP BY B.ReservationHeaderId, B.RoomId
    UNION
    SELECT DISTINCT A.Id, MAX(B.ReservationDate), B.RoomId
    FROM InhouseReservationHeaders A with (nolock)
    INNER JOIN InHouseReservationDetails B with (nolock) ON A.Id = B.ReservationHeaderId
    INNER JOIN RoomDetails C with (nolock) ON C.Id = B.RoomId
    WHERE ISNULL(C.ConciderForOccupancy,0) = 0 AND A.PropertyId=@PropertyId
    GROUP BY A.Id, B.RoomId

    SELECT DISTINCT *
    INTO #tempCheckedOutReservationDetails
    FROM
    (
    SELECT DISTINCT A.ReservationHeaderId, MAX(A.ReservationDate) As ReservationDate, MAX(RoomId) RoomId
    FROM CheckedOutReservationDetails A with (nolock)
    INNER JOIN CheckedOutReservationHeaders B with (nolock) ON A.ReservationHeaderId = B.Id AND CONVERT(date, A.ReservationDate) = DATEADD(DAY, -1, CONVERT(date, B.Departure))
    INNER JOIN RoomDetails C with (nolock) ON A.RoomID = C.ID
    WHERE CONVERT(DATE,B.Departure) = CONVERT(DATE,@HotelDate) AND B.PropertyId=@PropertyId AND C.ConciderForOccupancy <> 0
    GROUP BY A.ReservationHeaderId
    UNION
    SELECT DISTINCT A.ReservationHeaderId, MAX(A.ReservationDate), MAX(RoomId)
    FROM CheckedOutReservationDetails A with (nolock)
    INNER JOIN CheckedOutReservationHeaders B with (nolock) ON A.ReservationHeaderId = B.Id AND CONVERT(DATE,A.ReservationDate) = CONVERT(DATE,@HotelDate)
    WHERE CONVERT(DATE,A.ReservationDate) = CONVERT(DATE,@HotelDate) AND B.PropertyId=@PropertyId
    GROUP BY A.ReservationHeaderId
    UNION
    SELECT DISTINCT B.Id, MAX(C.Chargedate), MAX(C.RoomId)
    FROM CheckedOutReservationHeaders B with (nolock)
    INNER JOIN #tempFolioDetails C WITH(NOLOCK) ON B.ReservationNO = C.RefDoCNO
    WHERE CONVERT(DATE,C.Chargedate) > B.Departure
    GROUP BY B.Id
    UNION
    SELECT DISTINCT A.ReservationHeaderId, MAX(@HotelDate), MAX(RoomId)
    FROM #TempTableForGettingLastReservationDetailsOFDummyRooms A with (nolock)
    INNER JOIN CheckedOutReservationHeaders B with (nolock) ON A.ReservationHeaderId = B.Id
    INNER JOIN RoomDetails C with (nolock) ON A.RoomID = C.ID
    WHERE CONVERT(DATE,@HotelDate) BETWEEN CONVERT(DATE,B.Arrival) AND CONVERT(DATE,B.CheckOutTxnDateTime)
    AND B.PropertyId=@PropertyId AND C.ConciderForOccupancy = 0
    GROUP BY A.ReservationHeaderId
    ) As X

    DELETE T FROM #tempCheckedOutReservationDetails AS T
    INNER JOIN (SELECT ReservationHeaderId FROM #tempCheckedOutReservationDetails GROUP BY ReservationHeaderId HAVING COUNT(*) > 1) AS G ON G.ReservationHeaderId = T.ReservationHeaderId
    INNER JOIN #TempTableForGettingLastReservationDetailsOFDummyRooms AS D ON D.ReservationHeaderId = T.ReservationHeaderId
    WHERE T.RoomId <> D.RoomId;

    ;WITH x AS (
        SELECT T.*, ROW_NUMBER() OVER (PARTITION BY T.ReservationHeaderId ORDER BY T.ReservationDate DESC, T.RoomId DESC) AS rn
        FROM #tempCheckedOutReservationDetails AS T
        WHERE EXISTS (SELECT 1 FROM #TempTableForGettingLastReservationDetailsOFDummyRooms AS D WHERE D.ReservationHeaderId = T.ReservationHeaderId AND D.RoomId = T.RoomId)
    )
    DELETE FROM x WHERE rn > 1;

    CREATE TABLE #tempInhouseReservationHeadersGuestLedger
    (
        RowId INT IDENTITY(1,1), Id BIGINT, ReservationNo NVARCHAR(250), GRCNo NVARCHAR(250),
        Arrival DATE, RoomId INT, ReservationDate DATE, RECORDIN NVARCHAR(25)
    )

    INSERT INTO #tempInhouseReservationHeadersGuestLedger (Id, ReservationNo, GRCNo, Arrival, RoomId, ReservationDate, RECORDIN)
    SELECT X.* FROM
    (
        SELECT DISTINCT A.Id, A.ReservationNo, A.GRCNo, A.Arrival, B.RoomId, B.ReservationDate, 'I' AS RECORDIN
        FROM InhouseReservationHeaders A with (nolock)
        INNER JOIN InHouseReservationDetails B with (nolock) ON A.Id = B.ReservationHeaderId AND CONVERT(DATE,ReservationDate) = CONVERT(DATE,@HotelDate)
        INNER JOIN RoomDetails C with (nolock) ON C.Id = B.RoomId
        WHERE A.ID NOT IN (SELECT ReservationHeaderId FROM #TempTableForGettingLastReservationDetailsOFDummyRooms WITH(NOLOCK))
        AND CONVERT(DATE,ReservationDate) = CONVERT(DATE,@HotelDate) AND ISNULL(C.ConciderForOccupancy,0) = 1 AND A.PropertyId=@PropertyId
        UNION
        SELECT DISTINCT A.Id, A.ReservationNo, A.GRCNo, A.Arrival, B.RoomId, B.ReservationDate, 'C'
        FROM CheckedOutReservationHeaders A with (nolock)
        INNER JOIN #tempCheckedOutReservationDetails B with (nolock) ON A.Id = B.ReservationHeaderId
        WHERE CONVERT(DATE,A.Departure) = CONVERT(DATE,@HotelDate) AND A.PropertyId=@PropertyId
        UNION
        SELECT DISTINCT A.Id, A.ReservationNo, A.GRCNo, A.Arrival, B.RoomId, B.ReservationDate, 'C'
        FROM CheckedOutReservationHeaders A with (nolock)
        INNER JOIN #tempCheckedOutReservationDetails B with (nolock) ON A.Id = B.ReservationHeaderId
        WHERE CONVERT(DATE,B.ReservationDate) = CONVERT(DATE,@HotelDate) AND A.PropertyId=@PropertyId
        UNION
        SELECT DISTINCT A.Id, A.ReservationNo, A.GRCNo, A.Arrival, B.RoomId, B.ReservationDate, 'C'
        FROM CheckedOutReservationHeaders A with (nolock)
        INNER JOIN #tempCheckedOutReservationDetails B with (nolock) ON A.Id = B.ReservationHeaderId
        INNER JOIN RoomDetails C with (nolock) ON B.RoomID = C.ID
        WHERE CONVERT(DATE,@HotelDate) BETWEEN CONVERT(DATE,A.Arrival) AND CONVERT(DATE,A.CheckOutTxnDateTime)
        AND C.ConciderForOccupancy = 0 AND A.PropertyId=@PropertyId
        UNION
        SELECT DISTINCT A.Id, A.ReservationNo, A.GRCNo, A.Arrival, B.RoomId, @HotelDate, 'P'
        FROM InhouseReservationHeaders A with (nolock)
        INNER JOIN #TempTableForGettingLastReservationDetailsOFDummyRooms B with (nolock) ON A.Id = B.ReservationHeaderId
        INNER JOIN RoomDetails C with (nolock) ON C.Id = B.RoomId
        WHERE ISNULL(C.ConciderForOccupancy,0) = 0 AND A.PropertyId=@PropertyId
    ) AS X

    DROP TABLE #tempCheckedOutReservationDetails

    -- =============================================
    -- OPTIMIZATION 4: Pre-load opening balances for ALL reservations at once
    -- (Original queries DayEndSummaryGuestLedger per reservation)
    -- =============================================
    -- Deduplicate reservation list first (keep first RowId per Id)
    ;WITH dupes AS (
        SELECT *, ROW_NUMBER() OVER (PARTITION BY Id ORDER BY RowId) AS rn
        FROM #tempInhouseReservationHeadersGuestLedger
    )
    DELETE FROM dupes WHERE rn > 1

    SELECT
        R.Id AS ReservationHeaderId,
        ISNULL(
            (SELECT TOP 1 ISNULL(ClosingBalance, 0) FROM DayEndSummaryGuestLedger_AiAgents WITH(NOLOCK)
             WHERE ReservationHeaderID = R.Id AND CONVERT(DATE,BusinessDate) = @HotelDateYesterday
             AND PropertyId = @PropertyId AND IsActive = 1 ORDER BY Id DESC),
            ISNULL(
                (SELECT TOP 1 ISNULL(ClosingBalance, 0) FROM DayEndSummaryGuestLedger WITH(NOLOCK)
                 WHERE ReservationHeaderID = R.Id AND CONVERT(DATE,BusinessDate) = @HotelDateYesterday
                 AND PropertyId = @PropertyId ORDER BY Id DESC),
            0)
        ) AS OpeningBalance
    INTO #tempOpeningBalances
    FROM #tempInhouseReservationHeadersGuestLedger R

    -- =============================================
    -- WHILE loop (same logic, but reads from pre-loaded temp tables where possible)
    -- =============================================
    DECLARE @RowCount INT
    SELECT @RowCount = COUNT(*) FROM #tempInhouseReservationHeadersGuestLedger

    DECLARE @RowId INT = 1
    DECLARE @Arrival DATE
    DECLARE @CurrentReservationHeaderId INT = 0

    CREATE TABLE #TempExtraPostingDetailsInGuestLedger
    (
        ReservationHeaderId BIGINT, ChargeDate DATE, ChargeCodeID INT,
        IsBillToRoom BIT, ChargeAmount DECIMAL(18,8), DRCR NVARCHAR(50),
        DocumentNo NVARCHAR(250), IsRebate BIT
    )

    WHILE @RowId <= @RowCount
    BEGIN

        SELECT
        @CurrentReservationHeaderId = Id,
        @BusinessDate = @HotelDate,
        @RoomID = RoomId,
        @ReservationHeaderID = Id,
        @Arrival = Arrival,
        @ReservationNo = ReservationNo,
        @GRCNO = ISNULL(GRCNo,'N/A')
        FROM #tempInhouseReservationHeadersGuestLedger
        WHERE RowId = @RowId

        -- OPTIMIZED: Room code from pre-loaded temp table (not RoomDetails table)
        SET @RoomNo = ISNULL((SELECT TOP 1 RoomCode FROM #tempRoomDetailsLookup WHERE RoomId = @RoomID), 'N/A')

        IF EXISTS (
            (SELECT 1 FROM #tempRoomDetailsLookup WHERE RoomId = @RoomID AND ConciderForOccupancy = 0)  -- OPTIMIZED
            INTERSECT
            (SELECT 1 FROM InhouseReservationHeaders WITH(NOLOCK) WHERE ID = @CurrentReservationHeaderId AND Departure <= @HotelDate)
        )
        BEGIN
            UPDATE InhouseReservationHeaders
            SET Departure = DATEADD(DAY, 1, @HotelDate)
            WHERE ID = @CurrentReservationHeaderId;
        END

        TRUNCATE TABLE #TempExtraPostingDetailsInGuestLedger

        INSERT INTO #TempExtraPostingDetailsInGuestLedger
        (ReservationHeaderId, ChargeDate, ChargeCodeID, IsBillToRoom, ChargeAmount, DRCR, DocumentNo, IsRebate)
        SELECT ISNULL(OriginalReservationHeaderId,ReservationHeaderId), ChargeDate, ChargeCodeId, IsBillToRoom, ChargeAmount, DRCR, DocumentNo, IsRebate
        FROM ExtraPostingDetails with (nolock)
        WHERE PropertyId = @PropertyId
        AND ISNULL(OriginalReservationHeaderId,ReservationHeaderId) = @CurrentReservationHeaderId
        AND CONVERT(DATE,ChargeDate) = CONVERT(DATE,@HotelDate)

        -- OPTIMIZED: Use pre-loaded #tempAllFolioRefDocNos instead of querying 4 tables per reservation
        DELETE A
        FROM #TempExtraPostingDetailsInGuestLedger A
        LEFT JOIN #tempAllFolioRefDocNos B ON A.DocumentNo = B.RefDocNo
        WHERE B.RefDocNo IS NULL

        SET @GuestName = ISNULL((
        SELECT TOP 1 GuestName FROM (
            SELECT TOP 1 (ISNULL(B.FirstName+' ',''))+(ISNULL(B.LastName,'')) AS GuestName
            FROM InHouseReservationProfiles A WITH (NOLOCK)
            INNER JOIN GuestProfiles B WITH (NOLOCK) ON A.GuestProfileId = B.Id
            INNER JOIN GuestProfileTypes C WITH (NOLOCK) ON C.Id = A.GuestProfileTypeId
            WHERE A.ReservationHeaderId = @CurrentReservationHeaderId AND A.PropertyId = @PropertyId AND C.IsMainGuest = 1
            ORDER BY C.IsMainGuest DESC
            UNION
            SELECT TOP 1 (ISNULL(B.FirstName+' ',''))+(ISNULL(B.LastName,''))
            FROM CheckedOutReservationProfiles A WITH (NOLOCK)
            INNER JOIN GuestProfiles B WITH (NOLOCK) ON A.GuestProfileId = B.Id
            INNER JOIN GuestProfileTypes C WITH (NOLOCK) ON C.Id = A.GuestProfileTypeId
            WHERE A.ReservationHeaderId = @CurrentReservationHeaderId AND A.PropertyId = @PropertyId AND C.IsMainGuest = 1
            ORDER BY C.IsMainGuest DESC
        ) AS CombinedResults), 'N/A');

        -- OPTIMIZED: Read opening balance from pre-loaded temp table
        SELECT @OpeningBalance = ISNULL(OpeningBalance, 0)
        FROM #tempOpeningBalances
        WHERE ReservationHeaderId = @CurrentReservationHeaderId

        IF @OpeningBalance IS NULL SET @OpeningBalance = 0

        SET @RoomRev =(
                        (
                            SELECT SUM(ISNULL(ChargeAmount,0))
                            FROM #tempFolioHeader A with (nolock)
                            INNER JOIN #tempFolioDetails B with (nolock) ON A.FolioHeaderID = B.FolioHeaderID
                            WHERE B.RefDocNo = @ReservationNo
                            AND CONVERT(DATE,ChargeDate) = CONVERT(DATE,@HotelDate)
                            AND B.IsDirectRoomPosting = 1
                            AND B.ChargeCodeID IN (SELECT Id FROM #CC_R)  -- OPTIMIZED
                        )+
                        (
                            SELECT SUM(ISNULL(C.Amount,0))
                            FROM #tempFolioHeader A with (nolock)
                            INNER JOIN #tempFolioDetails B with (nolock) ON A.FolioHeaderID = B.FolioHeaderID
                            INNER JOIN #tempFoliowiseTaxDetails C with (nolock) ON C.FolioDetailID = B.FolioDetailID
                            WHERE B.RefDocNo = @ReservationNo
                            AND CONVERT(DATE,ChargeDate) = CONVERT(DATE,@HotelDate)
                            AND B.IsDirectRoomPosting = 1
                            AND B.ChargeCodeID IN (SELECT Id FROM #CC_R)  -- OPTIMIZED
                        )
                    )

        SET @Discount =(
            SELECT ISNULL(SUM(ISNULL(A.ChargeAmount,0)),0)
            FROM #TempExtraPostingDetailsInGuestLedger A
            WHERE A.ChargeCodeID IN (SELECT Id FROM #CC_D)  -- OPTIMIZED
        )

        SET @FnB =(
                    SELECT ISNULL(SUM(ISNULL(A.ChargeAmount,0)),0)
                    FROM #TempExtraPostingDetailsInGuestLedger A
                    WHERE A.ChargeCodeID IN (SELECT Id FROM #CC_F)  -- OPTIMIZED
                    AND A.ChargeAmount >= 0 AND A.IsRebate <> 1
                )

        SET @ExtraRev =(
                    SELECT ISNULL(SUM(ISNULL(A.ChargeAmount,0)),0)
                    FROM #TempExtraPostingDetailsInGuestLedger A
                    WHERE A.ChargeCodeID IN (SELECT Id FROM #CC_E)  -- OPTIMIZED
                    AND A.DRCR = 'D' AND A.IsBillToRoom = 1 AND A.ChargeAmount >= 0
                )

        SET @Rebates =(
                    SELECT ISNULL(SUM(ISNULL(A.ChargeAmount,0)),0)
                    FROM #TempExtraPostingDetailsInGuestLedger A
                    WHERE A.IsRebate = 1
                )

        SET @Deposits = (
                    SELECT ISNULL(SUM(ISNULL(A.ChargeAmount,0)),0)
                    FROM #TempExtraPostingDetailsInGuestLedger A
                    WHERE A.ChargeCodeID IN (SELECT Id FROM #CC_A)  -- OPTIMIZED
                    AND A.DRCR = 'C'
                )

        SET @Deposits = ISNULL(@Deposits,0) + (
                                SELECT ISNULL(SUM(ISNULL(ChargeAmount,0)),0)
                                FROM ExtraPostingDetails with (nolock)
                                WHERE PropertyId = @PropertyId
                                AND ISNULL(OriginalReservationHeaderId,ReservationHeaderId) = @CurrentReservationHeaderId
                                AND ISNULL(OriginalReservationHeaderId,ReservationHeaderId)<>16292
                                AND CONVERT(DATE,ChargeDate) < CONVERT(DATE,@HotelDate)
                                AND CONVERT(DATE,@HotelDate) = CONVERT(DATE,@Arrival)
                                AND ChargeCodeID IN (SELECT Id FROM #CC_A)  -- OPTIMIZED
                                AND DRCR = 'C'
                            )

        SET @DepositRefund = (
                        SELECT ISNULL(SUM(ISNULL(A.ChargeAmount,0)),0)
                        FROM #TempExtraPostingDetailsInGuestLedger A
                        WHERE A.ChargeCodeID IN (SELECT Id FROM #CC_A)  -- OPTIMIZED
                        AND A.DRCR = 'D'
                    )

        SET @DepositRefund = ISNULL(@DepositRefund,0) +
                            (
                                SELECT ISNULL(SUM(ISNULL(ChargeAmount,0)),0)
                                FROM ExtraPostingDetails with (nolock)
                                WHERE PropertyId = @PropertyId
                                AND ISNULL(OriginalReservationHeaderId,ReservationHeaderId) = @CurrentReservationHeaderId
                                AND CONVERT(DATE,ChargeDate) < CONVERT(DATE,@HotelDate)
                                AND CONVERT(DATE,@HotelDate) = CONVERT(DATE,@Arrival)
                                AND ChargeCodeID IN (SELECT Id FROM #CC_A)  -- OPTIMIZED
                                AND DRCR = 'D'
                            )

        SET @TaxRemoval = (
                        SELECT SUM([Amount])
                        FROM [dbo].[TaxRemovedFoliowiseTaxDetailItems] WITH(NOLOCK)
                        WHERE [ReservationHeaderId]=@CurrentReservationHeaderId
                        AND CONVERT(DATE,HotelDate) = CONVERT(DATE,@HotelDate)
                        AND ChargeCodeID NOT IN (SELECT Id FROM #CC_R)  -- OPTIMIZED
        )

        SET @PostingIn  = (SELECT SUM(ISNULL(TransferTotal,0)) FROM [Folio_TransferLog] with (nolock) WHERE ISNULL(TransferToReservationHeaderId,0) = @CurrentReservationHeaderId AND CONVERT(DATE,HotelDate) = CONVERT(DATE,@HotelDate) AND PropertyId=@PropertyId)
        SET @PostingOut = (SELECT (SUM(ISNULL(TransferTotal,0))*-1) FROM [Folio_TransferLog] with (nolock) WHERE ISNULL(ReservationHeaderId,0) = @CurrentReservationHeaderId AND CONVERT(DATE,HotelDate) = CONVERT(DATE,@HotelDate) AND PropertyId=@PropertyId)

        SET @Settlements = (
                            SELECT SUM(ISNULL(PaidAmount,0))
                            FROM BillSettlementDetails A with (nolock)
                            WHERE CONVERT(DATE,ChargeDate) = CONVERT(DATE,@HotelDate)
                            AND A.ReservationHeaderID = @CurrentReservationHeaderId
                            AND A.PropertyID=@PropertyId
                        )

        SET @GainOrLoss = (
                            SELECT SUM(ISNULL(ConRateGainOrLoss,0))
                            FROM BillSettlementDetails A with (nolock)
                            WHERE CONVERT(DATE,ChargeDate) = CONVERT(DATE,@HotelDate)
                            AND A.ReservationHeaderID = @CurrentReservationHeaderId
                            AND A.PropertyID=@PropertyId
                        )

        SET @ClosingBalance = (
                        ISNULL(@OpeningBalance,0)
                        +ISNULL(@RoomRev,0)
                        +ISNULL(@FnB,0)
                        +ISNULL(@ExtraRev,0)
                        +ISNULL(@Rebates,0)
                        +ISNULL(@Deposits,0)
                        +ISNULL(@DepositRefund,0)
                        +ISNULL(@PostingIn,0)
                        +ISNULL(@PostingOut,0)
                        +ISNULL(@Discount,0)
                        -ISNULL(@Settlements,0)
                        -ISNULL(@TaxRemoval,0)
                        +ISNULL(@GainOrLoss,0)
        )

        SET @SystemDate = GETDATE()

        INSERT INTO DayEndSummaryGuestLedger_AiAgents
        (BusinessDate, RoomID, RoomNo, ReservationHeaderID, ReservationNo, GRCNO, GuestName,
         OpeningBalance, RoomRev, FnB, ExtraRev, Rebates, Deposits, DepositRefund,
         PostingIn, PostingOut, Settlements, GainOrLoss, ClosingBalance, SystemDate, UserId,
         Discount, PropertyId, TaxRemoval,
         IsActive, RunId, ProcessedByUserId)
        VALUES
        (@BusinessDate, @RoomID, @RoomNo, @ReservationHeaderID, @ReservationNo, @GRCNO, @GuestName,
         ISNULL(@OpeningBalance,0), ISNULL(@RoomRev,0), ISNULL(@FnB,0), ISNULL(@ExtraRev,0),
         ISNULL(@Rebates,0), ISNULL(@Deposits,0), ISNULL(@DepositRefund,0),
         ISNULL(@PostingIn,0), ISNULL(@PostingOut,0), ISNULL(@Settlements,0), ISNULL(@GainOrLoss,0),
         ISNULL(@ClosingBalance,0), @SystemDate, @UserId,
         ISNULL(@Discount,0), @PropertyId, ISNULL(@TaxRemoval,0),
         1, @RunId, @UserId)

        SET @RowId = @RowId + 1
    END

    -- CLEANUP
    DROP TABLE #TempTableForGettingLastReservationDetailsOFDummyRooms
    DROP TABLE #TempExtraPostingDetailsInGuestLedger
    DROP TABLE #tempInhouseReservationHeadersGuestLedger
    DROP TABLE #tempFolioHeader
    DROP TABLE #tempFolioDetails
    DROP TABLE #tempFoliowiseTaxDetails
    DROP TABLE #tempOpeningBalances
    DROP TABLE #tempAllFolioRefDocNos
    DROP TABLE #tempRoomDetailsLookup
    DROP TABLE #CC_R
    DROP TABLE #CC_F
    DROP TABLE #CC_E
    DROP TABLE #CC_D
    DROP TABLE #CC_A

END
GO
