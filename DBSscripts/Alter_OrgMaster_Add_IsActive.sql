IF COL_LENGTH('dbo.OrgMaster', 'IsActive') IS NULL
BEGIN
    ALTER TABLE [dbo].[OrgMaster]
        ADD [IsActive] BIT NOT NULL CONSTRAINT [DF_OrgMaster_IsActive] DEFAULT (1);
END
GO

UPDATE [dbo].[OrgMaster]
SET [IsActive] = 1
WHERE [IsActive] IS NULL;
GO

CREATE OR ALTER PROCEDURE [dbo].[Proc_Insert_OrgMaster]
(
    @OrgName  [VARCHAR](50),
    @Address  [VARCHAR](200),
    @IsActive [BIT] = 1,
    @RecordId [SMALLINT] OUT
)
AS
BEGIN
    INSERT INTO [dbo].[OrgMaster]
    (
        [OrgName],
        [Address],
        [AddedDt],
        [IsActive]
    )
    VALUES
    (
        @OrgName,
        @Address,
        GETDATE(),
        ISNULL(@IsActive, 1)
    );

    SET @RecordId = IDENT_CURRENT('OrgMaster');
END
GO

CREATE OR ALTER PROCEDURE [dbo].[Proc_Update_OrgMaster]
(
    @OrgId                    [SMALLINT],
    @OrgName                  [VARCHAR](50),
    @Address                  [VARCHAR](200),
    @MonthlyMaintItem         [VARCHAR](200),
    @CutOffWeightInTransToken [SMALLINT],
    @DefaultBankForBillPay    [VARCHAR](200),
    @AllowChargePayment       [BIT],
    @AllowAdvancePayment      [BIT],
    @IsActive                 [BIT] = 1
)
AS
BEGIN
    UPDATE [dbo].[OrgMaster]
    SET
        [OrgName]                  = @OrgName,
        [Address]                  = @Address,
        [MonthlyMaintItem]         = @MonthlyMaintItem,
        [CutOffWeightInTransToken] = @CutOffWeightInTransToken,
        [DefaultBankForBillPay]    = @DefaultBankForBillPay,
        [AllowChargePayment]       = @AllowChargePayment,
        [AllowAdvancePayment]      = @AllowAdvancePayment,
        [IsActive]                 = ISNULL(@IsActive, 1)
    WHERE [OrgId] = @OrgId;
END
GO
