/*
  014: the number of children in a kindergarten comes from its staff.

  By law, each staff member may care for up to 6 children. The staff of each
  kindergarten is planned for each school year (so next year can be planned ahead).
  Only staff who work permanently in that kindergarten count; a staff member who
  fills in (for example half in each kindergarten) does not. The operator counts when
  she is part of the kindergarten's staff.

  Capacity = the smaller of: children per staff member x permanent staff, and the
  kindergarten's maximum (Kindergarten.Capacity, e.g. the size of the building or
  the licence; 0 = no such maximum).
*/
USE KindergartenManager;
GO
SET XACT_ABORT ON;
BEGIN TRANSACTION;
GO

CREATE TABLE dbo.KindergartenStaff
(
    Id             INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_KindergartenStaff PRIMARY KEY,
    SchoolYearId   INT NOT NULL CONSTRAINT FK_KindergartenStaff_SchoolYears REFERENCES dbo.SchoolYears (Id),
    KindergartenId INT NOT NULL CONSTRAINT FK_KindergartenStaff_Kindergartens REFERENCES dbo.Kindergartens (Id),
    EmployeeId     INT NULL     CONSTRAINT FK_KindergartenStaff_Employees REFERENCES dbo.Employees (Id),
    IsOperator     BIT NOT NULL CONSTRAINT DF_KindergartenStaff_IsOperator DEFAULT 0,
    IsPermanent    BIT NOT NULL CONSTRAINT DF_KindergartenStaff_IsPermanent DEFAULT 1,
    -- A row is an employee, or the operator (who is not an employee).
    CONSTRAINT CK_KindergartenStaff_Who CHECK ((EmployeeId IS NOT NULL AND IsOperator = 0) OR (EmployeeId IS NULL AND IsOperator = 1)),
    CONSTRAINT UQ_KindergartenStaff UNIQUE (SchoolYearId, KindergartenId, EmployeeId)
);
GO

-- The staff so far: who works in the kindergarten at the start of each year. Someone
-- who works in more than one kindergarten fills in, and does not count.
INSERT INTO dbo.KindergartenStaff (SchoolYearId, KindergartenId, EmployeeId, IsPermanent)
SELECT y.Id, ek.KindergartenId, ek.EmployeeId,
       CASE WHEN (SELECT COUNT(DISTINCT x.KindergartenId) FROM dbo.EmployeeKindergartens x
                  WHERE x.EmployeeId = ek.EmployeeId AND x.ValidFrom <= DATEFROMPARTS(y.StartYear, 9, 1)
                    AND (x.ValidTo IS NULL OR x.ValidTo >= DATEFROMPARTS(y.StartYear, 9, 1))) = 1 THEN 1 ELSE 0 END
FROM dbo.SchoolYears AS y
JOIN dbo.EmployeeKindergartens AS ek
  ON ek.ValidFrom <= DATEFROMPARTS(y.StartYear, 9, 1) AND (ek.ValidTo IS NULL OR ek.ValidTo >= DATEFROMPARTS(y.StartYear, 9, 1))
JOIN dbo.Employees AS e ON e.Id = ek.EmployeeId AND e.IsActive = 1
JOIN dbo.KindergartenSchoolYears AS a ON a.SchoolYearId = y.Id AND a.KindergartenId = ek.KindergartenId
GROUP BY y.Id, y.StartYear, ek.KindergartenId, ek.EmployeeId;

INSERT INTO dbo.Settings (SchoolYearId, KindergartenId, SettingKey, SettingValue, Description)
SELECT y.Id, NULL, N'Kindergarten.ChildrenPerStaff', N'6', N'ילדים לכל אשת צוות קבועה (לפי החוק: 6)'
FROM dbo.SchoolYears AS y
WHERE NOT EXISTS (SELECT 1 FROM dbo.Settings s WHERE s.SchoolYearId = y.Id AND s.SettingKey = N'Kindergarten.ChildrenPerStaff' AND s.KindergartenId IS NULL);

UPDATE dbo.Settings SET Description = N'מקסימום ילדים בגן, בלי קשר לצוות (מבנה, רישיון). 0 = בלי גבול כזה'
WHERE SettingKey = N'Kindergarten.Capacity';
GO

COMMIT;
GO
