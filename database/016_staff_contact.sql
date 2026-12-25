/*
  016: contact details of the staff, shown on the kindergarten page:
  an email for each employee, and a phone and email for the operator.
*/
USE KindergartenManager;
GO

IF COL_LENGTH('dbo.Employees', 'Email') IS NULL
    ALTER TABLE dbo.Employees ADD Email NVARCHAR(200) NULL;
GO

IF COL_LENGTH('dbo.OperatorProfile', 'Phone') IS NULL
    ALTER TABLE dbo.OperatorProfile ADD Phone VARCHAR(20) NULL, Email NVARCHAR(200) NULL;
GO
