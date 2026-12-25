/*
    005 - Late pickup instead of "staying until 16:30" (specification section 4.4א).
    Run after 004.

    - Each kindergarten has its own hours for each day of the week, and can
      mark days without late pickup (for example a short Friday).
    - Late pickup comes in tiers: time after closing, with a monthly price
      ("half an hour" for 300, "an hour" for 500). Tiers with KindergartenId
      NULL are the defaults, for kindergartens that have not set their own.
    - A late pickup (picking a child up after the allowed time) is recorded,
      and fined after a grace period. The fine is stored with the record, so
      later changes to the settings do not change it.
*/
USE KindergartenManager;
GO

SET XACT_ABORT ON;
SET NOCOUNT ON;
BEGIN TRANSACTION;

-- Opening hours. A day without a row is a day the kindergarten is closed.
CREATE TABLE dbo.KindergartenHours (
    Id                INT IDENTITY(1,1) CONSTRAINT PK_KindergartenHours PRIMARY KEY,
    KindergartenId    INT NOT NULL CONSTRAINT FK_KindergartenHours_Kindergartens REFERENCES dbo.Kindergartens (Id),
    DayOfWeek         TINYINT NOT NULL CONSTRAINT CK_KindergartenHours_Day CHECK (DayOfWeek BETWEEN 0 AND 6),  -- 0 = Sunday
    OpenTime          TIME(0) NOT NULL,
    CloseTime         TIME(0) NOT NULL,
    LatePickupAllowed BIT NOT NULL CONSTRAINT DF_KindergartenHours_LatePickup DEFAULT (1),
    CONSTRAINT UQ_KindergartenHours UNIQUE (KindergartenId, DayOfWeek),
    CONSTRAINT CK_KindergartenHours_Times CHECK (CloseTime > OpenTime)
);

-- Late pickup tiers.
CREATE TABLE dbo.LatePickupOptions (
    Id                INT IDENTITY(1,1) CONSTRAINT PK_LatePickupOptions PRIMARY KEY,
    KindergartenId    INT NULL CONSTRAINT FK_LatePickupOptions_Kindergartens REFERENCES dbo.Kindergartens (Id),
    Name              NVARCHAR(50) NOT NULL,
    MinutesAfterClose SMALLINT NOT NULL CONSTRAINT CK_LatePickupOptions_Minutes CHECK (MinutesAfterClose BETWEEN 1 AND 240),
    MonthlyPrice      DECIMAL(10,2) NOT NULL CONSTRAINT CK_LatePickupOptions_Price CHECK (MonthlyPrice >= 0),
    IsActive          BIT NOT NULL CONSTRAINT DF_LatePickupOptions_IsActive DEFAULT (1),
    CreatedAt         DATETIME2(0) NOT NULL CONSTRAINT DF_LatePickupOptions_CreatedAt DEFAULT (SYSDATETIME())
);

INSERT INTO dbo.LatePickupOptions (KindergartenId, Name, MinutesAfterClose, MonthlyPrice) VALUES
    (NULL, N'חצי שעה', 30, 300),
    (NULL, N'שעה',     60, 500);

-- Each period of late pickup now belongs to a tier. The existing periods
-- (the old "until 16:30" for 300) become the default half-hour tier.
ALTER TABLE dbo.ChildExtendedDays ADD LatePickupOptionId INT NULL
    CONSTRAINT FK_ChildExtendedDays_LatePickupOptions REFERENCES dbo.LatePickupOptions (Id);
GO

UPDATE dbo.ChildExtendedDays
SET LatePickupOptionId = (SELECT Id FROM dbo.LatePickupOptions WHERE KindergartenId IS NULL AND MinutesAfterClose = 30);

ALTER TABLE dbo.ChildExtendedDays ALTER COLUMN LatePickupOptionId INT NOT NULL;

-- Late pickups that were recorded.
CREATE TABLE dbo.LatePickups (
    Id          INT IDENTITY(1,1) CONSTRAINT PK_LatePickups PRIMARY KEY,
    ChildId     INT NOT NULL CONSTRAINT FK_LatePickups_Children REFERENCES dbo.Children (Id),
    PickupDate  DATE NOT NULL,
    PickedUpAt  TIME(0) NOT NULL,
    ExpectedBy  TIME(0) NOT NULL,      -- closing time, or the end of the child's tier
    MinutesLate SMALLINT NOT NULL,
    FineAmount  DECIMAL(10,2) NOT NULL CONSTRAINT CK_LatePickups_Fine CHECK (FineAmount >= 0),
    Notes       NVARCHAR(200) NULL,
    CreatedAt   DATETIME2(0) NOT NULL CONSTRAINT DF_LatePickups_CreatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT UQ_LatePickups UNIQUE (ChildId, PickupDate)
);

-- The new charge line type.
ALTER TABLE dbo.ChargeLines DROP CONSTRAINT CK_ChargeLines_LineType;
ALTER TABLE dbo.ChargeLines ADD CONSTRAINT CK_ChargeLines_LineType CHECK (LineType IN
    (N'Monthly', N'FirstPayment', N'Deposit', N'August', N'Camp', N'ExtendedDay', N'LateFine', N'Extra', N'Credit'));

-- The price now lives on each tier. The fine and its grace period are settings.
DELETE FROM dbo.Settings WHERE SettingKey = N'Billing.ExtendedDayPrice';
INSERT INTO dbo.Settings (KindergartenId, SettingKey, SettingValue, ValidFrom, Description) VALUES
    (NULL, N'Billing.LateFineAmount',       N'50', '2026-09-01', N'קנס איחור באיסוף, ליום'),
    (NULL, N'Billing.LateFineGraceMinutes', N'10', '2026-09-01', N'דקות חסד לפני קנס איחור');

-- Sample hours: Sunday to Thursday, 07:30 to 16:00, in both sample kindergartens.
INSERT INTO dbo.KindergartenHours (KindergartenId, DayOfWeek, OpenTime, CloseTime)
SELECT k.Id, d.DayOfWeek, '07:30', '16:00'
FROM dbo.Kindergartens k
CROSS JOIN (VALUES (0), (1), (2), (3), (4)) AS d (DayOfWeek);

COMMIT TRANSACTION;
GO
