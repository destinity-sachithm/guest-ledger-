-- =============================================
-- SP: DayEndSummary_ReservationMismatch
-- Purpose: Compare each reservation's postings between AI table and original
--          for a selected date. Only returns rows with differences.
-- =============================================
USE [HotelResWeb]
GO

IF EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'DayEndSummary_ReservationMismatch') AND type = N'P')
    DROP PROCEDURE DayEndSummary_ReservationMismatch
GO

CREATE PROCEDURE [dbo].[DayEndSummary_ReservationMismatch]
    @PropertyId     INT,
    @BusinessDate   DATE
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        ISNULL(A.ReservationHeaderID, O.ReservationHeaderID) AS ReservationHeaderID,
        ISNULL(A.ReservationNo, O.ReservationNo) AS ReservationNo,
        ISNULL(A.RoomNo, O.RoomNo) AS RoomNo,
        ISNULL(A.GuestName, O.GuestName) AS GuestName,
        -- AI values
        ISNULL(A.OpeningBalance, 0) AS Ai_OpeningBalance,
        ISNULL(A.RoomRev, 0) AS Ai_RoomRev,
        ISNULL(A.FnB, 0) AS Ai_FnB,
        ISNULL(A.ExtraRev, 0) AS Ai_ExtraRev,
        ISNULL(A.Discount, 0) AS Ai_Discount,
        ISNULL(A.Rebates, 0) AS Ai_Rebates,
        ISNULL(A.Deposits, 0) AS Ai_Deposits,
        ISNULL(A.DepositRefund, 0) AS Ai_DepositRefund,
        ISNULL(A.PostingIn, 0) AS Ai_PostingIn,
        ISNULL(A.PostingOut, 0) AS Ai_PostingOut,
        ISNULL(A.Settlements, 0) AS Ai_Settlements,
        ISNULL(A.TaxRemoval, 0) AS Ai_TaxRemoval,
        ISNULL(A.ClosingBalance, 0) AS Ai_ClosingBalance,
        -- Original values
        ISNULL(O.OpeningBalance, 0) AS Orig_OpeningBalance,
        ISNULL(O.RoomRev, 0) AS Orig_RoomRev,
        ISNULL(O.FnB, 0) AS Orig_FnB,
        ISNULL(O.ExtraRev, 0) AS Orig_ExtraRev,
        ISNULL(O.Discount, 0) AS Orig_Discount,
        ISNULL(O.Rebates, 0) AS Orig_Rebates,
        ISNULL(O.Deposits, 0) AS Orig_Deposits,
        ISNULL(O.DepositRefund, 0) AS Orig_DepositRefund,
        ISNULL(O.PostingIn, 0) AS Orig_PostingIn,
        ISNULL(O.PostingOut, 0) AS Orig_PostingOut,
        ISNULL(O.Settlements, 0) AS Orig_Settlements,
        ISNULL(O.TaxRemoval, 0) AS Orig_TaxRemoval,
        ISNULL(O.ClosingBalance, 0) AS Orig_ClosingBalance,
        -- Differences
        ISNULL(A.RoomRev, 0) - ISNULL(O.RoomRev, 0) AS Diff_RoomRev,
        ISNULL(A.FnB, 0) - ISNULL(O.FnB, 0) AS Diff_FnB,
        ISNULL(A.ExtraRev, 0) - ISNULL(O.ExtraRev, 0) AS Diff_ExtraRev,
        ISNULL(A.Discount, 0) - ISNULL(O.Discount, 0) AS Diff_Discount,
        ISNULL(A.Rebates, 0) - ISNULL(O.Rebates, 0) AS Diff_Rebates,
        ISNULL(A.Deposits, 0) - ISNULL(O.Deposits, 0) AS Diff_Deposits,
        ISNULL(A.DepositRefund, 0) - ISNULL(O.DepositRefund, 0) AS Diff_DepositRefund,
        ISNULL(A.PostingIn, 0) - ISNULL(O.PostingIn, 0) AS Diff_PostingIn,
        ISNULL(A.PostingOut, 0) - ISNULL(O.PostingOut, 0) AS Diff_PostingOut,
        ISNULL(A.Settlements, 0) - ISNULL(O.Settlements, 0) AS Diff_Settlements,
        ISNULL(A.TaxRemoval, 0) - ISNULL(O.TaxRemoval, 0) AS Diff_TaxRemoval,
        ISNULL(A.ClosingBalance, 0) - ISNULL(O.ClosingBalance, 0) AS Diff_ClosingBalance
    FROM (
        SELECT ReservationHeaderID, ReservationNo, RoomNo, GuestName,
               OpeningBalance, RoomRev, FnB, ExtraRev, Discount, Rebates,
               Deposits, DepositRefund, PostingIn, PostingOut, Settlements,
               TaxRemoval, ClosingBalance
        FROM DayEndSummaryGuestLedger_AiAgents WITH(NOLOCK)
        WHERE PropertyId = @PropertyId
          AND CONVERT(DATE, BusinessDate) = @BusinessDate
          AND IsActive = 1
    ) A
    FULL OUTER JOIN (
        SELECT ReservationHeaderID, ReservationNo, RoomNo, GuestName,
               OpeningBalance, RoomRev, FnB, ExtraRev, Discount, Rebates,
               Deposits, DepositRefund, PostingIn, PostingOut, Settlements,
               TaxRemoval, ClosingBalance
        FROM DayEndSummaryGuestLedger WITH(NOLOCK)
        WHERE PropertyId = @PropertyId
          AND CONVERT(DATE, BusinessDate) = @BusinessDate
    ) O ON A.ReservationHeaderID = O.ReservationHeaderID
    WHERE
        ABS(ISNULL(A.RoomRev, 0) - ISNULL(O.RoomRev, 0)) > 0.5
        OR ABS(ISNULL(A.FnB, 0) - ISNULL(O.FnB, 0)) > 0.5
        OR ABS(ISNULL(A.ExtraRev, 0) - ISNULL(O.ExtraRev, 0)) > 0.5
        OR ABS(ISNULL(A.Discount, 0) - ISNULL(O.Discount, 0)) > 0.5
        OR ABS(ISNULL(A.Rebates, 0) - ISNULL(O.Rebates, 0)) > 0.5
        OR ABS(ISNULL(A.Deposits, 0) - ISNULL(O.Deposits, 0)) > 0.5
        OR ABS(ISNULL(A.DepositRefund, 0) - ISNULL(O.DepositRefund, 0)) > 0.5
        OR ABS(ISNULL(A.Settlements, 0) - ISNULL(O.Settlements, 0)) > 0.5
        OR ABS(ISNULL(A.TaxRemoval, 0) - ISNULL(O.TaxRemoval, 0)) > 0.5
        OR ABS(ISNULL(A.ClosingBalance, 0) - ISNULL(O.ClosingBalance, 0)) > 0.5
    ORDER BY ISNULL(A.RoomNo, O.RoomNo)

END
GO
