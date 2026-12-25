/*
  012: billing rules from the registration contract.

  - The late pickup fine is for each half hour late (or part of one), not once a day.
    The length of the block is a setting (0 = once a day).
  - A child who leaves from 1 June on pays until the end of the school year. The month
    is a setting (0 = no such rule), and the manager can exempt a family, for one
    registration (one school year).
*/
USE KindergartenManager;
GO
SET XACT_ABORT ON;
BEGIN TRANSACTION;
GO

ALTER TABLE dbo.ChildSchoolYears ADD NoRefundExempt BIT NOT NULL CONSTRAINT DF_ChildSchoolYears_NoRefundExempt DEFAULT 0;
GO

INSERT INTO dbo.Settings (SchoolYearId, KindergartenId, SettingKey, SettingValue, Description)
SELECT y.Id, NULL, s.SettingKey, s.SettingValue, s.Description
FROM dbo.SchoolYears AS y
CROSS JOIN (VALUES
    (N'Billing.LateFineBlockMinutes', N'30', N'קנס איחור לכל כמה דקות איחור (או חלק מהן). 0 = פעם ביום'),
    (N'Billing.NoRefundFromMonth', N'6', N'עזיבה מתחילת חודש זה: תשלום עד סוף השנה. 0 = בלי הכלל')
) AS s (SettingKey, SettingValue, Description)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Settings x WHERE x.SchoolYearId = y.Id AND x.SettingKey = s.SettingKey AND x.KindergartenId IS NULL);

UPDATE dbo.Settings SET Description = N'קנס איחור באיסוף' WHERE SettingKey = N'Billing.LateFineAmount';
GO

COMMIT;
GO
