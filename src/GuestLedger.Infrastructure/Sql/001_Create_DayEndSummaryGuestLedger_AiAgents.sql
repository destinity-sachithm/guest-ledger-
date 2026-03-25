-- =============================================
-- Table: DayEndSummaryGuestLedger_AiAgents
-- Purpose: AI-recalculated guest ledger (same as DayEndSummaryGuestLedger + audit columns)
-- Supports soft delete for re-processing
-- =============================================
USE [HotelResWeb]
GO

IF NOT EXISTS (SELECT 1 FROM sys.objects WHERE object_id = OBJECT_ID(N'DayEndSummaryGuestLedger_AiAgents') AND type = N'U')
BEGIN

    CREATE TABLE [dbo].[DayEndSummaryGuestLedger_AiAgents]
    (
        [Id]                    BIGINT IDENTITY(1,1) NOT NULL,
        [BusinessDate]          DATE NOT NULL,
        [RoomID]                INT NOT NULL,
        [RoomNo]                VARCHAR(50) NOT NULL,
        [ReservationHeaderID]   BIGINT NOT NULL,
        [ReservationNo]         VARCHAR(50) NOT NULL,
        [GRCNo]                 VARCHAR(50) NULL,
        [GuestName]             VARCHAR(300) NULL,
        [OpeningBalance]        MONEY NOT NULL DEFAULT 0,
        [RoomRev]               MONEY NOT NULL DEFAULT 0,
        [FnB]                   MONEY NOT NULL DEFAULT 0,
        [ExtraRev]              MONEY NOT NULL DEFAULT 0,
        [Rebates]               MONEY NOT NULL DEFAULT 0,
        [Deposits]              MONEY NOT NULL DEFAULT 0,
        [DepositRefund]         MONEY NOT NULL DEFAULT 0,
        [PostingIn]             MONEY NOT NULL DEFAULT 0,
        [PostingOut]            MONEY NOT NULL DEFAULT 0,
        [Settlements]           MONEY NOT NULL DEFAULT 0,
        [GainOrLoss]            MONEY NOT NULL DEFAULT 0,
        [ClosingBalance]        MONEY NOT NULL DEFAULT 0,
        [Discount]              MONEY NOT NULL DEFAULT 0,
        [TaxRemoval]            MONEY NOT NULL DEFAULT 0,
        [PropertyId]            INT NOT NULL,
        [SystemDate]            DATETIME NOT NULL DEFAULT GETDATE(),
        [UserId]                INT NOT NULL DEFAULT 1,

        -- AI Agent extra columns
        [IsActive]              BIT NOT NULL DEFAULT 1,
        [RunId]                 UNIQUEIDENTIFIER NOT NULL,
        [DeactivatedAt]         DATETIME NULL,
        [ProcessedByUserId]     INT NOT NULL DEFAULT 1,

        CONSTRAINT [PK_DayEndSummaryGuestLedger_AiAgents] PRIMARY KEY CLUSTERED ([Id] ASC)
    )

    -- Performance indexes
    CREATE NONCLUSTERED INDEX [IX_AiAgents_BusinessDate_PropertyId]
        ON [dbo].[DayEndSummaryGuestLedger_AiAgents] ([BusinessDate], [PropertyId], [IsActive])
        INCLUDE ([ReservationHeaderID], [ClosingBalance])

    CREATE NONCLUSTERED INDEX [IX_AiAgents_ReservationHeaderID]
        ON [dbo].[DayEndSummaryGuestLedger_AiAgents] ([ReservationHeaderID], [IsActive])
        INCLUDE ([BusinessDate], [ClosingBalance])

    CREATE NONCLUSTERED INDEX [IX_AiAgents_RunId]
        ON [dbo].[DayEndSummaryGuestLedger_AiAgents] ([RunId])

    PRINT 'Table DayEndSummaryGuestLedger_AiAgents created successfully.'
END
ELSE
BEGIN
    PRINT 'Table DayEndSummaryGuestLedger_AiAgents already exists.'
END
GO
