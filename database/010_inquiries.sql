/*
    010 - Inquiries, and a registration form the parents fill in
    (specification sections 4.9 and 4.8). Run after 009.

    - An inquiry: parents interested in a kindergarten. The manager writes their
      name, phone and email, and sets a visit; the parents get a reminder the day
      before. Then the registration form is sent to them.
    - The parents fill in the child's and the parents' details in the form, and sign.
      The manager checks the details and approves; only then are the family, the child
      and the registration created (or, on renewal, the details updated).
    - So a form may exist before the child does: it belongs either to a registration
      or to an inquiry, and gets its own Id.
*/
USE KindergartenManager;
GO

SET XACT_ABORT ON;
SET NOCOUNT ON;
BEGIN TRANSACTION;

CREATE TABLE dbo.Inquiries
(
    Id                  INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Inquiries PRIMARY KEY,
    KindergartenId      INT           NOT NULL CONSTRAINT FK_Inquiries_Kindergartens REFERENCES dbo.Kindergartens (Id),
    SchoolYearId        INT           NOT NULL CONSTRAINT FK_Inquiries_SchoolYears REFERENCES dbo.SchoolYears (Id),
    ParentName          NVARCHAR(100) NOT NULL,
    Phone               VARCHAR(20)   NULL,
    Email               NVARCHAR(200) NULL,
    ChildName           NVARCHAR(50)  NULL,
    ChildBirthDate      DATE          NULL,
    DesiredStartDate    DATE          NULL,
    Source              NVARCHAR(100) NULL,
    Notes               NVARCHAR(1000) NULL,
    -- New, VisitScheduled, Visited, FormSent, FormReturned, Converted, NotRelevant
    Status              NVARCHAR(20)  NOT NULL CONSTRAINT DF_Inquiries_Status DEFAULT (N'New')
        CONSTRAINT CK_Inquiries_Status CHECK (Status IN (N'New', N'VisitScheduled', N'Visited', N'FormSent', N'FormReturned', N'Converted', N'NotRelevant')),
    VisitAt             DATETIME2(0)  NULL,
    VisitReminderSentAt DATETIME2(0)  NULL,
    -- After the manager approved the form: the registration that was created.
    ChildSchoolYearId   INT           NULL CONSTRAINT FK_Inquiries_ChildSchoolYears REFERENCES dbo.ChildSchoolYears (Id),
    CreatedAt           DATETIME2(0)  NOT NULL CONSTRAINT DF_Inquiries_CreatedAt DEFAULT SYSDATETIME(),
    CONSTRAINT CK_Inquiries_Contact CHECK (Phone IS NOT NULL OR Email IS NOT NULL)
);

-- ---- RegistrationForms: its own Id; it belongs to a registration or to an inquiry ----
ALTER TABLE dbo.RegistrationForms DROP CONSTRAINT PK_RegistrationForms;
ALTER TABLE dbo.RegistrationForms ADD Id INT IDENTITY(1,1) NOT NULL;
ALTER TABLE dbo.RegistrationForms ALTER COLUMN ChildSchoolYearId INT NULL;
ALTER TABLE dbo.RegistrationForms ADD
    InquiryId          INT NULL CONSTRAINT FK_RegistrationForms_Inquiries REFERENCES dbo.Inquiries (Id),
    -- The details the parents filled in (JSON), and when the manager approved them.
    Details            NVARCHAR(MAX) NULL,
    DetailsSubmittedAt DATETIME2(0)  NULL,
    DetailsAppliedAt   DATETIME2(0)  NULL;
GO

ALTER TABLE dbo.RegistrationForms ADD CONSTRAINT PK_RegistrationForms PRIMARY KEY (Id);
ALTER TABLE dbo.RegistrationForms ADD CONSTRAINT CK_RegistrationForms_Owner
    CHECK (ChildSchoolYearId IS NOT NULL OR InquiryId IS NOT NULL);
CREATE UNIQUE INDEX UX_RegistrationForms_ChildSchoolYear ON dbo.RegistrationForms (ChildSchoolYearId) WHERE ChildSchoolYearId IS NOT NULL;
CREATE UNIQUE INDEX UX_RegistrationForms_Inquiry ON dbo.RegistrationForms (InquiryId) WHERE InquiryId IS NOT NULL;

-- Forms signed on paper before the system: their details are the ones already in it.
UPDATE dbo.RegistrationForms SET DetailsAppliedAt = SignedAt WHERE SignMethod = N'Paper';

-- Sample inquiries (invented).
INSERT INTO dbo.Inquiries (KindergartenId, SchoolYearId, ParentName, Phone, Email, ChildName, ChildBirthDate, Source, Status, VisitAt)
SELECT 1, y.Id, N'רוני אברהם', '050-0000101', N'inquiry1@example.com', N'תמר', '2025-03-14', N'המלצה', N'New', NULL
FROM dbo.SchoolYears y WHERE y.StartYear = 2027
UNION ALL
SELECT 1, y.Id, N'שירן דוד', '050-0000102', N'inquiry2@example.com', N'עומר', '2025-01-02', N'פייסבוק', N'VisitScheduled', DATEADD(HOUR, 17, CAST(DATEADD(DAY, 1, CAST(SYSDATETIME() AS DATE)) AS DATETIME2(0)))
FROM dbo.SchoolYears y WHERE y.StartYear = 2027;

COMMIT TRANSACTION;
GO
