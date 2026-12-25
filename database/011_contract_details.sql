/*
  011: what the registration contract needs, and contracts that change.

  - Details the contract asks for: the family's address, the child's health fund,
    consent to photos, and the people allowed to pick the child up.
  - The kindergarten's operator (the contract is signed with her): name and ID number.
    Filled in on the settings page; the sample data has no real details.
  - Personal terms for one child's contract (for example a discount agreed with the family).
  - A contract that changed after it was signed is replaced by a corrected one, signed
    again. The old one is kept, marked as replaced, and linked to the one that replaced it.
  - The time the form text was filled, to know whether it is still up to date.
*/
USE KindergartenManager;
GO
SET XACT_ABORT ON;
BEGIN TRANSACTION;
GO

ALTER TABLE dbo.Families ADD Address NVARCHAR(200) NULL;
ALTER TABLE dbo.Children ADD HealthFund NVARCHAR(30) NULL, PhotoConsent BIT NULL;
ALTER TABLE dbo.Kindergartens ADD OperatorName NVARCHAR(100) NULL, OperatorNationalId CHAR(9) NULL;
GO

CREATE TABLE dbo.AuthorizedPickups
(
    Id        INT IDENTITY PRIMARY KEY,
    ChildId   INT NOT NULL CONSTRAINT FK_AuthorizedPickups_Child REFERENCES dbo.Children (Id) ON DELETE CASCADE,
    Name      NVARCHAR(100) NOT NULL,
    Relation  NVARCHAR(50) NULL,       -- סבתא, דוד, שכנה...
    Phone     VARCHAR(20) NOT NULL,
    SortOrder TINYINT NOT NULL CONSTRAINT DF_AuthorizedPickups_Sort DEFAULT 0
);
CREATE INDEX IX_AuthorizedPickups_Child ON dbo.AuthorizedPickups (ChildId);
GO

ALTER TABLE dbo.RegistrationForms ADD
    PersonalTerms    NVARCHAR(1000) NULL,
    ContentFilledAt  DATETIME2(0) NULL,
    ReplacedAt       DATETIME2(0) NULL,
    ReplacedByFormId INT NULL CONSTRAINT FK_RegistrationForms_ReplacedBy REFERENCES dbo.RegistrationForms (Id);
GO

-- A replaced form belongs to no one directly: it is found through the form that replaced it.
ALTER TABLE dbo.RegistrationForms DROP CONSTRAINT CK_RegistrationForms_Owner;
ALTER TABLE dbo.RegistrationForms ADD CONSTRAINT CK_RegistrationForms_Owner
    CHECK (ChildSchoolYearId IS NOT NULL OR InquiryId IS NOT NULL OR ReplacedAt IS NOT NULL);
GO

UPDATE dbo.RegistrationForms
SET ContentFilledAt = COALESCE(DetailsSubmittedAt, SignedAt, SentAt)
WHERE Content IS NOT NULL;

-- Sample operators (invented). The real details are typed on the settings page.
UPDATE dbo.Kindergartens SET OperatorName = N'מפעילה לדוגמה' WHERE OperatorName IS NULL;
GO

COMMIT;
GO
