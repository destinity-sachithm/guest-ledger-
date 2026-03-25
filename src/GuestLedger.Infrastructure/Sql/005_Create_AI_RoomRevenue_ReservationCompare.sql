-- =============================================
-- SP: AI_RoomRevenue_ReservationCompare
-- Purpose: For a selected property + date, compare each reservation's
--          room revenue from BreakUp (GL side) vs FolioDetails (FO side)
--          Returns ONLY reservations with differences > ±0.50
-- Based on: "RoomRev numinda ayya side.sql" (BreakUp) and "RoomRev our Side.sql" (Folio)
-- =============================================
USE [HotelResWeb]
GO

IF EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'AI_RoomRevenue_ReservationCompare') AND type = N'P')
    DROP PROCEDURE AI_RoomRevenue_ReservationCompare
GO

CREATE PROCEDURE [dbo].[AI_RoomRevenue_ReservationCompare]
    @PropertyId     INT,
    @BusinessDate   DATE
AS
BEGIN
    SET NOCOUNT ON;

    -- =============================================
    -- Get room charge code IDs (RevenueType = 'R')
    -- =============================================
    CREATE TABLE #RoomChargeCodes (Id INT NOT NULL)
    INSERT INTO #RoomChargeCodes
    SELECT Id FROM ChargeCodes WITH(NOLOCK) WHERE RevenueType = 'R'

    -- If RevenueType not populated, fallback to AccommodationChargeCodeId from FOSettings
    IF NOT EXISTS (SELECT 1 FROM #RoomChargeCodes)
    BEGIN
        INSERT INTO #RoomChargeCodes
        SELECT ISNULL(AccommodationChargeCodeId, 6) FROM FOSettings WITH(NOLOCK) WHERE PropertyId = @PropertyId
    END

    -- =============================================
    -- GL SIDE: FolioWisePostingBreakUp + Tax (per reservation)
    -- Based on "RoomRev numinda ayya side.sql"
    -- =============================================
    SELECT
        ReservationHeaderId,
        SUM(Amount) AS GL_RoomCharge
    INTO #GL_RoomRev
    FROM FolioWisePostingBreakUp WITH(NOLOCK)
    WHERE PropertyId = @PropertyId
      AND [Date] = @BusinessDate
      AND ChargeCodeId IN (SELECT Id FROM #RoomChargeCodes)
    GROUP BY ReservationHeaderId

    SELECT
        ReservationHeaderId,
        SUM(Amount) AS GL_RoomTax
    INTO #GL_RoomTax
    FROM FolioWisePostingBreakUpWiseTax WITH(NOLOCK)
    WHERE PropertyId = @PropertyId
      AND ChargeDate = @BusinessDate
      AND ChargeCodeId IN (SELECT Id FROM #RoomChargeCodes)
    GROUP BY ReservationHeaderId

    -- Combine GL: charge + tax
    SELECT
        ISNULL(R.ReservationHeaderId, T.ReservationHeaderId) AS ReservationHeaderId,
        ISNULL(R.GL_RoomCharge, 0) AS GL_RoomCharge,
        ISNULL(T.GL_RoomTax, 0) AS GL_RoomTax,
        ISNULL(R.GL_RoomCharge, 0) + ISNULL(T.GL_RoomTax, 0) AS GL_Total
    INTO #GL_Combined
    FROM #GL_RoomRev R
    FULL OUTER JOIN #GL_RoomTax T ON R.ReservationHeaderId = T.ReservationHeaderId

    -- =============================================
    -- FO SIDE: FolioDetails + FoliowiseTaxDetails (per reservation)
    -- Based on "RoomRev our Side.sql" + "RoomRev FoliowiseTaxDetails OUR Side.sql"
    -- =============================================

    -- Get all folio detail IDs for room charges on this date (Inhouse + CheckedOut)
    CREATE TABLE #FO_FolioLines (
        ReservationHeaderId INT,
        RefDocNo NVARCHAR(500),
        FolioDetailId BIGINT,
        ChargeAmount DECIMAL(18,10)
    )

    -- Inhouse reservations from FolioDetails
    INSERT INTO #FO_FolioLines
    SELECT A.Id, B.RefDocNo, B.FolioDetailId, B.ChargeAmount
    FROM InhouseReservationHeaders A WITH(NOLOCK)
    INNER JOIN FolioDetails B WITH(NOLOCK) ON A.ReservationNo = B.RefDocNo
    WHERE A.PropertyId = @PropertyId
      AND CONVERT(DATE, B.ChargeDate) = @BusinessDate
      AND B.IsDirectRoomPosting = 1
      AND B.ChargeCodeID IN (SELECT Id FROM #RoomChargeCodes)

    -- CheckedOut reservations from FolioDetails
    INSERT INTO #FO_FolioLines
    SELECT A.Id, B.RefDocNo, B.FolioDetailId, B.ChargeAmount
    FROM CheckedOutReservationHeaders A WITH(NOLOCK)
    INNER JOIN FolioDetails B WITH(NOLOCK) ON A.ReservationNo = B.RefDocNo
    WHERE A.PropertyId = @PropertyId
      AND CONVERT(DATE, B.ChargeDate) = @BusinessDate
      AND B.IsDirectRoomPosting = 1
      AND B.ChargeCodeID IN (SELECT Id FROM #RoomChargeCodes)

    -- Inhouse from FolioDetailsHistory
    INSERT INTO #FO_FolioLines
    SELECT A.Id, B.RefDocNo, B.FolioDetailId, B.ChargeAmount
    FROM InhouseReservationHeaders A WITH(NOLOCK)
    INNER JOIN FolioDetailsHistory B WITH(NOLOCK) ON A.ReservationNo = B.RefDocNo
    WHERE A.PropertyId = @PropertyId
      AND CONVERT(DATE, B.ChargeDate) = @BusinessDate
      AND B.IsDirectRoomPosting = 1
      AND B.ChargeCodeID IN (SELECT Id FROM #RoomChargeCodes)

    -- CheckedOut from FolioDetailsHistory
    INSERT INTO #FO_FolioLines
    SELECT A.Id, B.RefDocNo, B.FolioDetailId, B.ChargeAmount
    FROM CheckedOutReservationHeaders A WITH(NOLOCK)
    INNER JOIN FolioDetailsHistory B WITH(NOLOCK) ON A.ReservationNo = B.RefDocNo
    WHERE A.PropertyId = @PropertyId
      AND CONVERT(DATE, B.ChargeDate) = @BusinessDate
      AND B.IsDirectRoomPosting = 1
      AND B.ChargeCodeID IN (SELECT Id FROM #RoomChargeCodes)

    -- FO room charge total per reservation
    SELECT
        ReservationHeaderId,
        SUM(ChargeAmount) AS FO_RoomCharge
    INTO #FO_RoomRev
    FROM #FO_FolioLines
    GROUP BY ReservationHeaderId

    -- FO room tax per reservation (from FoliowiseTaxDetails + History)
    SELECT
        FL.ReservationHeaderId,
        SUM(T.Amount) AS FO_RoomTax
    INTO #FO_RoomTax
    FROM (
        SELECT FolioDetailId, Amount FROM FoliowiseTaxDetails WITH(NOLOCK)
        WHERE FolioDetailId IN (SELECT FolioDetailId FROM #FO_FolioLines)
        UNION ALL
        SELECT FolioDetailId, Amount FROM FoliowiseTaxDetailsHistory WITH(NOLOCK)
        WHERE FolioDetailId IN (SELECT FolioDetailId FROM #FO_FolioLines)
    ) T
    INNER JOIN #FO_FolioLines FL ON T.FolioDetailId = FL.FolioDetailId
    GROUP BY FL.ReservationHeaderId

    -- Combine FO: charge + tax
    SELECT
        ISNULL(R.ReservationHeaderId, T.ReservationHeaderId) AS ReservationHeaderId,
        ISNULL(R.FO_RoomCharge, 0) AS FO_RoomCharge,
        ISNULL(T.FO_RoomTax, 0) AS FO_RoomTax,
        ISNULL(R.FO_RoomCharge, 0) + ISNULL(T.FO_RoomTax, 0) AS FO_Total
    INTO #FO_Combined
    FROM #FO_RoomRev R
    FULL OUTER JOIN #FO_RoomTax T ON R.ReservationHeaderId = T.ReservationHeaderId

    -- =============================================
    -- COMPARE: GL vs FO per reservation
    -- Also get reservation details (room, guest name, reservation no)
    -- =============================================
    SELECT
        ISNULL(G.ReservationHeaderId, F.ReservationHeaderId) AS ReservationHeaderId,
        ISNULL(H1.ReservationNo, H2.ReservationNo) AS ReservationNo,
        ISNULL(
            (SELECT TOP 1 RoomCode FROM RoomDetails WITH(NOLOCK) WHERE Id = ISNULL(H1.RoomId, H2.RoomId)),
            'N/A'
        ) AS RoomNo,
        ISNULL(H1.GuestName, H2.GuestName) AS GuestName,
        -- GL values
        ISNULL(G.GL_RoomCharge, 0) AS GL_RoomCharge,
        ISNULL(G.GL_RoomTax, 0) AS GL_RoomTax,
        ISNULL(G.GL_Total, 0) AS GL_Total,
        -- FO values
        ISNULL(F.FO_RoomCharge, 0) AS FO_RoomCharge,
        ISNULL(F.FO_RoomTax, 0) AS FO_RoomTax,
        ISNULL(F.FO_Total, 0) AS FO_Total,
        -- Differences
        ISNULL(G.GL_RoomCharge, 0) - ISNULL(F.FO_RoomCharge, 0) AS Diff_RoomCharge,
        ISNULL(G.GL_RoomTax, 0) - ISNULL(F.FO_RoomTax, 0) AS Diff_RoomTax,
        ISNULL(G.GL_Total, 0) - ISNULL(F.FO_Total, 0) AS Diff_Total,
        -- Flags
        CASE WHEN ABS(ISNULL(G.GL_Total, 0) - ISNULL(F.FO_Total, 0)) > 0.5 THEN 1 ELSE 0 END AS HasMismatch
    FROM #GL_Combined G
    FULL OUTER JOIN #FO_Combined F ON G.ReservationHeaderId = F.ReservationHeaderId
    -- Get reservation details (try inhouse first, then checked out)
    LEFT JOIN (
        SELECT Id, ReservationNo, dbo.GetLatestRoomIdByReservationHeaderId(Id) AS RoomId,
               (SELECT TOP 1 ISNULL(B.FirstName+' ','')+ISNULL(B.LastName,'')
                FROM InHouseReservationProfiles A WITH(NOLOCK)
                INNER JOIN GuestProfiles B WITH(NOLOCK) ON A.GuestProfileId = B.Id
                INNER JOIN GuestProfileTypes C WITH(NOLOCK) ON C.Id = A.GuestProfileTypeId
                WHERE A.ReservationHeaderId = IH.Id AND C.IsMainGuest = 1) AS GuestName
        FROM InhouseReservationHeaders IH WITH(NOLOCK) WHERE PropertyId = @PropertyId
    ) H1 ON H1.Id = ISNULL(G.ReservationHeaderId, F.ReservationHeaderId)
    LEFT JOIN (
        SELECT Id, ReservationNo,
               (SELECT TOP 1 RoomId FROM CheckedOutReservationDetails WITH(NOLOCK)
                WHERE ReservationHeaderId = CO.Id ORDER BY ReservationDate DESC) AS RoomId,
               (SELECT TOP 1 ISNULL(B.FirstName+' ','')+ISNULL(B.LastName,'')
                FROM CheckedOutReservationProfiles A WITH(NOLOCK)
                INNER JOIN GuestProfiles B WITH(NOLOCK) ON A.GuestProfileId = B.Id
                INNER JOIN GuestProfileTypes C WITH(NOLOCK) ON C.Id = A.GuestProfileTypeId
                WHERE A.ReservationHeaderId = CO.Id AND C.IsMainGuest = 1) AS GuestName
        FROM CheckedOutReservationHeaders CO WITH(NOLOCK) WHERE PropertyId = @PropertyId
    ) H2 ON H2.Id = ISNULL(G.ReservationHeaderId, F.ReservationHeaderId) AND H1.Id IS NULL
    WHERE
        -- Only return reservations that exist in at least one side
        (G.ReservationHeaderId IS NOT NULL OR F.ReservationHeaderId IS NOT NULL)
    ORDER BY
        CASE WHEN ABS(ISNULL(G.GL_Total, 0) - ISNULL(F.FO_Total, 0)) > 0.5 THEN 0 ELSE 1 END, -- mismatches first
        ISNULL(H1.ReservationNo, H2.ReservationNo)

    -- CLEANUP
    DROP TABLE #RoomChargeCodes
    DROP TABLE #GL_RoomRev
    DROP TABLE #GL_RoomTax
    DROP TABLE #GL_Combined
    DROP TABLE #FO_FolioLines
    DROP TABLE #FO_RoomRev
    DROP TABLE #FO_RoomTax
    DROP TABLE #FO_Combined

END
GO
