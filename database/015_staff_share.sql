/*
  015: staff count by the share of a position in the kindergarten.

  A staff member may work a full position in a kindergarten or a part of one (for
  example half in each of two kindergartens). The shares are added up, and only whole
  positions count: two halves that complete each other are one staff member (6 children).
*/
USE KindergartenManager;
GO
SET XACT_ABORT ON;
BEGIN TRANSACTION;
GO

ALTER TABLE dbo.KindergartenStaff ADD Share DECIMAL(3,2) NOT NULL CONSTRAINT DF_KindergartenStaff_Share DEFAULT 1
    CONSTRAINT CK_KindergartenStaff_Share CHECK (Share > 0 AND Share <= 1);
GO

-- So far: permanent = a full position; filling in = half.
UPDATE dbo.KindergartenStaff SET Share = CASE WHEN IsPermanent = 1 THEN 1 ELSE 0.5 END;

ALTER TABLE dbo.KindergartenStaff DROP CONSTRAINT DF_KindergartenStaff_IsPermanent;
ALTER TABLE dbo.KindergartenStaff DROP COLUMN IsPermanent;
GO

COMMIT;
GO
