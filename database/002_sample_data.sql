/*
    002 - Sample data. Every name, phone, ID number and address here is invented.
    ID numbers are tiny numbers with a valid check digit, so they cannot be anyone's real ID.
    Run after 001, on an empty database.

    Charges and payments are not inserted: the billing engine (stage 2)
    will calculate them from this data.
*/
USE KindergartenManager;
GO

SET XACT_ABORT ON;
SET NOCOUNT ON;
BEGIN TRANSACTION;

/* ---------- Kindergartens ---------- */
INSERT INTO dbo.Kindergartens (Name, Address) VALUES
    (N'גן החמניות', N'רחוב הדוגמה 1, עיר לדוגמה'),
    (N'גן הפרפרים', N'שדרות הניסיון 12, עיר לדוגמה');

DECLARE @Sunflowers INT = (SELECT Id FROM dbo.Kindergartens WHERE Name = N'גן החמניות');
DECLARE @Butterflies INT = (SELECT Id FROM dbo.Kindergartens WHERE Name = N'גן הפרפרים');

/* ---------- Users ---------- */
INSERT INTO dbo.Users (Email, DisplayName, IsGeneralManager) VALUES
    (N'owner@example.com',   N'רונית מנהלת', 1),
    (N'manager@example.com', N'דנה כהן',     0),
    (N'staff1@example.com',  N'מיכל לוי',    0),
    (N'staff2@example.com',  N'שירה אברהם',  0);

-- Dana manages the butterflies kindergarten and may see billing, but not salaries.
INSERT INTO dbo.UserKindergartens (UserId, KindergartenId, Role, CanViewBilling, CanViewSalaries, CanViewExpenses)
SELECT u.Id, k.Id, v.Role, v.Billing, v.Salaries, v.Expenses
FROM (VALUES
        (N'manager@example.com', N'גן הפרפרים', N'Manager', 1, 0, 1),
        (N'staff1@example.com',  N'גן החמניות', N'Staff',   0, 0, 0),
        (N'staff2@example.com',  N'גן החמניות', N'Staff',   0, 0, 0),
        (N'staff2@example.com',  N'גן הפרפרים', N'Staff',   0, 0, 0)
     ) AS v (Email, Kindergarten, Role, Billing, Salaries, Expenses)
JOIN dbo.Users u         ON u.Email = v.Email
JOIN dbo.Kindergartens k ON k.Name  = v.Kindergarten;

/* ---------- Families, parents and children ---------- */
INSERT INTO dbo.Families (FamilyName) VALUES
    (N'משפחת כהן'), (N'משפחת לוי'), (N'משפחת מזרחי'), (N'משפחת פרץ'),
    (N'משפחת ביטון'), (N'משפחת דהן'), (N'משפחת אזולאי'), (N'משפחת פרידמן'), (N'משפחת שפירא');

INSERT INTO dbo.Parents (FamilyId, FirstName, LastName, Phone, Email, IsPrimaryContact)
SELECT f.Id, v.FirstName, v.LastName, v.Phone, v.Email, v.IsPrimary
FROM (VALUES
        (N'משפחת כהן',    N'יעל',   N'כהן',    '050-0000001', N'parent1@example.com', 1),
        (N'משפחת כהן',    N'אורי',  N'כהן',    '050-0000002', NULL,                   0),
        (N'משפחת לוי',    N'נועה',  N'לוי',    '050-0000003', N'parent3@example.com', 1),
        (N'משפחת מזרחי',  N'אבי',   N'מזרחי',  '050-0000004', N'parent4@example.com', 1),
        (N'משפחת פרץ',    N'הדס',   N'פרץ',    '050-0000005', N'parent5@example.com', 1),
        (N'משפחת ביטון',  N'משה',   N'ביטון',  '050-0000006', NULL,                   1),
        (N'משפחת דהן',    N'רחל',   N'דהן',    '050-0000007', N'parent7@example.com', 1),
        (N'משפחת אזולאי', N'תמר',   N'אזולאי', '050-0000008', N'parent8@example.com', 1),
        (N'משפחת פרידמן', N'דניאל', N'פרידמן', '050-0000009', N'parent9@example.com', 1),
        (N'משפחת שפירא',  N'ליאת',  N'שפירא',  '050-0000010', N'parent10@example.com', 1)
     ) AS v (Family, FirstName, LastName, Phone, Email, IsPrimary)
JOIN dbo.Families f ON f.FamilyName = v.Family;

-- The children cover the billing cases: siblings, a discount, a start after
-- the 20th, a late joiner (April), and a child who left mid-year.
INSERT INTO dbo.Children (FamilyId, KindergartenId, FirstName, LastName, BirthDate, StartDate, EndDate, AdaptationHours, DepositAmount, Notes)
SELECT f.Id, k.Id, v.FirstName, v.LastName, v.BirthDate, v.StartDate, v.EndDate, v.Adaptation, 500, v.Notes
FROM (VALUES
        (N'משפחת כהן',    N'גן החמניות', N'איתי',  N'כהן',    '2024-03-10', '2026-09-01', NULL,         0, NULL),
        (N'משפחת כהן',    N'גן החמניות', N'מאיה',  N'כהן',    '2025-05-02', '2026-09-01', NULL,         0, N'אחות של איתי'),
        (N'משפחת לוי',    N'גן החמניות', N'נועם',  N'לוי',    '2024-11-20', '2026-09-01', NULL,         0, NULL),
        (N'משפחת מזרחי',  N'גן החמניות', N'אלה',   N'מזרחי',  '2025-01-15', '2026-10-25', NULL,         6, N'התחילה אחרי ה-20 בחודש'),
        (N'משפחת פרץ',    N'גן החמניות', N'יונתן', N'פרץ',    '2024-08-08', '2026-09-01', '2027-01-31', 0, N'עוזב בסוף ינואר'),
        (N'משפחת ביטון',  N'גן הפרפרים', N'שירה',  N'ביטון',  '2024-06-30', '2026-09-01', NULL,         0, NULL),
        (N'משפחת דהן',    N'גן הפרפרים', N'עומר',  N'דהן',    '2025-02-11', '2026-11-03', NULL,         0, NULL),
        (N'משפחת אזולאי', N'גן הפרפרים', N'תמר',   N'אזולאי', '2024-12-01', '2026-09-01', NULL,         0, NULL),
        (N'משפחת אזולאי', N'גן הפרפרים', N'אריאל', N'אזולאי', '2025-09-09', '2026-09-01', NULL,         0, N'אח של תמר'),
        (N'משפחת פרידמן', N'גן הפרפרים', N'רוני',  N'פרידמן', '2025-04-04', '2027-04-05', NULL,         0, N'מצטרף באפריל'),
        (N'משפחת שפירא',  N'גן החמניות', N'גיא',   N'שפירא',  '2024-10-10', '2026-12-01', NULL,         0, NULL)
     ) AS v (Family, Kindergarten, FirstName, LastName, BirthDate, StartDate, EndDate, Adaptation, Notes)
JOIN dbo.Families f      ON f.FamilyName = v.Family
JOIN dbo.Kindergartens k ON k.Name       = v.Kindergarten;

-- Invented ID numbers (valid check digit, far below any real one).
-- Roni has none yet, to show the field is optional.
UPDATE p SET NationalId = v.NationalId
FROM dbo.Parents p
JOIN (VALUES
        (N'יעל', '000000059'),
        (N'אורי', '000000067'),
        (N'נועה', '000000075'),
        (N'אבי', '000000083'),
        (N'הדס', '000000091'),
        (N'משה', '000000109'),
        (N'רחל', '000000117'),
        (N'תמר', '000000125'),
        (N'דניאל', '000000133'),
        (N'ליאת', '000000141')
     ) AS v (FirstName, NationalId) ON v.FirstName = p.FirstName;

UPDATE c SET NationalId = v.NationalId
FROM dbo.Children c
JOIN (VALUES
        (N'איתי', '000000158'),
        (N'מאיה', '000000166'),
        (N'נועם', '000000174'),
        (N'אלה', '000000182'),
        (N'יונתן', '000000190'),
        (N'שירה', '000000208'),
        (N'עומר', '000000216'),
        (N'תמר', '000000224'),
        (N'אריאל', '000000232'),
        (N'רוני', NULL),
        (N'גיא', '000000257')
     ) AS v (FirstName, NationalId) ON v.FirstName = c.FirstName;

-- Prices: everyone pays the base price from the day they started, except
-- the Cohen siblings (10% each) and the Levi family (300 NIS fixed discount).
INSERT INTO dbo.PricingAgreements (ChildId, BasePrice, DiscountType, DiscountValue, ValidFrom)
SELECT c.Id, 3900,
       CASE WHEN f.FamilyName = N'משפחת כהן' THEN N'Percent'
            WHEN f.FamilyName = N'משפחת לוי' THEN N'Fixed' ELSE N'None' END,
       CASE WHEN f.FamilyName = N'משפחת כהן' THEN 10
            WHEN f.FamilyName = N'משפחת לוי' THEN 300 ELSE 0 END,
       c.StartDate
FROM dbo.Children c
JOIN dbo.Families f ON f.Id = c.FamilyId;

/* ---------- Staff ---------- */
INSERT INTO dbo.Employees (UserId, FirstName, LastName, NationalId, Phone)
SELECT u.Id, v.FirstName, v.LastName, v.NationalId, v.Phone
FROM (VALUES
        (N'staff1@example.com', N'מיכל', N'לוי',    '000000018', '052-0000001'),
        (N'staff2@example.com', N'שירה', N'אברהם',  '000000026', '052-0000002'),
        (NULL,                  N'אסתר', N'גולן',   '000000034', '052-0000003'),
        (N'manager@example.com',N'דנה',  N'כהן',    '000000042', '052-0000004')
     ) AS v (Email, FirstName, LastName, NationalId, Phone)
LEFT JOIN dbo.Users u ON u.Email = v.Email;

INSERT INTO dbo.EmployeeRates (EmployeeId, HourlyRate, ValidFrom)
SELECT e.Id, v.Rate, '2026-09-01'
FROM (VALUES ('000000018', 45.00), ('000000026', 42.00), ('000000034', 40.00), ('000000042', 55.00)) AS v (NationalId, Rate)
JOIN dbo.Employees e ON e.NationalId = v.NationalId;

-- Michal's raise from December shows how a rate changes over time.
UPDATE dbo.EmployeeRates SET ValidTo = '2026-11-30'
WHERE EmployeeId = (SELECT Id FROM dbo.Employees WHERE NationalId = '000000018');
INSERT INTO dbo.EmployeeRates (EmployeeId, HourlyRate, ValidFrom)
SELECT Id, 48.00, '2026-12-01' FROM dbo.Employees WHERE NationalId = '000000018';

INSERT INTO dbo.EmployeeAddresses (EmployeeId, Street, City, ValidFrom)
SELECT e.Id, v.Street, N'עיר לדוגמה', '2026-09-01'
FROM (VALUES ('000000018', N'רחוב א 5'), ('000000026', N'רחוב ב 17'), ('000000034', N'רחוב ג 3'), ('000000042', N'רחוב ד 40')) AS v (NationalId, Street)
JOIN dbo.Employees e ON e.NationalId = v.NationalId;

-- Fares are invented. Shira works in both kindergartens.
INSERT INTO dbo.EmployeeKindergartens (EmployeeId, KindergartenId, DailyFare, WeeklyFare, MonthlyFare, ValidFrom)
SELECT e.Id, k.Id, v.Daily, v.Weekly, v.Monthly, '2026-09-01'
FROM (VALUES
        ('000000018', N'גן החמניות', 15.00, 60.00, 220.00),
        ('000000026', N'גן החמניות', 15.00, 60.00, 220.00),
        ('000000026', N'גן הפרפרים', 22.00, 85.00, 290.00),
        ('000000034', N'גן החמניות',  0.00,  0.00,   0.00),   -- lives within walking distance
        ('000000042', N'גן הפרפרים', 15.00, 60.00, 220.00)
     ) AS v (NationalId, Kindergarten, Daily, Weekly, Monthly)
JOIN dbo.Employees e     ON e.NationalId = v.NationalId
JOIN dbo.Kindergartens k ON k.Name       = v.Kindergarten;

/* ---------- Shifts for November and December 2026 ---------- */
-- Builds one row per work day (Sunday to Thursday) without a loop.
-- 1900-01-07 was a Sunday, so DATEDIFF(...) % 7 gives 0 = Sunday ... 6 = Saturday,
-- whatever the server's language or DATEFIRST setting.
WITH Days AS (
    SELECT CAST('2026-11-01' AS DATE) AS WorkDate
    UNION ALL
    SELECT DATEADD(DAY, 1, WorkDate) FROM Days WHERE WorkDate < '2026-12-22'
),
WorkDays AS (
    SELECT WorkDate, DATEDIFF(DAY, '1900-01-07', WorkDate) % 7 AS DayOfWeek
    FROM Days
    WHERE DATEDIFF(DAY, '1900-01-07', WorkDate) % 7 BETWEEN 0 AND 4
),
Schedule AS (   -- who works where, on which days of the week, and when
    SELECT * FROM (VALUES
        ('000000018', N'גן החמניות', 0, 4, '07:15', '15:30'),
        ('000000026', N'גן החמניות', 0, 2, '07:30', '14:00'),  -- Sunday to Tuesday
        ('000000026', N'גן הפרפרים', 3, 4, '07:30', '14:00'),  -- Wednesday and Thursday
        ('000000034', N'גן החמניות', 1, 3, '12:00', '16:30'),  -- afternoons, Monday to Wednesday
        ('000000042', N'גן הפרפרים', 0, 4, '07:00', '16:00')
    ) AS p (NationalId, Kindergarten, FromDay, ToDay, StartAt, EndAt)
)
INSERT INTO dbo.WorkShifts (EmployeeId, KindergartenId, StartTime, EndTime, Status)
SELECT e.Id, k.Id,
       DATEADD(MINUTE, DATEDIFF(MINUTE, '00:00', CAST(p.StartAt AS TIME)), CAST(d.WorkDate AS DATETIME2(0))),
       DATEADD(MINUTE, DATEDIFF(MINUTE, '00:00', CAST(p.EndAt   AS TIME)), CAST(d.WorkDate AS DATETIME2(0))),
       -- The last week of the sample is still waiting for approval.
       CASE WHEN d.WorkDate >= '2026-12-16' THEN N'Pending' ELSE N'Approved' END
FROM WorkDays d
JOIN Schedule p              ON d.DayOfWeek BETWEEN p.FromDay AND p.ToDay
JOIN dbo.Employees e     ON e.NationalId = p.NationalId
JOIN dbo.Kindergartens k ON k.Name       = p.Kindergarten
-- Days off are not shifts: remove the days covered by the leave below.
WHERE NOT (p.NationalId = '000000018' AND d.WorkDate BETWEEN '2026-11-18' AND '2026-11-19')
  AND NOT (p.NationalId = '000000042' AND d.WorkDate BETWEEN '2026-12-06' AND '2026-12-10')
OPTION (MAXRECURSION 400);

/* ---------- Leave ---------- */
INSERT INTO dbo.LeaveRequests (EmployeeId, LeaveType, FromDate, ToDate, AttachmentPath, Status)
SELECT e.Id, v.LeaveType, v.FromDate, v.ToDate, v.Attachment, v.Status
FROM (VALUES
        ('000000018', N'Sick',     '2026-11-18', '2026-11-19', N'sample/sick-note.pdf', N'Approved'),
        ('000000042', N'Vacation', '2026-12-06', '2026-12-10', NULL,                    N'Approved'),
        ('000000026', N'Vacation', '2027-01-10', '2027-01-12', NULL,                    N'Pending')
     ) AS v (NationalId, LeaveType, FromDate, ToDate, Attachment, Status)
JOIN dbo.Employees e ON e.NationalId = v.NationalId;

/* ---------- Expenses ---------- */
INSERT INTO dbo.ExpenseCategories (Name, SortOrder) VALUES
    (N'ארנונה', 10), (N'מים', 20), (N'חשמל', 30), (N'תקשורת', 40),
    (N'מזון', 50), (N'ציוד וצעצועים', 60);

INSERT INTO dbo.Expenses (KindergartenId, Supplier, InvoiceNumber, InvoiceDate, Amount, CategoryId, IsRecurring, Status)
SELECT k.Id, v.Supplier, v.InvoiceNumber, v.InvoiceDate, v.Amount, ec.Id, v.IsRecurring, v.Status
FROM (VALUES
        (N'גן החמניות', N'העירייה',         N'A-1001', '2026-11-01', 1240.00, N'ארנונה',       1, N'Approved'),
        (N'גן החמניות', N'תאגיד המים',      N'W-2210', '2026-11-15',  386.40, N'מים',          1, N'Approved'),
        (N'גן החמניות', N'חברת התקשורת',    N'T-7781', '2026-11-20',  149.90, N'תקשורת',       1, N'Approved'),
        (N'גן החמניות', N'חברת החשמל',      N'E-5521', '2026-11-28',  912.30, N'חשמל',         1, N'Approved'),
        (N'גן החמניות', N'סופר השכונה',     N'S-0912', '2026-12-03',  455.75, N'מזון',         0, N'Approved'),
        (N'גן הפרפרים', N'העירייה',         N'A-1002', '2026-11-01', 1580.00, N'ארנונה',       1, N'Approved'),
        (N'גן הפרפרים', N'חנות הצעצועים',   N'K-3340', '2026-12-08',  620.00, N'ציוד וצעצועים', 0, N'Approved'),
        (N'גן הפרפרים', NULL,               NULL,      NULL,            NULL, NULL,            0, N'PendingReview')
     ) AS v (Kindergarten, Supplier, InvoiceNumber, InvoiceDate, Amount, Category, IsRecurring, Status)
JOIN dbo.Kindergartens k ON k.Name = v.Kindergarten
LEFT JOIN dbo.ExpenseCategories ec ON ec.Name = v.Category;  -- LEFT: the unread invoice has no category yet

/* ---------- Settings (apply to all kindergartens) ---------- */
INSERT INTO dbo.Settings (KindergartenId, SettingKey, SettingValue, ValidFrom, Description) VALUES
    (NULL, N'Billing.BasePrice',          N'3900', '2026-09-01', N'מחיר חודשי בסיסי'),
    (NULL, N'Billing.Deposit',            N'500',  '2026-09-01', N'מקדמה בהרשמה'),
    (NULL, N'Billing.AdaptationHourRate', N'50',   '2026-09-01', N'מחיר שעת הסתגלות'),
    (NULL, N'Billing.LateStartDay',       N'20',   '2026-09-01', N'מי שמתחיל אחרי היום הזה משלם לפי שעות הסתגלות'),
    (NULL, N'Billing.CampDayPrice',       N'250',  '2026-09-01', N'מחיר יום קייטנה'),
    (NULL, N'Billing.AugustPercent.04',   N'80',   '2026-09-01', N'אחוז אוגוסט למצטרפים באפריל'),
    (NULL, N'Billing.AugustPercent.05',   N'60',   '2026-09-01', N'אחוז אוגוסט למצטרפים במאי'),
    (NULL, N'Billing.AugustPercent.06',   N'40',   '2026-09-01', N'אחוז אוגוסט למצטרפים ביוני'),
    (NULL, N'Billing.AugustPercent.07',   N'20',   '2026-09-01', N'אחוז אוגוסט למצטרפים ביולי'),
    (NULL, N'Billing.AugustRounding',     N'100',  '2026-09-01', N'עיגול סכום אוגוסט'),
    (NULL, N'Travel.DailyCap',            N'0',    '2026-09-01', N'תקרה יומית לפי החוק: לעדכן מהמקור הרשמי לפני שימוש אמיתי');

COMMIT TRANSACTION;
GO

PRINT N'Sample data was inserted.';
