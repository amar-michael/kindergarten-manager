/*
    003 - Staying until 16:30 for a monthly addition (specification section 4.8).
    Run after 002. Adds a table, a setting, a charge line type, and sample periods.
*/
USE KindergartenManager;
GO

SET XACT_ABORT ON;
SET NOCOUNT ON;
BEGIN TRANSACTION;

-- The months in which a child stays until 16:30. A child can start or stop
-- from a given month, so each start is a row; ToMonth NULL = not stopped.
CREATE TABLE dbo.ChildExtendedDays (
    Id        INT IDENTITY(1,1) CONSTRAINT PK_ChildExtendedDays PRIMARY KEY,
    ChildId   INT NOT NULL CONSTRAINT FK_ChildExtendedDays_Children REFERENCES dbo.Children (Id),
    FromMonth DATE NOT NULL,   -- the 1st of the first month
    ToMonth   DATE NULL,       -- the 1st of the last month, included
    CONSTRAINT CK_ChildExtendedDays_Months CHECK (
        DAY(FromMonth) = 1
        AND (ToMonth IS NULL OR (DAY(ToMonth) = 1 AND ToMonth >= FromMonth)))
);
CREATE INDEX IX_ChildExtendedDays_ChildId ON dbo.ChildExtendedDays (ChildId, FromMonth);

-- The new charge line type.
ALTER TABLE dbo.ChargeLines DROP CONSTRAINT CK_ChargeLines_LineType;
ALTER TABLE dbo.ChargeLines ADD CONSTRAINT CK_ChargeLines_LineType CHECK (LineType IN
    (N'Monthly', N'FirstPayment', N'Deposit', N'August', N'Camp', N'ExtendedDay', N'Extra', N'Credit'));

INSERT INTO dbo.Settings (KindergartenId, SettingKey, SettingValue, ValidFrom, Description) VALUES
    (NULL, N'Billing.ExtendedDayPrice', N'300', '2026-09-01', N'תוספת חודשית לשהייה עד 16:30, ללא הנחה');

-- Sample periods: all year, from January, and September to February.
INSERT INTO dbo.ChildExtendedDays (ChildId, FromMonth, ToMonth)
SELECT c.Id, v.FromMonth, v.ToMonth
FROM (VALUES
        (N'נועם',  N'לוי',    CAST('2026-09-01' AS DATE), CAST(NULL AS DATE)),
        (N'שירה',  N'ביטון',  '2027-01-01', NULL),
        (N'מאיה',  N'כהן',    '2026-09-01', '2027-02-01')
     ) AS v (FirstName, LastName, FromMonth, ToMonth)
JOIN dbo.Children c ON c.FirstName = v.FirstName AND c.LastName = v.LastName;

COMMIT TRANSACTION;
GO
