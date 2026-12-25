/*
    009 - The registration form: the contract with the parents
    (specification section 4.8). Run after 008.

    - Each school year has a registration form, written once with fields such as
      {{שם הילד}} and filled for each child. A kindergarten may have its own form.
    - A child is registered only after the deposit is paid AND the form is signed.
      Until both are done the place is held until the due date, so the status
      PendingDeposit becomes Pending ("completing the registration").
    - The form is signed digitally through a personal link sent to the parents,
      or a signed copy is uploaded. What was signed is kept exactly as it was.
    - Children registered before this script signed on paper.
*/
USE KindergartenManager;
GO

SET XACT_ABORT ON;
SET NOCOUNT ON;
BEGIN TRANSACTION;

-- ---- Pending: the deposit and the signed form ----
ALTER TABLE dbo.ChildSchoolYears DROP CONSTRAINT CK_ChildSchoolYears_DueDate;
ALTER TABLE dbo.ChildSchoolYears DROP CONSTRAINT CK_ChildSchoolYears_Status;

UPDATE dbo.ChildSchoolYears SET Status = N'Pending' WHERE Status = N'PendingDeposit';

ALTER TABLE dbo.ChildSchoolYears ADD CONSTRAINT CK_ChildSchoolYears_Status
    CHECK (Status IN (N'Waitlist', N'Pending', N'Registered', N'Cancelled'));
ALTER TABLE dbo.ChildSchoolYears ADD CONSTRAINT CK_ChildSchoolYears_DueDate
    CHECK (Status <> N'Pending' OR DepositDueDate IS NOT NULL);

-- ---- The form of each school year (KindergartenId NULL = all the kindergartens) ----
CREATE TABLE dbo.FormTemplates
(
    Id             INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_FormTemplates PRIMARY KEY,
    SchoolYearId   INT            NOT NULL CONSTRAINT FK_FormTemplates_SchoolYears REFERENCES dbo.SchoolYears (Id),
    KindergartenId INT            NULL     CONSTRAINT FK_FormTemplates_Kindergartens REFERENCES dbo.Kindergartens (Id),
    Title          NVARCHAR(200)  NOT NULL,
    Body           NVARCHAR(MAX)  NOT NULL,
    UpdatedAt      DATETIME2(0)   NOT NULL CONSTRAINT DF_FormTemplates_UpdatedAt DEFAULT SYSDATETIME(),
    CONSTRAINT UQ_FormTemplates UNIQUE (SchoolYearId, KindergartenId)
);

-- ---- Each child's form for a school year ----
CREATE TABLE dbo.RegistrationForms
(
    ChildSchoolYearId INT NOT NULL
        CONSTRAINT PK_RegistrationForms PRIMARY KEY
        CONSTRAINT FK_RegistrationForms_ChildSchoolYears REFERENCES dbo.ChildSchoolYears (Id),

    -- What was sent: the form filled for the child, kept as it was.
    Title             NVARCHAR(200)  NULL,
    Content           NVARCHAR(MAX)  NULL,
    SentAt            DATETIME2(0)   NULL,
    SentTo            NVARCHAR(200)  NULL,
    -- The personal link: only a hash of the code is kept, never the code itself.
    TokenHash         CHAR(64)       NULL,
    TokenExpiresAt    DATETIME2(0)   NULL,

    -- Signed: Digital (through the link), Upload (a signed copy) or Paper (before this system).
    SignMethod        NVARCHAR(10)   NULL
        CONSTRAINT CK_RegistrationForms_SignMethod CHECK (SignMethod IN (N'Digital', N'Upload', N'Paper')),
    SignedAt          DATETIME2(0)   NULL,
    SignerName        NVARCHAR(100)  NULL,
    SignerNationalId  CHAR(9)        NULL,
    SignatureImage    VARBINARY(MAX) NULL,
    SignerIp          NVARCHAR(45)   NULL,
    SignerUserAgent   NVARCHAR(400)  NULL,
    -- A hash of the text that was signed, to show it was not changed afterwards.
    ContentHash       CHAR(64)       NULL,

    -- An uploaded signed copy (PDF or picture).
    FileName          NVARCHAR(200)  NULL,
    FileContentType   NVARCHAR(100)  NULL,
    FileData          VARBINARY(MAX) NULL,

    CONSTRAINT CK_RegistrationForms_Signed CHECK (SignMethod IS NULL OR SignedAt IS NOT NULL)
);

CREATE UNIQUE INDEX UX_RegistrationForms_TokenHash ON dbo.RegistrationForms (TokenHash) WHERE TokenHash IS NOT NULL;

-- Children registered before the digital form signed on paper.
INSERT INTO dbo.RegistrationForms (ChildSchoolYearId, SignMethod, SignedAt, Title)
SELECT Id, N'Paper', SYSDATETIME(), N'נחתם על נייר, לפני הטופס במערכת'
FROM dbo.ChildSchoolYears
WHERE Status = N'Registered';

-- A first form for every year; it is replaced by the kindergarten's own text in the settings page.
INSERT INTO dbo.FormTemplates (SchoolYearId, KindergartenId, Title, Body)
SELECT y.Id, NULL, N'טופס רישום לשנת הלימודים {{שנת הלימודים}}',
N'# פרטי הילד
שם הילד: {{שם הילד}}
מספר זהות: {{מספר זהות הילד}}
תאריך לידה: {{תאריך לידה}}
ההורים: {{שמות ההורים}}
טלפון: {{טלפון}} · מייל: {{מייל}}

# הגן
{{שם הגן}}, {{כתובת הגן}}
שנת הלימודים: {{שנת הלימודים}}, מתאריך {{תאריך התחלה}}
שעות פעילות: {{שעות פעילות}}

# תשלום
מחיר חודשי: {{מחיר חודשי}}
הנחה: {{הנחה}}
לתשלום בכל חודש: {{מחיר אחרי הנחה}}
יציאה מאוחרת: {{יציאה מאוחרת}} ({{מחיר יציאה מאוחרת}} לחודש)
מקדמה: {{מקדמה}}. המקדמה מקוזזת מהתשלום הראשון של השנה.

# הצהרה
אנו, ההורים, קראנו את תנאי הרישום ומסכימים להם.
הרישום מושלם אחרי תשלום המקדמה וחתימה על הטופס.'
FROM dbo.SchoolYears y;

COMMIT TRANSACTION;
GO
