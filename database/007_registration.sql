/*
    007 - Registration for a school year: deposit, places and a waiting list
    (specification section 4.7). Run after 006.

    - PricingAgreements becomes ChildSchoolYears: a child's registration for one
      school year, with its status, deposit and price.
    - A child is registered only after paying the deposit. Until then the place
      is held until the deposit due date.
    - Each kindergarten has a maximum number of children for each school year
      (a setting). When it is full, children go on a waiting list.
    - The deposit is paid for each year (also on renewal) and deducted from the
      first payment of that year, so it moves from Children to ChildSchoolYears.
*/
USE KindergartenManager;
GO

SET XACT_ABORT ON;
SET NOCOUNT ON;
BEGIN TRANSACTION;

EXEC sp_rename N'dbo.PricingAgreements', N'ChildSchoolYears';
EXEC sp_rename N'dbo.PK_PricingAgreements', N'PK_ChildSchoolYears';
EXEC sp_rename N'dbo.FK_PricingAgreements_Children', N'FK_ChildSchoolYears_Children';
EXEC sp_rename N'dbo.FK_PricingAgreements_SchoolYears', N'FK_ChildSchoolYears_SchoolYears';
EXEC sp_rename N'dbo.UQ_PricingAgreements', N'UQ_ChildSchoolYears';
EXEC sp_rename N'dbo.CK_PricingAgreements_Values', N'CK_ChildSchoolYears_Values';
EXEC sp_rename N'dbo.CK_PricingAgreements_DiscountType', N'CK_ChildSchoolYears_DiscountType';
EXEC sp_rename N'dbo.DF_PricingAgreements_DiscountType', N'DF_ChildSchoolYears_DiscountType';
EXEC sp_rename N'dbo.DF_PricingAgreements_DiscountValue', N'DF_ChildSchoolYears_DiscountValue';

ALTER TABLE dbo.ChildSchoolYears ADD
    Status          NVARCHAR(20) NOT NULL CONSTRAINT DF_ChildSchoolYears_Status DEFAULT (N'Registered')
        CONSTRAINT CK_ChildSchoolYears_Status CHECK (Status IN (N'Waitlist', N'PendingDeposit', N'Registered', N'Cancelled')),
    DepositAmount   DECIMAL(10,2) NOT NULL CONSTRAINT DF_ChildSchoolYears_DepositAmount DEFAULT (0)
        CONSTRAINT CK_ChildSchoolYears_DepositAmount CHECK (DepositAmount >= 0),
    DepositDueDate  DATE NULL,     -- the place is held until this day
    DepositPaidDate DATE NULL,     -- set when the deposit is paid: the child is registered
    WaitlistOrder   INT NULL,      -- the place in the waiting list; smaller = earlier
    CreatedAt       DATETIME2(0) NOT NULL CONSTRAINT DF_ChildSchoolYears_CreatedAt DEFAULT (SYSDATETIME());
GO

-- A child waiting for the deposit always has a due date.
ALTER TABLE dbo.ChildSchoolYears ADD CONSTRAINT CK_ChildSchoolYears_DueDate
    CHECK (Status <> N'PendingDeposit' OR DepositDueDate IS NOT NULL);

-- The deposit of each child's first year was paid when the child was registered.
UPDATE csy
SET DepositAmount = c.DepositAmount, DepositPaidDate = c.StartDate
FROM dbo.ChildSchoolYears csy
JOIN dbo.Children c ON c.Id = csy.ChildId
JOIN dbo.SchoolYears y ON y.Id = csy.SchoolYearId
WHERE y.StartYear = (SELECT MIN(y2.StartYear) FROM dbo.ChildSchoolYears c2 JOIN dbo.SchoolYears y2 ON y2.Id = c2.SchoolYearId
                     WHERE c2.ChildId = csy.ChildId);

ALTER TABLE dbo.Children DROP CONSTRAINT DF_Children_DepositAmount;
ALTER TABLE dbo.Children DROP COLUMN DepositAmount;

-- New settings, for every school year that exists.
INSERT INTO dbo.Settings (SchoolYearId, KindergartenId, SettingKey, SettingValue, Description)
SELECT y.Id, NULL, v.SettingKey, v.SettingValue, v.Description
FROM dbo.SchoolYears y
CROSS JOIN (VALUES
    (N'Kindergarten.Capacity', N'25', N'Maximum number of children in a kindergarten'),
    (N'Billing.DepositDueDays', N'14', N'Days to pay the deposit; the place is held until then')
) AS v (SettingKey, SettingValue, Description);

COMMIT;
GO
