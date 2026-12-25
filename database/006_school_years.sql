/*
    006 - Everything by school year (specification section 4.7).
    Run after 005.

    A school year runs from 1 September to 31 August. Each year has its own
    settings (prices and rules), late pickup tiers and opening hours, and each
    child has a price for each year. A new year is opened by copying the
    previous one, and a child continues to it only when the manager approves
    the renewal. Prices do not change in the middle of a year.

    The existing data becomes school year 2026 (Hebrew year 5787).
*/
USE KindergartenManager;
GO

SET XACT_ABORT ON;
SET NOCOUNT ON;
BEGIN TRANSACTION;

CREATE TABLE dbo.SchoolYears (
    Id        INT IDENTITY(1,1) CONSTRAINT PK_SchoolYears PRIMARY KEY,
    StartYear SMALLINT NOT NULL      -- 2026 = September 2026 to August 2027
        CONSTRAINT UQ_SchoolYears_StartYear UNIQUE
        CONSTRAINT CK_SchoolYears_StartYear CHECK (StartYear BETWEEN 2000 AND 2100),
    Name      NVARCHAR(30) NOT NULL, -- the Hebrew year, e.g. תשפ״ז
    CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_SchoolYears_CreatedAt DEFAULT (SYSDATETIME())
);

INSERT INTO dbo.SchoolYears (StartYear, Name) VALUES (2026, N'תשפ״ז');

DECLARE @year2026 INT = (SELECT Id FROM dbo.SchoolYears WHERE StartYear = 2026);

-- ---- Settings: by school year instead of by date ----
ALTER TABLE dbo.Settings ADD SchoolYearId INT NULL;
EXEC sp_executesql N'
    UPDATE dbo.Settings SET SchoolYearId = @year2026;

    -- If a value was changed during the year, only the last one is kept.
    WITH ranked AS (
        SELECT ROW_NUMBER() OVER (PARTITION BY SchoolYearId, KindergartenId, SettingKey ORDER BY ValidFrom DESC) AS n
        FROM dbo.Settings)
    DELETE FROM ranked WHERE n > 1;', N'@year2026 INT', @year2026;

ALTER TABLE dbo.Settings DROP CONSTRAINT UQ_Settings;
ALTER TABLE dbo.Settings DROP COLUMN ValidFrom;
ALTER TABLE dbo.Settings ALTER COLUMN SchoolYearId INT NOT NULL;
ALTER TABLE dbo.Settings ADD
    CONSTRAINT FK_Settings_SchoolYears FOREIGN KEY (SchoolYearId) REFERENCES dbo.SchoolYears (Id),
    CONSTRAINT UQ_Settings UNIQUE (SchoolYearId, KindergartenId, SettingKey);

-- ---- Children's prices: one per child per school year ----
ALTER TABLE dbo.PricingAgreements ADD SchoolYearId INT NULL;
EXEC sp_executesql N'UPDATE dbo.PricingAgreements SET SchoolYearId = @year2026;', N'@year2026 INT', @year2026;

DROP INDEX IX_PricingAgreements_ChildId ON dbo.PricingAgreements;
ALTER TABLE dbo.PricingAgreements DROP CONSTRAINT CK_PricingAgreements_Values;
ALTER TABLE dbo.PricingAgreements DROP COLUMN ValidFrom, ValidTo;
ALTER TABLE dbo.PricingAgreements ALTER COLUMN SchoolYearId INT NOT NULL;
ALTER TABLE dbo.PricingAgreements ADD
    CONSTRAINT FK_PricingAgreements_SchoolYears FOREIGN KEY (SchoolYearId) REFERENCES dbo.SchoolYears (Id),
    CONSTRAINT UQ_PricingAgreements UNIQUE (ChildId, SchoolYearId),
    CONSTRAINT CK_PricingAgreements_Values CHECK (
        BasePrice >= 0 AND DiscountValue >= 0
        AND (DiscountType <> N'Percent' OR DiscountValue <= 100));

-- ---- Late pickup tiers: by school year ----
ALTER TABLE dbo.LatePickupOptions ADD SchoolYearId INT NULL;
EXEC sp_executesql N'UPDATE dbo.LatePickupOptions SET SchoolYearId = @year2026;', N'@year2026 INT', @year2026;
ALTER TABLE dbo.LatePickupOptions ALTER COLUMN SchoolYearId INT NOT NULL;
ALTER TABLE dbo.LatePickupOptions ADD
    CONSTRAINT FK_LatePickupOptions_SchoolYears FOREIGN KEY (SchoolYearId) REFERENCES dbo.SchoolYears (Id);

-- ---- Opening hours: by school year ----
ALTER TABLE dbo.KindergartenHours ADD SchoolYearId INT NULL;
EXEC sp_executesql N'UPDATE dbo.KindergartenHours SET SchoolYearId = @year2026;', N'@year2026 INT', @year2026;
ALTER TABLE dbo.KindergartenHours DROP CONSTRAINT UQ_KindergartenHours;
ALTER TABLE dbo.KindergartenHours ALTER COLUMN SchoolYearId INT NOT NULL;
ALTER TABLE dbo.KindergartenHours ADD
    CONSTRAINT FK_KindergartenHours_SchoolYears FOREIGN KEY (SchoolYearId) REFERENCES dbo.SchoolYears (Id),
    CONSTRAINT UQ_KindergartenHours UNIQUE (SchoolYearId, KindergartenId, DayOfWeek);

-- ---- Late pickup periods end with the school year ----
-- A tier belongs to a year, so a period never passes August. On renewal the
-- manager chooses the tier for the new year.
UPDATE dbo.ChildExtendedDays
SET ToMonth = DATEFROMPARTS(CASE WHEN MONTH(FromMonth) >= 9 THEN YEAR(FromMonth) + 1 ELSE YEAR(FromMonth) END, 8, 1)
WHERE ToMonth IS NULL;

ALTER TABLE dbo.ChildExtendedDays DROP CONSTRAINT CK_ChildExtendedDays_Months;
ALTER TABLE dbo.ChildExtendedDays ALTER COLUMN ToMonth DATE NOT NULL;
ALTER TABLE dbo.ChildExtendedDays ADD CONSTRAINT CK_ChildExtendedDays_Months CHECK (
    DAY(FromMonth) = 1 AND DAY(ToMonth) = 1 AND ToMonth >= FromMonth
    -- the same school year: at most 11 months later, and not past August
    AND DATEDIFF(MONTH, FromMonth, ToMonth) <= 11
    AND ToMonth <= DATEFROMPARTS(CASE WHEN MONTH(FromMonth) >= 9 THEN YEAR(FromMonth) + 1 ELSE YEAR(FromMonth) END, 8, 1));

COMMIT;
GO
