/*
  013: the operator's signature, and the holiday calendar of each school year.

  - OperatorProfile: one operator for all the kindergartens: name, ID number and a
    signature drawn once. A kindergarten can still have its own name and ID
    (Kindergartens.OperatorName / OperatorNationalId), but by default they are empty
    and the profile is used.
  - Each signed form keeps a copy of the operator's details and signature, so that a
    later change of signature does not change a signed contract.
  - Calendars: the holiday calendar of a school year: a general one, and a kindergarten
    can have its own (like the registration form). Approving a calendar sends it to the
    parents; ApprovedHash tells whether it changed since.
  - CalendarEvents: holidays (the kindergarten is closed), camp days and special days.
*/
USE KindergartenManager;
GO
SET XACT_ABORT ON;
BEGIN TRANSACTION;
GO

CREATE TABLE dbo.OperatorProfile
(
    Id                 INT            NOT NULL CONSTRAINT PK_OperatorProfile PRIMARY KEY
                                               CONSTRAINT CK_OperatorProfile_Single CHECK (Id = 1),
    Name               NVARCHAR(100)  NULL,
    NationalId         CHAR(9)        NULL,
    SignatureImage     VARBINARY(MAX) NULL,
    SignatureUpdatedAt DATETIME2(0)   NULL
);
GO

-- The details entered so far for a kindergarten become the general ones.
INSERT INTO dbo.OperatorProfile (Id, Name, NationalId)
SELECT 1,
       (SELECT TOP 1 OperatorName FROM dbo.Kindergartens WHERE OperatorName IS NOT NULL ORDER BY Id),
       (SELECT TOP 1 OperatorNationalId FROM dbo.Kindergartens WHERE OperatorNationalId IS NOT NULL ORDER BY Id);

UPDATE dbo.Kindergartens SET OperatorName = NULL, OperatorNationalId = NULL;

ALTER TABLE dbo.RegistrationForms ADD
    OperatorName       NVARCHAR(100)  NULL,
    OperatorNationalId CHAR(9)        NULL,
    OperatorSignature  VARBINARY(MAX) NULL;
GO

CREATE TABLE dbo.Calendars
(
    Id             INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Calendars PRIMARY KEY,
    SchoolYearId   INT          NOT NULL CONSTRAINT FK_Calendars_SchoolYears REFERENCES dbo.SchoolYears (Id),
    KindergartenId INT          NULL     CONSTRAINT FK_Calendars_Kindergartens REFERENCES dbo.Kindergartens (Id),
    ApprovedAt     DATETIME2(0) NULL,
    ApprovedHash   CHAR(64)     NULL,
    SentAt         DATETIME2(0) NULL,
    SentCount      INT          NOT NULL CONSTRAINT DF_Calendars_SentCount DEFAULT 0,
    CONSTRAINT UQ_Calendars UNIQUE (SchoolYearId, KindergartenId)
);

CREATE TABLE dbo.CalendarEvents
(
    Id         INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_CalendarEvents PRIMARY KEY,
    CalendarId INT           NOT NULL CONSTRAINT FK_CalendarEvents_Calendars REFERENCES dbo.Calendars (Id) ON DELETE CASCADE,
    Kind       VARCHAR(10)   NOT NULL CONSTRAINT CK_CalendarEvents_Kind CHECK (Kind IN ('Holiday', 'Camp', 'Special')),
    Title      NVARCHAR(100) NOT NULL,
    FromDate   DATE          NOT NULL,
    ToDate     DATE          NOT NULL,
    Notes      NVARCHAR(200) NULL,
    CONSTRAINT CK_CalendarEvents_Dates CHECK (ToDate >= FromDate)
);
CREATE INDEX IX_CalendarEvents_Calendar ON dbo.CalendarEvents (CalendarId, FromDate);
GO

COMMIT;
GO
