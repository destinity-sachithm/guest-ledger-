-- =============================================
-- SP: DayEndSummary_InhouseRevenueMissMatch
-- Based on: DayEndSummary_InhouseRevenueMissMatch_Send_Mail
-- Compares: AI Guest Ledger table vs eFinancials GL (AccTxnDetails)
-- NO email — returns result sets for display
-- Returns:
--   Result 1: #TempAll (day-by-day GL vs AI comparison)
--   Result 2: #TotalRev (revenue type totals with GL value, FO value, diff)
-- =============================================
USE [HotelResWeb]
GO

IF EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'DayEndSummary_InhouseRevenueMissMatch') AND type = N'P')
    DROP PROCEDURE DayEndSummary_InhouseRevenueMissMatch
GO

CREATE PROCEDURE [dbo].[DayEndSummary_InhouseRevenueMissMatch]
    @PropertyID INT,
    @DateFrom   DATE,
    @DateTo     DATE
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @DateStart DATE = @DateFrom
    DECLARE @DateEndDate DATE = @DateTo
    DECLARE @DateEnd DATE

    CREATE TABLE #TempAll
    (
        BusinessDate        Date,
        Gl_Room_Rev         Money,
        RoomRev             Money,
        Diff_RoomRev        Money,
        Gl_ExtraANDRest     Money,
        RestAndExtra        Money,
        Diff_RestAndExtra   Money,
        GL_Discount         Money,
        Discount            Money,
        Diff_Discount       Money,
        GL_Rebates          Money,
        Rebates             Money,
        Diff_Rebates        Money,
        GL_Advance          Money,
        Advance             Money,
        Diff_Advance        Money,
        Gl_Refund           Money,
        Refund              Money,
        Diff_Refund         Money,
        Gl_Settlements      Money,
        Settlements         Money,
        Diff_Settlements    Money,
        TaxRemoval          Money,
        DirectEntries       Money,
        OpeningBalance      Money,
        ClosingBalance      Money
    )

    WHILE(@DateStart <= @DateEndDate)
    BEGIN

        SET @DateEnd = @DateStart

        DECLARE @MasterID AS VARCHAR(5) = FORMAT(@PropertyID, '00000')

        DECLARE @txndate        AS Date
        DECLARE @RoomRev        AS Money
        DECLARE @RestAndExtra   AS Money
        DECLARE @Discount       AS Money
        DECLARE @Rebates        AS Money
        DECLARE @Advance        AS Money
        DECLARE @Refund         AS Money
        DECLARE @Settlements    AS Money
        DECLARE @DirectEntries  AS Money

        -- GL Side: eFinancials_Accounting (Current + History)
        SELECT
        @txndate = txndate,
        @RoomRev = SUM(x.RoomRev),
        @RestAndExtra = SUM(X.rest+X.Extra),
        @Discount = SUM(X.Discount),
        @Rebates = SUM(Rebates),
        @Advance = SUM(X.Advance),
        @Refund = SUM(X.Refund),
        @Settlements = SUM(X.Settlements),
        @DirectEntries = SUM(X.DirectEntries)
        FROM (
            SELECT masterid, txndate, sum((case when drcr = 'D' then accamount else accamount*-1 end)) RoomRev, 0 Rest, 0 Advance, 0 Refund, 0 Discount, 0 Settlements, 0 DirectEntries, 0 Extra, 0 Rebates
            FROM [eFinancials_Accounting]..AccTxnDetails WITH(NOLOCK)
            WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
            and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) where blockcode = 'INH')
            and modname = 'H' and Narration = 'Room Sale'
            group by masterid, txndate
            UNION ALL
            SELECT masterid, txndate, 0, sum((case when drcr = 'D' then accamount else accamount*-1 end)), 0, 0, 0, 0, 0, 0, 0
            FROM [eFinancials_Accounting]..AccTxnDetails WITH(NOLOCK)
            WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
            and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) where blockcode = 'INH')
            and modname = 'R'
            group by masterid, txndate
            UNION ALL
            SELECT masterid, txndate, 0, 0, sum((case when drcr = 'D' then accamount else accamount*-1 end)), 0, 0, 0, 0, 0, 0
            FROM [eFinancials_Accounting]..AccTxnDetails WITH(NOLOCK)
            WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
            and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) where blockcode = 'INH')
            and modname = 'H' and (narration like 'Advance Received from Document No%' or narration like 'Transfer of Advance Received from Document No%')
            group by masterid, txndate
            UNION ALL
            SELECT masterid, txndate, 0, 0, 0, sum((case when drcr = 'D' then accamount else accamount*-1 end)), 0, 0, 0, 0, 0
            FROM [eFinancials_Accounting]..AccTxnDetails WITH(NOLOCK)
            WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
            and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) where blockcode = 'INH')
            and modname = 'H' and narration like '%Advance Refund from Document No%'
            group by masterid, txndate
            UNION ALL
            SELECT masterid, txndate, 0, 0, 0, 0, sum((case when drcr = 'D' then accamount else accamount*-1 end)), 0, 0, 0, 0
            FROM [eFinancials_Accounting]..AccTxnDetails WITH(NOLOCK)
            WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
            and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) where blockcode = 'INH')
            and modname = 'H' and narration like '%Discount%'
            group by masterid, txndate, narration
            UNION ALL
            SELECT masterid, txndate, 0, 0, 0, 0, 0, sum((case when drcr = 'D' then accamount else accamount*-1 end)), 0, 0, 0
            FROM [eFinancials_Accounting]..AccTxnDetails WITH(NOLOCK)
            WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
            and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) where blockcode = 'INH')
            and modname = 'H' and narration like 'Settlement of Room Sales for Invoice No%'
            group by masterid, txndate
            UNION ALL
            SELECT masterid, txndate, 0, 0, 0, 0, 0, 0, sum((case when drcr = 'D' then accamount else accamount*-1 end)), 0, 0
            FROM [eFinancials_Accounting]..AccTxnDetails WITH(NOLOCK)
            WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
            and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) where blockcode = 'INH')
            and modname NOT IN ('R','H')
            group by masterid, txndate
            UNION ALL
            SELECT masterid, txndate, 0, 0, 0, 0, 0, 0, 0, sum((case when drcr = 'D' then accamount else accamount*-1 end)), 0
            FROM [eFinancials_Accounting]..AccTxnDetails WITH(NOLOCK)
            WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
            and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) where blockcode = 'INH')
            and modname = 'H' and (narration = 'Extra Posting Bill Settlement : BILL TO ROOM' or narration = 'Extra Posting Bills Settlement of BILL TO ROOM')
            group by masterid, txndate
            UNION ALL
            SELECT masterid, txndate, 0, 0, 0, 0, 0, 0, 0, 0, sum((case when drcr = 'D' then accamount else accamount*-1 end))
            FROM [eFinancials_Accounting]..AccTxnDetails WITH(NOLOCK)
            WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
            and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) where blockcode = 'INH')
            and modname = 'H' and narration LIKE '%Rebate%'
            group by masterid, txndate
            UNION ALL
            -- History
            SELECT masterid, txndate, sum((case when drcr = 'D' then accamount else accamount*-1 end)), 0, 0, 0, 0, 0, 0, 0, 0
            FROM [eFinancials_Accounting]..accHistoryAccTxnDetails WITH(NOLOCK)
            WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
            and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) where blockcode = 'INH')
            and modname = 'H' and Narration = 'Room Sale'
            group by masterid, txndate
            UNION ALL
            SELECT masterid, txndate, 0, sum((case when drcr = 'D' then accamount else accamount*-1 end)), 0, 0, 0, 0, 0, 0, 0
            FROM [eFinancials_Accounting]..accHistoryAccTxnDetails WITH(NOLOCK)
            WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
            and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) where blockcode = 'INH')
            and modname = 'R'
            group by masterid, txndate
            UNION ALL
            SELECT masterid, txndate, 0, 0, sum((case when drcr = 'D' then accamount else accamount*-1 end)), 0, 0, 0, 0, 0, 0
            FROM [eFinancials_Accounting]..accHistoryAccTxnDetails WITH(NOLOCK)
            WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
            and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) where blockcode = 'INH')
            and modname = 'H' and (narration like 'Advance Received from Document No%' or narration like 'Transfer of Advance Received from Document No%')
            group by masterid, txndate
            UNION ALL
            SELECT masterid, txndate, 0, 0, 0, sum((case when drcr = 'D' then accamount else accamount*-1 end)), 0, 0, 0, 0, 0
            FROM [eFinancials_Accounting]..accHistoryAccTxnDetails WITH(NOLOCK)
            WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
            and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) where blockcode = 'INH')
            and modname = 'H' and narration like '%Advance Refund from Document No%'
            group by masterid, txndate
            UNION ALL
            SELECT masterid, txndate, 0, 0, 0, 0, sum((case when drcr = 'D' then accamount else accamount*-1 end)), 0, 0, 0, 0
            FROM [eFinancials_Accounting]..accHistoryAccTxnDetails WITH(NOLOCK)
            WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
            and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) where blockcode = 'INH')
            and modname = 'H' and narration like '%Discount%'
            group by masterid, txndate, narration
            UNION ALL
            SELECT masterid, txndate, 0, 0, 0, 0, 0, sum((case when drcr = 'D' then accamount else accamount*-1 end)), 0, 0, 0
            FROM [eFinancials_Accounting]..accHistoryAccTxnDetails WITH(NOLOCK)
            WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
            and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) where blockcode = 'INH')
            and modname = 'H' and narration like 'Settlement of Room Sales for Invoice No%'
            group by masterid, txndate
            UNION ALL
            SELECT masterid, txndate, 0, 0, 0, 0, 0, 0, sum((case when drcr = 'D' then accamount else accamount*-1 end)), 0, 0
            FROM [eFinancials_Accounting]..accHistoryAccTxnDetails WITH(NOLOCK)
            WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
            and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) where blockcode = 'INH')
            and modname NOT IN ('R','H')
            group by masterid, txndate
            UNION ALL
            SELECT masterid, txndate, 0, 0, 0, 0, 0, 0, 0, sum((case when drcr = 'D' then accamount else accamount*-1 end)), 0
            FROM [eFinancials_Accounting]..accHistoryAccTxnDetails WITH(NOLOCK)
            WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
            and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) where blockcode = 'INH')
            and modname = 'H' and (narration = 'Extra Posting Bill Settlement : BILL TO ROOM' or narration = 'Extra Posting Bills Settlement of BILL TO ROOM')
            group by masterid, txndate
            UNION ALL
            SELECT masterid, txndate, 0, 0, 0, 0, 0, 0, 0, 0, sum((case when drcr = 'D' then accamount else accamount*-1 end))
            FROM [eFinancials_Accounting]..accHistoryAccTxnDetails WITH(NOLOCK)
            WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
            and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) where blockcode = 'INH')
            and modname = 'H' and narration LIKE '%Rebate%'
            group by masterid, txndate
        ) x
        GROUP BY X.txndate
        ORDER BY X.txndate

        -- AI Guest Ledger Side (from our AI table)
        DECLARE @GOpeningBalance    Money
        DECLARE @GRoomRev           Money
        DECLARE @GRestAndExtra      Money
        DECLARE @GDiscount          Money
        DECLARE @GRebates           Money
        DECLARE @GAdvance           Money
        DECLARE @GRefund            Money
        DECLARE @GSettlements       Money
        DECLARE @GClosingBalance    Money
        DECLARE @GTaxRemoval        Money

        SELECT
        @GOpeningBalance = SUM(OpeningBalance),
        @GRoomRev = SUM(RoomRev),
        @GRestAndExtra = SUM(FnB+ExtraRev),
        @GDiscount = SUM(Discount),
        @GRebates = SUM(Rebates),
        @GAdvance = SUM(Deposits),
        @GRefund = SUM(DepositRefund),
        @GSettlements = SUM(Settlements*-1),
        @GClosingBalance = SUM(ClosingBalance),
        @GTaxRemoval = SUM(TaxRemoval)
        FROM DayEndSummaryGuestLedger_AiAgents WITH(NOLOCK)
        WHERE PropertyId = @PropertyID AND CONVERT(DATE, BusinessDate) = @DateStart AND IsActive = 1

        INSERT INTO #TempAll
        SELECT
            ISNULL(@txndate, @DateStart),
            ISNULL(@RoomRev, 0),
            ISNULL(@GRoomRev, 0),
            ISNULL(@RoomRev, 0) - ISNULL(@GRoomRev, 0),
            ISNULL(@RestAndExtra, 0),
            ISNULL(@GRestAndExtra, 0),
            ISNULL(@RestAndExtra, 0) - ISNULL(@GRestAndExtra, 0),
            ISNULL(@Discount, 0),
            ISNULL(@GDiscount, 0),
            ISNULL(@Discount, 0) - ISNULL(@GDiscount, 0),
            ISNULL(@Rebates, 0),
            ISNULL(@GRebates, 0),
            ISNULL(@Rebates, 0) - ISNULL(@GRebates, 0),
            ISNULL(@Advance, 0),
            ISNULL(@GAdvance, 0),
            ISNULL(@Advance, 0) - ISNULL(@GAdvance, 0),
            ISNULL(@Refund, 0),
            ISNULL(@GRefund, 0),
            ISNULL(@Refund, 0) - ISNULL(@GRefund, 0),
            ISNULL(@Settlements, 0),
            ISNULL(@GSettlements, 0),
            ISNULL(@Settlements, 0) - ISNULL(@GSettlements, 0),
            ISNULL(@GTaxRemoval, 0),
            ISNULL(@DirectEntries, 0),
            ISNULL(@GOpeningBalance, 0),
            ISNULL(@GClosingBalance, 0)

        SET @DateStart = DATEADD(DAY, 1, @DateStart)
        SET @DateEnd = DATEADD(DAY, 1, @DateStart)

    END

    -- RESULT SET 1: Day-by-day comparison
    SELECT * FROM #TempAll WITH(NOLOCK)

    -- RESULT SET 2: Revenue type totals (GL value, AI value, diff)
    CREATE TABLE #TotalRev
    (
        ID INT IDENTITY(1,1),
        RevType NVARCHAR(100),
        GlRevenue MONEY,
        FoRevenu MONEY,
        DiffTotal MONEY
    )

    INSERT INTO #TotalRev (RevType, GlRevenue, FoRevenu, DiffTotal)
    SELECT 'Room Rev', SUM(Gl_Room_Rev), SUM(RoomRev), SUM(Diff_RoomRev) FROM #TempAll
    UNION ALL
    SELECT 'Restaurant And Extra', SUM(Gl_ExtraANDRest), SUM(RestAndExtra), SUM(Diff_RestAndExtra) FROM #TempAll
    UNION ALL
    SELECT 'Discounts', SUM(GL_Discount), SUM(Discount), SUM(Diff_Discount) FROM #TempAll
    UNION ALL
    SELECT 'Rebates', SUM(GL_Rebates), SUM(Rebates), SUM(Diff_Rebates) FROM #TempAll
    UNION ALL
    SELECT 'Advance', SUM(GL_Advance), SUM(Advance), SUM(Diff_Advance) FROM #TempAll
    UNION ALL
    SELECT 'Refund', SUM(Gl_Refund), SUM(Refund), SUM(Diff_Refund) FROM #TempAll
    UNION ALL
    SELECT 'Settlements', SUM(Gl_Settlements), SUM(Settlements), SUM(Diff_Settlements) FROM #TempAll
    UNION ALL
    SELECT 'Direct Entries', SUM(DirectEntries), 0, SUM(DirectEntries) FROM #TempAll
    UNION ALL
    SELECT 'Tax Removal', SUM(TaxRemoval), 0, SUM(TaxRemoval) FROM #TempAll

    SELECT * FROM #TotalRev

    DROP TABLE #TotalRev
    DROP TABLE #TempAll

END
GO
