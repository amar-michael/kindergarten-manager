/*
    001 - Create the tables.
    Run once, after 000. Tables are created in dependency order:
    a table is created only after the tables it points to.

    Conventions:
    - Id INT IDENTITY as the primary key of every main table.
    - NVARCHAR for all text, so Hebrew is stored correctly.
    - DECIMAL(10,2) for money. Never FLOAT: it cannot store 0.1 exactly.
    - ValidFrom / ValidTo for values that change over time (prices, fares,
      addresses), so old months are still calculated with the old values.
    - IsActive instead of deleting rows that other rows depend on.
    - National ID numbers are stored as CHAR(9) text, not numbers, so leading
      zeros are kept. The database checks digits only; the check digit is
      validated in C# (stage 2).
    - SQL Server does not index foreign keys automatically, so the ones used
      for lookups get an index here.
*/
USE KindergartenManager;
GO

SET XACT_ABORT ON;
BEGIN TRANSACTION;

/* ---------- Kindergartens and users ---------- */

CREATE TABLE dbo.Kindergartens (
    Id        INT IDENTITY(1,1) CONSTRAINT PK_Kindergartens PRIMARY KEY,
    Name      NVARCHAR(100) NOT NULL CONSTRAINT UQ_Kindergartens_Name UNIQUE,
    Address   NVARCHAR(200) NULL,
    IsActive  BIT NOT NULL CONSTRAINT DF_Kindergartens_IsActive DEFAULT (1),
    CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_Kindergartens_CreatedAt DEFAULT (SYSDATETIME())
);

-- Login and password columns are added in stage 5 (authentication).
CREATE TABLE dbo.Users (
    Id                 INT IDENTITY(1,1) CONSTRAINT PK_Users PRIMARY KEY,
    Email              NVARCHAR(200) NOT NULL CONSTRAINT UQ_Users_Email UNIQUE,
    DisplayName        NVARCHAR(100) NOT NULL,
    IsGeneralManager   BIT NOT NULL CONSTRAINT DF_Users_IsGeneralManager DEFAULT (0),
    IsActive           BIT NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT (1),
    CreatedAt          DATETIME2(0) NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT (SYSDATETIME())
);

-- Which kindergartens a user can access, and what they may see there.
-- A general manager sees everything and needs no rows here.
CREATE TABLE dbo.UserKindergartens (
    UserId          INT NOT NULL CONSTRAINT FK_UserKindergartens_Users REFERENCES dbo.Users (Id),
    KindergartenId  INT NOT NULL CONSTRAINT FK_UserKindergartens_Kindergartens REFERENCES dbo.Kindergartens (Id),
    Role            NVARCHAR(20) NOT NULL
        CONSTRAINT CK_UserKindergartens_Role CHECK (Role IN (N'Manager', N'Staff')),
    CanViewBilling  BIT NOT NULL CONSTRAINT DF_UserKindergartens_CanViewBilling  DEFAULT (0),
    CanViewSalaries BIT NOT NULL CONSTRAINT DF_UserKindergartens_CanViewSalaries DEFAULT (0),
    CanViewExpenses BIT NOT NULL CONSTRAINT DF_UserKindergartens_CanViewExpenses DEFAULT (0),
    CONSTRAINT PK_UserKindergartens PRIMARY KEY (UserId, KindergartenId)
);

/* ---------- Families, parents and children ---------- */

-- Payments belong to a family, so siblings can be paid for together.
CREATE TABLE dbo.Families (
    Id         INT IDENTITY(1,1) CONSTRAINT PK_Families PRIMARY KEY,
    FamilyName NVARCHAR(100) NOT NULL,
    Notes      NVARCHAR(500) NULL,
    IsActive   BIT NOT NULL CONSTRAINT DF_Families_IsActive DEFAULT (1),
    CreatedAt  DATETIME2(0) NOT NULL CONSTRAINT DF_Families_CreatedAt DEFAULT (SYSDATETIME())
);

CREATE TABLE dbo.Parents (
    Id               INT IDENTITY(1,1) CONSTRAINT PK_Parents PRIMARY KEY,
    FamilyId         INT NOT NULL CONSTRAINT FK_Parents_Families REFERENCES dbo.Families (Id),
    FirstName        NVARCHAR(50) NOT NULL,
    LastName         NVARCHAR(50) NOT NULL,
    NationalId       CHAR(9) NULL,          -- optional; needed later for insurance claims
    Phone            VARCHAR(20) NULL,
    Email            NVARCHAR(200) NULL,
    IsPrimaryContact BIT NOT NULL CONSTRAINT DF_Parents_IsPrimaryContact DEFAULT (0),
    CONSTRAINT CK_Parents_NationalId CHECK (NationalId NOT LIKE '%[^0-9]%')
);
CREATE INDEX IX_Parents_FamilyId ON dbo.Parents (FamilyId);
-- Unique only among the rows that have a value (several parents may have none).
CREATE UNIQUE INDEX UX_Parents_NationalId ON dbo.Parents (NationalId) WHERE NationalId IS NOT NULL;

CREATE TABLE dbo.Children (
    Id               INT IDENTITY(1,1) CONSTRAINT PK_Children PRIMARY KEY,
    FamilyId         INT NOT NULL CONSTRAINT FK_Children_Families REFERENCES dbo.Families (Id),
    KindergartenId   INT NOT NULL CONSTRAINT FK_Children_Kindergartens REFERENCES dbo.Kindergartens (Id),
    FirstName        NVARCHAR(50) NOT NULL,
    LastName         NVARCHAR(50) NOT NULL,
    NationalId       CHAR(9) NULL,          -- optional; needed later for insurance claims
    BirthDate        DATE NULL,
    StartDate        DATE NOT NULL,
    EndDate          DATE NULL,            -- NULL = still enrolled
    AdaptationHours  DECIMAL(5,2) NOT NULL CONSTRAINT DF_Children_AdaptationHours DEFAULT (0),
    DepositAmount    DECIMAL(10,2) NOT NULL CONSTRAINT DF_Children_DepositAmount DEFAULT (0),
    Notes            NVARCHAR(500) NULL,
    CreatedAt        DATETIME2(0) NOT NULL CONSTRAINT DF_Children_CreatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT CK_Children_Dates CHECK (EndDate IS NULL OR EndDate >= StartDate),
    CONSTRAINT CK_Children_NationalId CHECK (NationalId NOT LIKE '%[^0-9]%')
);
CREATE INDEX IX_Children_FamilyId       ON dbo.Children (FamilyId);
CREATE INDEX IX_Children_KindergartenId ON dbo.Children (KindergartenId);
CREATE UNIQUE INDEX UX_Children_NationalId ON dbo.Children (NationalId) WHERE NationalId IS NOT NULL;

-- The monthly price agreed for a child. A new row is added when it changes.
CREATE TABLE dbo.PricingAgreements (
    Id            INT IDENTITY(1,1) CONSTRAINT PK_PricingAgreements PRIMARY KEY,
    ChildId       INT NOT NULL CONSTRAINT FK_PricingAgreements_Children REFERENCES dbo.Children (Id),
    BasePrice     DECIMAL(10,2) NOT NULL,
    DiscountType  NVARCHAR(10) NOT NULL CONSTRAINT DF_PricingAgreements_DiscountType DEFAULT (N'None')
        CONSTRAINT CK_PricingAgreements_DiscountType CHECK (DiscountType IN (N'None', N'Fixed', N'Percent')),
    DiscountValue DECIMAL(10,2) NOT NULL CONSTRAINT DF_PricingAgreements_DiscountValue DEFAULT (0),
    AugustAmountOverride DECIMAL(10,2) NULL, -- a personal August deal that overrides the rule
    ValidFrom     DATE NOT NULL,
    ValidTo       DATE NULL,
    CONSTRAINT CK_PricingAgreements_Values CHECK (
        BasePrice >= 0 AND DiscountValue >= 0
        AND (DiscountType <> N'Percent' OR DiscountValue <= 100)
        AND (ValidTo IS NULL OR ValidTo >= ValidFrom))
);
CREATE INDEX IX_PricingAgreements_ChildId ON dbo.PricingAgreements (ChildId, ValidFrom);

/* ---------- Staff ---------- */

CREATE TABLE dbo.Employees (
    Id          INT IDENTITY(1,1) CONSTRAINT PK_Employees PRIMARY KEY,
    UserId      INT NULL CONSTRAINT FK_Employees_Users REFERENCES dbo.Users (Id), -- set once she can log in
    FirstName   NVARCHAR(50) NOT NULL,
    LastName    NVARCHAR(50) NOT NULL,
    NationalId  CHAR(9) NOT NULL CONSTRAINT UQ_Employees_NationalId UNIQUE -- needed by the accountant
        CONSTRAINT CK_Employees_NationalId CHECK (NationalId NOT LIKE '%[^0-9]%'),
    Phone       VARCHAR(20) NULL,
    IsActive    BIT NOT NULL CONSTRAINT DF_Employees_IsActive DEFAULT (1),
    CreatedAt   DATETIME2(0) NOT NULL CONSTRAINT DF_Employees_CreatedAt DEFAULT (SYSDATETIME())
);

CREATE TABLE dbo.EmployeeRates (
    Id          INT IDENTITY(1,1) CONSTRAINT PK_EmployeeRates PRIMARY KEY,
    EmployeeId  INT NOT NULL CONSTRAINT FK_EmployeeRates_Employees REFERENCES dbo.Employees (Id),
    HourlyRate  DECIMAL(10,2) NOT NULL CONSTRAINT CK_EmployeeRates_HourlyRate CHECK (HourlyRate > 0),
    ValidFrom   DATE NOT NULL,
    ValidTo     DATE NULL,
    CONSTRAINT UQ_EmployeeRates UNIQUE (EmployeeId, ValidFrom)
);

CREATE TABLE dbo.EmployeeAddresses (
    Id          INT IDENTITY(1,1) CONSTRAINT PK_EmployeeAddresses PRIMARY KEY,
    EmployeeId  INT NOT NULL CONSTRAINT FK_EmployeeAddresses_Employees REFERENCES dbo.Employees (Id),
    Street      NVARCHAR(100) NOT NULL,
    City        NVARCHAR(50) NOT NULL,
    ValidFrom   DATE NOT NULL,
    ValidTo     DATE NULL,
    CONSTRAINT UQ_EmployeeAddresses UNIQUE (EmployeeId, ValidFrom)
);

-- Which kindergartens an employee works in, and her public transport fares
-- to each one. A new row is added when the fares change.
CREATE TABLE dbo.EmployeeKindergartens (
    Id              INT IDENTITY(1,1) CONSTRAINT PK_EmployeeKindergartens PRIMARY KEY,
    EmployeeId      INT NOT NULL CONSTRAINT FK_EmployeeKindergartens_Employees REFERENCES dbo.Employees (Id),
    KindergartenId  INT NOT NULL CONSTRAINT FK_EmployeeKindergartens_Kindergartens REFERENCES dbo.Kindergartens (Id),
    DailyFare       DECIMAL(10,2) NOT NULL CONSTRAINT DF_EmployeeKindergartens_DailyFare   DEFAULT (0),
    WeeklyFare      DECIMAL(10,2) NOT NULL CONSTRAINT DF_EmployeeKindergartens_WeeklyFare  DEFAULT (0),
    MonthlyFare     DECIMAL(10,2) NOT NULL CONSTRAINT DF_EmployeeKindergartens_MonthlyFare DEFAULT (0),
    ValidFrom       DATE NOT NULL,
    ValidTo         DATE NULL,
    CONSTRAINT UQ_EmployeeKindergartens UNIQUE (EmployeeId, KindergartenId, ValidFrom)
);

CREATE TABLE dbo.WorkShifts (
    Id               INT IDENTITY(1,1) CONSTRAINT PK_WorkShifts PRIMARY KEY,
    EmployeeId       INT NOT NULL CONSTRAINT FK_WorkShifts_Employees REFERENCES dbo.Employees (Id),
    KindergartenId   INT NOT NULL CONSTRAINT FK_WorkShifts_Kindergartens REFERENCES dbo.Kindergartens (Id),
    StartTime        DATETIME2(0) NOT NULL,  -- Israel local time
    EndTime          DATETIME2(0) NULL,      -- NULL = still on shift
    Status           NVARCHAR(20) NOT NULL CONSTRAINT DF_WorkShifts_Status DEFAULT (N'Pending')
        CONSTRAINT CK_WorkShifts_Status CHECK (Status IN (N'Pending', N'Approved', N'Rejected')),
    ApprovedByUserId INT NULL CONSTRAINT FK_WorkShifts_Users REFERENCES dbo.Users (Id),
    ApprovedAt       DATETIME2(0) NULL,
    Notes            NVARCHAR(200) NULL,
    CONSTRAINT CK_WorkShifts_Times CHECK (EndTime IS NULL OR EndTime > StartTime)
);
CREATE INDEX IX_WorkShifts_Employee_Start ON dbo.WorkShifts (EmployeeId, StartTime);
CREATE INDEX IX_WorkShifts_Kindergarten_Start ON dbo.WorkShifts (KindergartenId, StartTime);

CREATE TABLE dbo.LeaveRequests (
    Id               INT IDENTITY(1,1) CONSTRAINT PK_LeaveRequests PRIMARY KEY,
    EmployeeId       INT NOT NULL CONSTRAINT FK_LeaveRequests_Employees REFERENCES dbo.Employees (Id),
    LeaveType        NVARCHAR(10) NOT NULL
        CONSTRAINT CK_LeaveRequests_LeaveType CHECK (LeaveType IN (N'Vacation', N'Sick')),
    FromDate         DATE NOT NULL,
    ToDate           DATE NOT NULL,
    AttachmentPath   NVARCHAR(400) NULL,      -- e.g. a sick note
    Status           NVARCHAR(20) NOT NULL CONSTRAINT DF_LeaveRequests_Status DEFAULT (N'Pending')
        CONSTRAINT CK_LeaveRequests_Status CHECK (Status IN (N'Pending', N'Approved', N'Rejected')),
    ApprovedByUserId INT NULL CONSTRAINT FK_LeaveRequests_Users REFERENCES dbo.Users (Id),
    ApprovedAt       DATETIME2(0) NULL,
    CreatedAt        DATETIME2(0) NOT NULL CONSTRAINT DF_LeaveRequests_CreatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT CK_LeaveRequests_Dates CHECK (ToDate >= FromDate)
);
CREATE INDEX IX_LeaveRequests_Employee_From ON dbo.LeaveRequests (EmployeeId, FromDate);

/* ---------- Billing ---------- */

-- One charge per child per month. Once approved it is never edited:
-- corrections are new lines (Credit / Extra) on a later charge.
CREATE TABLE dbo.Charges (
    Id            INT IDENTITY(1,1) CONSTRAINT PK_Charges PRIMARY KEY,
    ChildId       INT NOT NULL CONSTRAINT FK_Charges_Children REFERENCES dbo.Children (Id),
    BillingMonth  DATE NOT NULL,   -- always the 1st of the month
    Status        NVARCHAR(20) NOT NULL CONSTRAINT DF_Charges_Status DEFAULT (N'Draft')
        CONSTRAINT CK_Charges_Status CHECK (Status IN (N'Draft', N'Approved')),
    CreatedAt     DATETIME2(0) NOT NULL CONSTRAINT DF_Charges_CreatedAt DEFAULT (SYSDATETIME()),
    ApprovedAt    DATETIME2(0) NULL,
    CONSTRAINT UQ_Charges_Child_Month UNIQUE (ChildId, BillingMonth),
    CONSTRAINT CK_Charges_FirstOfMonth CHECK (DAY(BillingMonth) = 1)
);

CREATE TABLE dbo.ChargeLines (
    Id          INT IDENTITY(1,1) CONSTRAINT PK_ChargeLines PRIMARY KEY,
    ChargeId    INT NOT NULL CONSTRAINT FK_ChargeLines_Charges REFERENCES dbo.Charges (Id),
    LineType    NVARCHAR(20) NOT NULL
        CONSTRAINT CK_ChargeLines_LineType CHECK (LineType IN
            (N'Monthly', N'FirstPayment', N'Deposit', N'August', N'Camp', N'Extra', N'Credit')),
    Description NVARCHAR(200) NOT NULL,
    Quantity    DECIMAL(7,2) NOT NULL CONSTRAINT DF_ChargeLines_Quantity DEFAULT (1),
    UnitPrice   DECIMAL(10,2) NOT NULL,
    Amount      AS CAST(Quantity * UnitPrice AS DECIMAL(10,2)) PERSISTED  -- negative for credits
);
CREATE INDEX IX_ChargeLines_ChargeId ON dbo.ChargeLines (ChargeId);

CREATE TABLE dbo.Payments (
    Id          INT IDENTITY(1,1) CONSTRAINT PK_Payments PRIMARY KEY,
    FamilyId    INT NOT NULL CONSTRAINT FK_Payments_Families REFERENCES dbo.Families (Id),
    PaymentDate DATE NOT NULL,
    Amount      DECIMAL(10,2) NOT NULL CONSTRAINT CK_Payments_Amount CHECK (Amount > 0),
    Method      NVARCHAR(20) NOT NULL
        CONSTRAINT CK_Payments_Method CHECK (Method IN (N'Transfer', N'Check', N'Cash', N'Other')),
    Reference   NVARCHAR(50) NULL,     -- check number or transfer reference
    Notes       NVARCHAR(200) NULL,
    CreatedAt   DATETIME2(0) NOT NULL CONSTRAINT DF_Payments_CreatedAt DEFAULT (SYSDATETIME())
);
CREATE INDEX IX_Payments_Family_Date ON dbo.Payments (FamilyId, PaymentDate);

/* ---------- Expenses ---------- */

-- A list the owner manages herself. Statuses elsewhere are CHECK lists because
-- the code depends on them; categories are data, so they get their own table.
-- IsActive hides a category from new expenses without breaking old ones.
CREATE TABLE dbo.ExpenseCategories (
    Id        INT IDENTITY(1,1) CONSTRAINT PK_ExpenseCategories PRIMARY KEY,
    Name      NVARCHAR(50) NOT NULL CONSTRAINT UQ_ExpenseCategories_Name UNIQUE,
    IsActive  BIT NOT NULL CONSTRAINT DF_ExpenseCategories_IsActive DEFAULT (1),
    SortOrder INT NOT NULL CONSTRAINT DF_ExpenseCategories_SortOrder DEFAULT (0)
);

CREATE TABLE dbo.Expenses (
    Id              INT IDENTITY(1,1) CONSTRAINT PK_Expenses PRIMARY KEY,
    KindergartenId  INT NOT NULL CONSTRAINT FK_Expenses_Kindergartens REFERENCES dbo.Kindergartens (Id),
    Supplier        NVARCHAR(100) NULL,
    InvoiceNumber   NVARCHAR(50) NULL,
    InvoiceDate     DATE NULL,
    Amount          DECIMAL(10,2) NULL,
    CategoryId      INT NULL CONSTRAINT FK_Expenses_ExpenseCategories REFERENCES dbo.ExpenseCategories (Id),
    IsRecurring     BIT NOT NULL CONSTRAINT DF_Expenses_IsRecurring DEFAULT (0),
    FilePath        NVARCHAR(400) NULL,
    Status          NVARCHAR(20) NOT NULL CONSTRAINT DF_Expenses_Status DEFAULT (N'PendingReview')
        CONSTRAINT CK_Expenses_Status CHECK (Status IN (N'PendingReview', N'Approved', N'Rejected')),
    AiSuggestion    NVARCHAR(MAX) NULL,   -- what the AI read, kept for comparison with the approved values
    ReviewedByUserId INT NULL CONSTRAINT FK_Expenses_Users REFERENCES dbo.Users (Id),
    ReviewedAt      DATETIME2(0) NULL,
    CreatedAt       DATETIME2(0) NOT NULL CONSTRAINT DF_Expenses_CreatedAt DEFAULT (SYSDATETIME()),
    -- An approved expense must have all its details.
    CONSTRAINT CK_Expenses_ApprovedComplete CHECK (Status <> N'Approved' OR
        (Supplier IS NOT NULL AND InvoiceDate IS NOT NULL AND Amount IS NOT NULL AND CategoryId IS NOT NULL))
);
CREATE INDEX IX_Expenses_Kindergarten_Date ON dbo.Expenses (KindergartenId, InvoiceDate);

/* ---------- Settings and audit ---------- */

-- Prices and rules that change over time. KindergartenId NULL = applies to all.
CREATE TABLE dbo.Settings (
    Id              INT IDENTITY(1,1) CONSTRAINT PK_Settings PRIMARY KEY,
    KindergartenId  INT NULL CONSTRAINT FK_Settings_Kindergartens REFERENCES dbo.Kindergartens (Id),
    SettingKey      NVARCHAR(50) NOT NULL,
    SettingValue    NVARCHAR(200) NOT NULL,
    ValidFrom       DATE NOT NULL,
    Description     NVARCHAR(200) NULL,
    CONSTRAINT UQ_Settings UNIQUE (KindergartenId, SettingKey, ValidFrom)
);

CREATE TABLE dbo.AuditLog (
    Id          BIGINT IDENTITY(1,1) CONSTRAINT PK_AuditLog PRIMARY KEY,
    UserId      INT NULL CONSTRAINT FK_AuditLog_Users REFERENCES dbo.Users (Id),
    TableName   NVARCHAR(50) NOT NULL,
    RecordId    INT NOT NULL,
    Action      NVARCHAR(10) NOT NULL
        CONSTRAINT CK_AuditLog_Action CHECK (Action IN (N'Insert', N'Update', N'Delete')),
    OldValues   NVARCHAR(MAX) NULL,   -- JSON
    NewValues   NVARCHAR(MAX) NULL,   -- JSON
    ChangedAt   DATETIME2(0) NOT NULL CONSTRAINT DF_AuditLog_ChangedAt DEFAULT (SYSDATETIME())
);
CREATE INDEX IX_AuditLog_Table_Record ON dbo.AuditLog (TableName, RecordId);

COMMIT TRANSACTION;
GO

PRINT N'All tables were created.';
