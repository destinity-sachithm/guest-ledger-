use hotelresweb

DECLARE @PropertyID AS INT = 20
DECLARE @DateStart AS Date = '2025-03-01'
DECLARE @DateEndDate AS Date =  '2025-03-31'

DECLARE @DateEnd AS Date

CREATE TABLE #TempAll
(
	BusinessDate		Date,
	Gl_Room_Rev			Money,
	RoomRev				Money,
	Diff_RoomRev		Money,
	Gl_ExtraANDRest		Money,
	RestAndExtra		Money,
	Diff_RestAndExtra	Money,
	GL_Discount			Money,
	Discount			Money,
	Diff_Discount		Money,
	GL_Rebates			Money,
	Rebates				Money,
	Diff_Rebates		Money,
	GL_Advance			Money ,
	Advance				Money,
	Diff_Advance		Money,
	Gl_Refund			Money,
	Refund				Money,
	Diff_Refund			Money,
	Gl_Settlements		Money,
	Settlements			Money,
	Diff_Settlements	Money,
	TaxRemoval			Money,
	DirectEntries		Money,
	OpeningBalance		Money,
	ClosingBalance		Money

)


WHILE(@DateStart<=@DateEndDate)

BEGIN
		
	SET @DateEnd = @DateStart

	DECLARE @MasterID AS VARCHAR(5) = format(@PropertyID, '00000')

	DECLARE @txndate		AS Date
	DECLARE @RoomRev		AS Money
	DECLARE @RestAndExtra	AS Money
	DECLARE @Discount		AS Money
	DECLARE @Rebates		AS Money
	DECLARE @Advance		AS Money
	DECLARE @Refund			AS Money
	DECLARE @Settlements	AS Money
	DECLARE @DirectEntries	AS Money


	select 
	@txndate = txndate, 
	@RoomRev = SUM(x.RoomRev),
	@RestAndExtra = SUM(X.rest+X.Extra),
	@Discount = SUM(X.Discount) ,
	@Rebates = SUM(Rebates), 
	@Advance = SUM(X.Advance) ,
	@Refund = SUM(X.Refund)  , 
	@Settlements = SUM(X.Settlements) ,
	@DirectEntries =SUM(X.DirectEntries)
	from (
		--Current
		SELECT masterid, txndate, sum((case when drcr = 'D' then accamount else accamount*-1 end)) RoomRev, 0 Rest, 0 Advance, 0 Refund, 0 Discount, 0 Settlements, 0 DirectEntries, 0 Extra, 0 Rebates
		FROM [eFinancials_Accounting]..AccTxnDetails WITH(NOLOCK)
		WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
			and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping  WITH(NOLOCK)  where blockcode = 'INH') 
			and modname = 'H' and Narration = 'Room Sale'
		group by masterid, txndate

		UNION ALL

		SELECT masterid, txndate,0 RoomRev, sum((case when drcr = 'D' then accamount else accamount*-1 end)) Rest, 0 Advance, 0 Refund, 0 Discount, 0 Settlements, 0 DirectEntries, 0 Extra, 0 Rebates
		FROM [eFinancials_Accounting]..AccTxnDetails WITH(NOLOCK)
		WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
			and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping  WITH(NOLOCK) where blockcode = 'INH') 
			and modname = 'R'
		group by masterid, txndate

		UNION ALL

		SELECT masterid, txndate, 0 RoomRev, 0 Rest, sum((case when drcr = 'D' then accamount else accamount*-1 end)) Advance, 0 Refund, 0 Discount, 0 Settlements, 0 DirectEntries, 0 Extra, 0 Rebates
		FROM [eFinancials_Accounting]..AccTxnDetails WITH(NOLOCK)
		WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
			and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping  WITH(NOLOCK) where blockcode = 'INH') 
			and modname = 'H' and (narration like 'Advance Received from Document No%' or narration like 'Transfer of Advance Received from Document No%')
		group by masterid, txndate

		UNION ALL

		SELECT masterid, txndate, 0 RoomRev, 0 Rest, 0 Advance, sum((case when drcr = 'D' then accamount else accamount*-1 end)) Refund, 0 Discount, 0 Settlements, 0 DirectEntries, 0 Extra, 0 Rebates
		FROM [eFinancials_Accounting]..AccTxnDetails WITH(NOLOCK)
		WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
			and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping   WITH(NOLOCK) where blockcode = 'INH') 
			and modname = 'H' and narration like '%Advance Refund from Document No%'
		group by masterid, txndate

		UNION ALL

		SELECT masterid, txndate, 0 RoomRev, 0 Rest, 0 Advance, 0 Refund, sum((case when drcr = 'D' then accamount else accamount*-1 end)) Discount, 0 Settlements, 0 DirectEntries, 0 Extra, 0 Rebates
		FROM [eFinancials_Accounting]..AccTxnDetails WITH(NOLOCK)
		WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
			and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping  WITH(NOLOCK) where blockcode = 'INH') 
			and modname = 'H' and narration like '%Discount%'
		group by masterid, txndate,narration

		UNION ALL

		SELECT masterid, txndate, 0 RoomRev, 0 Rest, 0 Advance, 0 Refund, 0 Discount, sum((case when drcr = 'D' then accamount else accamount*-1 end)) Settlements, 0 DirectEntries, 0 Extra, 0 Rebates
		FROM [eFinancials_Accounting]..AccTxnDetails WITH(NOLOCK)
		WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
			and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping  WITH(NOLOCK) where blockcode = 'INH') 
			and modname = 'H' and narration like 'Settlement of Room Sales for Invoice No%'
		group by masterid, txndate

		UNION ALL

		SELECT masterid, txndate, 0 RoomRev, 0 Rest, 0 Advance, 0 Refund, 0 Discount, 0 Settlements, sum((case when drcr = 'D' then accamount else accamount*-1 end)) DirectEntries, 0 Extra, 0 Rebates
		FROM [eFinancials_Accounting]..AccTxnDetails WITH(NOLOCK)
		WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
			and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping  WITH(NOLOCK) where blockcode = 'INH') 
			and modname NOT IN ('R','H') 
		group by masterid, txndate

		UNION ALL

		SELECT masterid, txndate, 0 RoomRev, 0 Rest, 0 Advance, 0 Refund, 0 Discount, 0 Settlements, 0 DirectEntries, sum((case when drcr = 'D' then accamount else accamount*-1 end)) Extra, 0 Rebates
		FROM [eFinancials_Accounting]..AccTxnDetails WITH(NOLOCK)
		WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
			and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping  WITH(NOLOCK) where blockcode = 'INH') 
			and modname = 'H' and modname = 'H' and (narration = 'Extra Posting Bill Settlement : BILL TO ROOM' or narration = 'Extra Posting Bills Settlement of BILL TO ROOM')
		group by masterid, txndate

		UNION ALL

		SELECT masterid, txndate, 0 RoomRev, 0 Rest, 0 Advance, 0 Refund, 0 Discount, 0 Settlements, 0 DirectEntries, 0 Extra, sum((case when drcr = 'D' then accamount else accamount*-1 end)) Rebates
		FROM [eFinancials_Accounting]..AccTxnDetails WITH(NOLOCK)
		WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
			and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping  WITH(NOLOCK) where blockcode = 'INH') 
			and modname = 'H' and narration LIKE '%Rebate%'
		group by masterid, txndate

		UNION ALL

		--History
		SELECT masterid, txndate, sum((case when drcr = 'D' then accamount else accamount*-1 end)) RoomRev, 0 Rest, 0 Advance, 0 Refund, 0 Discount, 0 Settlements, 0 DirectEntries, 0 Extra, 0 Rebates
		FROM [eFinancials_Accounting]..accHistoryAccTxnDetails WITH(NOLOCK)
		WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
			and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping  WITH(NOLOCK) where blockcode = 'INH') 
			and modname = 'H' and Narration = 'Room Sale'
		group by masterid, txndate

		UNION ALL

		SELECT masterid, txndate,0 RoomRev, sum((case when drcr = 'D' then accamount else accamount*-1 end)) Rest, 0 Advance, 0 Refund, 0 Discount, 0 Settlements, 0 DirectEntries, 0 Extra, 0 Rebates
		FROM [eFinancials_Accounting]..accHistoryAccTxnDetails WITH(NOLOCK)
		WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
			and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping  WITH(NOLOCK) where blockcode = 'INH') 
			and modname = 'R'
		group by masterid, txndate

		UNION ALL

		SELECT masterid, txndate, 0 RoomRev, 0 Rest, sum((case when drcr = 'D' then accamount else accamount*-1 end)) Advance, 0 Refund, 0 Discount, 0 Settlements, 0 DirectEntries, 0 Extra, 0 Rebates
		FROM [eFinancials_Accounting]..accHistoryAccTxnDetails WITH(NOLOCK)
		WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
			and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping  WITH(NOLOCK) where blockcode = 'INH') 
			and modname = 'H' and (narration like 'Advance Received from Document No%' or narration like 'Transfer of Advance Received from Document No%')
		group by masterid, txndate

		UNION ALL

		SELECT masterid, txndate, 0 RoomRev, 0 Rest, 0 Advance, sum((case when drcr = 'D' then accamount else accamount*-1 end)) Refund, 0 Discount, 0 Settlements, 0 DirectEntries, 0 Extra, 0 Rebates
		FROM [eFinancials_Accounting]..accHistoryAccTxnDetails WITH(NOLOCK)
		WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
			and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping  WITH(NOLOCK) where blockcode = 'INH') 
			and modname = 'H' and narration like '%Advance Refund from Document No%'
		group by masterid, txndate

		UNION ALL

		SELECT masterid, txndate, 0 RoomRev, 0 Rest, 0 Advance, 0 Refund, sum((case when drcr = 'D' then accamount else accamount*-1 end)) Discount, 0 Settlements, 0 DirectEntries, 0 Extra, 0 Rebates
		FROM [eFinancials_Accounting]..accHistoryAccTxnDetails WITH(NOLOCK)
		WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
			and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping  WITH(NOLOCK) where blockcode = 'INH') 
			and modname = 'H' and narration like '%Discount%'
		group by masterid, txndate,narration

		UNION ALL

		SELECT masterid, txndate, 0 RoomRev, 0 Rest, 0 Advance, 0 Refund, 0 Discount, sum((case when drcr = 'D' then accamount else accamount*-1 end)) Settlements, 0 DirectEntries, 0 Extra, 0 Rebates
		FROM [eFinancials_Accounting]..accHistoryAccTxnDetails WITH(NOLOCK)
		WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
			and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping  WITH(NOLOCK) where blockcode = 'INH') 
			and modname = 'H' and narration like 'Settlement of Room Sales for Invoice No%'
		group by masterid, txndate

		UNION ALL

		SELECT masterid, txndate, 0 RoomRev, 0 Rest, 0 Advance, 0 Refund, 0 Discount, 0 Settlements, sum((case when drcr = 'D' then accamount else accamount*-1 end)) DirectEntries, 0 Extra, 0 Rebates
		FROM [eFinancials_Accounting]..accHistoryAccTxnDetails WITH(NOLOCK)
		WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
			and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping  WITH(NOLOCK) where blockcode = 'INH') 
			and modname NOT IN ('R','H') 
		group by masterid, txndate

		UNION ALL

		SELECT masterid, txndate, 0 RoomRev, 0 Rest, 0 Advance, 0 Refund, 0 Discount, 0 Settlements, 0 DirectEntries, sum((case when drcr = 'D' then accamount else accamount*-1 end)) Extra, 0 Rebates
		FROM [eFinancials_Accounting]..accHistoryAccTxnDetails WITH(NOLOCK)
		WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
			and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping  WITH(NOLOCK) where blockcode = 'INH') 
			and modname = 'H' and modname = 'H' and (narration = 'Extra Posting Bill Settlement : BILL TO ROOM' or narration = 'Extra Posting Bills Settlement of BILL TO ROOM')
		group by masterid, txndate

		UNION ALL

		SELECT masterid, txndate, 0 RoomRev, 0 Rest, 0 Advance, 0 Refund, 0 Discount, 0 Settlements, 0 DirectEntries, 0 Extra, sum((case when drcr = 'D' then accamount else accamount*-1 end)) Rebates
		FROM [eFinancials_Accounting]..accHistoryAccTxnDetails WITH(NOLOCK)
		WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
			and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping  WITH(NOLOCK) where blockcode = 'INH') 
			and modname = 'H' and narration LIKE '%Rebate%'
		group by masterid, txndate

	
	) x

	group by X.txndate
	order by X.txndate



	--select BusinessDate, SUM(OpeningBalance) OpeningBalance, SUM(RoomRev) RoomRev, SUM(FnB+ExtraRev) RestAndExtra,SUM(Discount) Discount, SUM(Rebates) Rebates, SUM(Deposits) Advance, SUM(DepositRefund) Refund,  SUM(Settlements*-1) Settlements, SUM(ClosingBalance) ClosingBalance , SUM(FnB) FnB, SUM(ExtraRev) ExtraRev
	--from hotelresweb..DayEndSummaryGuestLedger 
	--where PropertyId = @PropertyID and BusinessDate between @DateStart AND @DateEnd
	--group by BusinessDate
	--order by BusinessDate




	-------------------------

	
	DECLARE @GBusinessDate			AS DATE
	DECLARE @GOpeningBalance		AS Money
	DECLARE @GRoomRev				AS Money
	DECLARE @GRestAndExtra			AS Money
	DECLARE @GDiscount				AS Money
	DECLARE @GRebates				AS Money
	DECLARE @GAdvance				AS Money
	DECLARE @GRefund				AS Money
	DECLARE @GSettlements			AS Money
	DECLARE @GClosingBalance		AS Money
	DECLARE @GFnB					AS Money
	DECLARE @GExtraRev				AS Money
	DECLARE @GTaxRemoval			AS Money

	select 
	@GBusinessDate = BusinessDate, 
	@GOpeningBalance = SUM(OpeningBalance),
	@GRoomRev =SUM(RoomRev) , 
	@GRestAndExtra =SUM(FnB+ExtraRev),
	@GDiscount = SUM(Discount),
	@GRebates = SUM(Rebates),
	@GAdvance = SUM(Deposits) , 
	@GRefund =SUM(DepositRefund), 
	@GSettlements = SUM(Settlements*-1) ,
	@GClosingBalance =SUM(ClosingBalance)   ,
	@GFnB =SUM(FnB) , 
	@GExtraRev = SUM(ExtraRev),
	@GTaxRemoval = SUM(TaxRemoval)
	from hotelresweb..DayEndSummaryGuestLedger WITH(NOLOCK)
	where PropertyId = @PropertyID and BusinessDate between @DateStart AND @DateEnd
	group by BusinessDate
	order by BusinessDate


	INSERT INTO #TempAll
	(
		BusinessDate,
		OpeningBalance,
		Gl_Room_Rev,
		RoomRev,
		Diff_RoomRev,
		Gl_ExtraANDRest,
		RestAndExtra,
		 Diff_RestAndExtra,
		GL_Discount,
		Discount,
		Diff_Discount,
		GL_Rebates,
		Rebates,
		Diff_Rebates,
		GL_Advance	,
		Advance,
		Diff_Advance,
		Gl_Refund,
		Refund,
		Diff_Refund,
		Gl_Settlements,
		Settlements,
		Diff_Settlements,
		DirectEntries,
		ClosingBalance,
		TaxRemoval
	)

	
	SELECT 
		@txndate							AS BusinessDate,
		@GOpeningBalance					AS OpeningBalance,
		@RoomRev							AS Gl_Room_Rev,
		@GRoomRev							AS RoomRev,
		(@RoomRev -@GRoomRev)				AS Diff_RoomRev,
		@RestAndExtra						AS Gl_ExtraANDRest,
		@GRestAndExtra						AS RestAndExtra,
		(@RestAndExtra -@GRestAndExtra )	AS  Diff_RestAndExtra,
		@Discount							AS Discount,
		@GDiscount							AS GL_Discount,
		(@Discount - @GDiscount )			AS Diff_Discount,
		@Rebates							AS GL_Rebates,
		@GRebates							AS Rebates,
		(@Rebates - @GRebates )				AS Diff_Rebates,
		@Advance							AS GL_Advance	,
		@GAdvance							AS Advance,
		(@Advance - @GAdvance )				AS Diff_Advance,
		@Refund								AS Gl_Refund,
		@GRefund							AS Refund,
		(@Refund -  @GRefund )				AS Diff_Refund,
		@Settlements						AS Gl_Settlements,
		@GSettlements						AS Settlements,
		(@Settlements - @GSettlements)		AS Diff_Settlements,
		@DirectEntries						AS DirectEntries,
		@GClosingBalance					AS ClosingBalance,
		@GTaxRemoval						AS TaxRemoval



	-------------------------

	--SELECT masterid, txndate, 0 RoomRev, 0 Rest, 0 Advance, sum((case when drcr = 'D' then accamount else accamount*-1 end)) Refund, 0 Discount, 0 Settlements, 0 DirectEntries, 0 Extra, 0 Rebates
	--FROM [eFinancials_Accounting]..AccTxnDetails 
	--WHERE MASTERID = @MasterID and txndate between @DateStart AND @DateEnd
	--	--and acccode in (select top(1) acccode from [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping where blockcode = 'INH') 
	--	and modname = 'H' and narration like '%Advance Refund from Document No%'
	--group by masterid, txndate

		
	SET @DateStart = DATEADD(DAY, 1, @DateStart)
	SET @DateEnd = DATEADD(DAY, 1, @DateStart)
	
END

SELECT * FROM #TempAll WITH(NOLOCK)



CREATE TABLE #TotalRev
(
	ID  INT  IDENTITY(1,1),
    RevType NVARCHAR(100),
    DiffTotal MONEY
)

INSERT INTO #TotalRev 
(RevType, DiffTotal)
SELECT 'Room Rev', SUM(Diff_RoomRev) FROM #TempAll
UNION ALL
SELECT 'Resturent And Extra', SUM(Diff_RestAndExtra) FROM #TempAll
UNION ALL
SELECT 'Disocunts', SUM(Diff_Discount) FROM #TempAll
UNION ALL
SELECT 'Rebates', SUM(Diff_Rebates) FROM #TempAll
UNION ALL
SELECT 'Advance', SUM(Diff_Advance) FROM #TempAll
UNION ALL
SELECT 'Refund', SUM(Diff_Refund) FROM #TempAll
UNION ALL
SELECT 'Settlements', SUM(Diff_Settlements) FROM #TempAll
UNION ALL
SELECT 'Direct Entries', SUM(DirectEntries) FROM #TempAll
UNION ALL
SELECT 'Tax Remove', SUM(TaxRemoval) FROM #TempAll

--SELECT * FROM #TotalRev




CREATE TABLE #DrCrTable
(
	ID  INT  IDENTITY(1,1),
    RevType NVARCHAR(100),
    Dr MONEY,
    CR MONEY
)

--INSERT INTO #DrCrTable 
--(RevType, Dr, CR)
--SELECT 
--    RevType,
--    CASE 
--        WHEN DiffTotal > 0 THEN  0
--        ELSE DiffTotal 
--    END AS Dr,
--    CASE 
--        WHEN DiffTotal > 0 THEN ABS(DiffTotal)
--        ELSE 0 
--    END AS CR
--FROM #TotalRev

INSERT INTO #DrCrTable 
(RevType, Dr, CR)
SELECT
RevType,
CASE
    WHEN RevType IN ('Room Rev', 'Resturent And Extra', 'Refund', 'Direct Entries', 'Tax Remove')
            THEN CASE WHEN DiffTotal > 0 THEN 0 ELSE ABS(DiffTotal) END
    WHEN RevType IN ('Disocunts', 'Rebates', 'Advance', 'Settlements')
            THEN CASE WHEN DiffTotal < 0 THEN ABS(DiffTotal) ELSE 0 END
    ELSE 0
END AS Dr,
CASE
    WHEN RevType IN ('Room Rev', 'Resturent And Extra', 'Refund', 'Direct Entries', 'Tax Remove')
            THEN CASE WHEN DiffTotal > 0 THEN ABS(DiffTotal) ELSE 0 END
    WHEN RevType IN ('Disocunts', 'Rebates', 'Advance', 'Settlements')
            THEN CASE WHEN DiffTotal < 0 THEN 0 ELSE ABS(DiffTotal) END
    ELSE 0
END AS CR
FROM #TotalRev


SELECT 
RevType,
CASE
	WHEN ABS( Dr ) > 0.5 THEN   Dr ELSE 0
END  AS DR,
CASE
	WHEN ABS( Cr ) > 0.5 THEN   Cr ELSE 0
END  AS CR
FROM #DrCrTable 
WITH(NOLOCK) ORDER BY  ID




DROP TABLE #DrCrTable
DROp TABLE #TotalRev
DROP TABLE #TempAll

