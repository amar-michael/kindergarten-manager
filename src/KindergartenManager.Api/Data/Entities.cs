namespace KindergartenManager.Api.Data;

// One class per table that the API uses so far. Each property maps to a
// column with the same name. The database scripts in /database are the
// source of truth: these classes follow them, not the other way around.

public class Kindergarten
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Address { get; set; }
    public bool IsActive { get; set; }

    /// <summary>"#RRGGBB", chosen by the kindergarten manager. Null = the default gold.</summary>
    public string? ThemeColor { get; set; }

    public List<Child> Children { get; set; } = [];
}

public class Family
{
    public int Id { get; set; }
    public string FamilyName { get; set; } = "";
    public string? Notes { get; set; }
    public bool IsActive { get; set; }

    public List<Parent> Parents { get; set; } = [];
    public List<Child> Children { get; set; } = [];
}

public class Parent
{
    public int Id { get; set; }
    public int FamilyId { get; set; }
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string? NationalId { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public bool IsPrimaryContact { get; set; }
}

public class Child
{
    public int Id { get; set; }
    public int FamilyId { get; set; }
    public int KindergartenId { get; set; }
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string? NationalId { get; set; }
    public DateOnly? BirthDate { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public decimal AdaptationHours { get; set; }
    public decimal DepositAmount { get; set; }
    public string? Notes { get; set; }

    public Family Family { get; set; } = null!;
    public Kindergarten Kindergarten { get; set; } = null!;
    public List<ChildPricing> PricingAgreements { get; set; } = [];
    public List<ChildExtendedDay> ExtendedDays { get; set; } = [];
}

/// <summary>A row of the ChildExtendedDays table: months with the 16:30 addition.</summary>
public class ChildExtendedDay
{
    public int Id { get; set; }
    public int ChildId { get; set; }
    public DateOnly FromMonth { get; set; }
    public DateOnly? ToMonth { get; set; }
}

/// <summary>A row of the PricingAgreements table.</summary>
public class ChildPricing
{
    public int Id { get; set; }
    public int ChildId { get; set; }
    public decimal BasePrice { get; set; }
    public string DiscountType { get; set; } = "None";
    public decimal DiscountValue { get; set; }
    public decimal? AugustAmountOverride { get; set; }
    public DateOnly ValidFrom { get; set; }
    public DateOnly? ValidTo { get; set; }
}

public class Employee
{
    public int Id { get; set; }
    public int? UserId { get; set; }
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string NationalId { get; set; } = "";
    public string? Phone { get; set; }
    public bool IsActive { get; set; }

    public List<EmployeeKindergarten> Kindergartens { get; set; } = [];
}

public class EmployeeKindergarten
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public int KindergartenId { get; set; }
    public decimal DailyFare { get; set; }
    public decimal WeeklyFare { get; set; }
    public decimal MonthlyFare { get; set; }
    public DateOnly ValidFrom { get; set; }
    public DateOnly? ValidTo { get; set; }

    public Kindergarten Kindergarten { get; set; } = null!;
}

public class WorkShift
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public int KindergartenId { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public string Status { get; set; } = "Pending";
}

public class Setting
{
    public int Id { get; set; }
    public int? KindergartenId { get; set; }
    public string SettingKey { get; set; } = "";
    public string SettingValue { get; set; } = "";
    public DateOnly ValidFrom { get; set; }
}
