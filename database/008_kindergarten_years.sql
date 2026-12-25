/*
    008 - Which kindergartens are active in each school year
    (specification section 4.6). Run after 007.

    A kindergarten may open in a later year or close at the end of a year.
    Only kindergartens active in a year take registrations and renewals for it,
    and the side menu shows the kindergartens of the current year.
    A new school year starts with the kindergartens of the year before.
*/
USE KindergartenManager;
GO

SET XACT_ABORT ON;
SET NOCOUNT ON;
BEGIN TRANSACTION;

CREATE TABLE dbo.KindergartenSchoolYears
(
    KindergartenId INT      NOT NULL,
    SchoolYearId   INT      NOT NULL,
    CreatedAt      DATETIME2(0) NOT NULL CONSTRAINT DF_KindergartenSchoolYears_CreatedAt DEFAULT SYSDATETIME(),
    CONSTRAINT PK_KindergartenSchoolYears PRIMARY KEY (KindergartenId, SchoolYearId),
    CONSTRAINT FK_KindergartenSchoolYears_Kindergartens FOREIGN KEY (KindergartenId) REFERENCES dbo.Kindergartens (Id),
    CONSTRAINT FK_KindergartenSchoolYears_SchoolYears FOREIGN KEY (SchoolYearId) REFERENCES dbo.SchoolYears (Id)
);

-- Every active kindergarten is active in every year that exists today.
INSERT INTO dbo.KindergartenSchoolYears (KindergartenId, SchoolYearId)
SELECT k.Id, y.Id
FROM dbo.Kindergartens k
CROSS JOIN dbo.SchoolYears y
WHERE k.IsActive = 1;

COMMIT TRANSACTION;
GO
