namespace KindergartenManager.Api.Data;

// One class per table that the API uses so far. Each property maps to a
// column with the same name. The database scripts in /database are the
// source of truth: these classes follow them, not the other way around.

/// <summary>A school year, September to August. StartYear 2026 = September 2026 to August 2027.</summary>
public class SchoolYearRecord
{
    public int Id { get; set; }
    public short StartYear { get; set; }
    /// <summary>The Hebrew year, e.g. תשפ״ז.</summary>
    public string Name { get; set; } = "";
}

public class Kindergarten
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Address { get; set; }
    public bool IsActive { get; set; }

    /// <summary>"#RRGGBB", chosen by the kindergarten manager. Null = the default gold.</summary>
    public string? ThemeColor { get; set; }

    /// <summary>The kindergarten's operator, who signs the contract with the parents.</summary>
    public string? OperatorName { get; set; }
    public string? OperatorNationalId { get; set; }

    public List<Child> Children { get; set; } = [];

    /// <summary>The school years in which the kindergarten is active.</summary>
    public List<KindergartenSchoolYear> SchoolYears { get; set; } = [];
}

/// <summary>A kindergarten is active in a school year.</summary>
public class KindergartenSchoolYear
{
    public int KindergartenId { get; set; }
    public int SchoolYearId { get; set; }
    public SchoolYearRecord SchoolYear { get; set; } = null!;
}

/// <summary>Parents interested in a kindergarten, before they register.</summary>
public class Inquiry
{
    public int Id { get; set; }
    public int KindergartenId { get; set; }
    public Kindergarten Kindergarten { get; set; } = null!;
    public int SchoolYearId { get; set; }
    public SchoolYearRecord SchoolYear { get; set; } = null!;
    public string ParentName { get; set; } = "";
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? ChildName { get; set; }
    public DateOnly? ChildBirthDate { get; set; }
    public DateOnly? DesiredStartDate { get; set; }
    public string? Source { get; set; }
    public string? Notes { get; set; }
    /// <summary>InquiryStatus as text.</summary>
    public string Status { get; set; } = "New";
    public DateTime? VisitAt { get; set; }
    public DateTime? VisitReminderSentAt { get; set; }
    /// <summary>The registration created from the inquiry, after the manager approved its form.</summary>
    public int? ChildSchoolYearId { get; set; }
    public ChildSchoolYear? Registration { get; set; }
    public DateTime CreatedAt { get; set; }
    public RegistrationForm? Form { get; set; }
}

public class Family
{
    public int Id { get; set; }
    public string FamilyName { get; set; } = "";
    public string? Address { get; set; }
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
    public string? Notes { get; set; }

    public Family Family { get; set; } = null!;
    public Kindergarten Kindergarten { get; set; } = null!;
    /// <summary>The child's registration for each school year.</summary>
    public string? HealthFund { get; set; }

    /// <summary>The parents agree that the child appears in photos. Null = not asked yet.</summary>
    public bool? PhotoConsent { get; set; }

    public List<ChildSchoolYear> Registrations { get; set; } = [];
    public List<ChildExtendedDay> ExtendedDays { get; set; } = [];
    public List<AuthorizedPickup> Pickups { get; set; } = [];
    public List<LatePickup> LatePickups { get; set; } = [];
}

/// <summary>Months with late pickup, in one tier.</summary>
public class ChildExtendedDay
{
    public int Id { get; set; }
    public int ChildId { get; set; }
    public DateOnly FromMonth { get; set; }
    /// <summary>The last month, included. Never after August of the same school year.</summary>
    public DateOnly ToMonth { get; set; }
    public int LatePickupOptionId { get; set; }
    public LatePickupOption LatePickupOption { get; set; } = null!;
}

/// <summary>A late pickup tier: time after closing, for a monthly price. KindergartenId null = a default tier.</summary>
public class LatePickupOption
{
    public int Id { get; set; }
    public int SchoolYearId { get; set; }
    public SchoolYearRecord SchoolYear { get; set; } = null!;
    public int? KindergartenId { get; set; }
    public string Name { get; set; } = "";
    public short MinutesAfterClose { get; set; }
    public decimal MonthlyPrice { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>A kindergarten's hours on one day of the week (a row of KindergartenHours).</summary>
public class KindergartenDayHours
{
    public int Id { get; set; }
    public int SchoolYearId { get; set; }
    public SchoolYearRecord SchoolYear { get; set; } = null!;
    public int KindergartenId { get; set; }
    /// <summary>0 = Sunday, as in .NET's DayOfWeek.</summary>
    public byte DayOfWeek { get; set; }
    public TimeOnly OpenTime { get; set; }
    public TimeOnly CloseTime { get; set; }
    public bool LatePickupAllowed { get; set; } = true;
}

/// <summary>A recorded late pickup, with the fine as calculated at the time.</summary>
public class LatePickup
{
    public int Id { get; set; }
    public int ChildId { get; set; }
    public DateOnly PickupDate { get; set; }
    public TimeOnly PickedUpAt { get; set; }
    public TimeOnly ExpectedBy { get; set; }
    public short MinutesLate { get; set; }
    public decimal FineAmount { get; set; }
    public string? Notes { get; set; }
}

/// <summary>
/// A child's registration for one school year: its status, the deposit and the price.
/// A child is registered (and charged) only after paying the deposit.
/// </summary>
public class ChildSchoolYear
{
    public int Id { get; set; }
    public int ChildId { get; set; }
    public Child Child { get; set; } = null!;
    public int SchoolYearId { get; set; }
    public SchoolYearRecord SchoolYear { get; set; } = null!;

    /// <summary>Waitlist, Pending (completing: deposit and signed form), Registered or Cancelled (RegistrationStatus).</summary>
    public string Status { get; set; } = "Registered";

    /// <summary>The manager exempted the family from paying until the end of the year after leaving in June or later.</summary>
    public bool NoRefundExempt { get; set; }
    public decimal DepositAmount { get; set; }
    /// <summary>The place is held until this day.</summary>
    public DateOnly? DepositDueDate { get; set; }
    public DateOnly? DepositPaidDate { get; set; }
    /// <summary>The place in the waiting list; smaller = earlier.</summary>
    public int? WaitlistOrder { get; set; }

    public decimal BasePrice { get; set; }
    public string DiscountType { get; set; } = "None";
    public decimal DiscountValue { get; set; }
    public decimal? AugustAmountOverride { get; set; }

    /// <summary>The registration form (the contract) for this year, once sent or signed.</summary>
    public RegistrationForm? Form { get; set; }
}

/// <summary>The registration form of a school year, with fields such as {{שם הילד}}. KindergartenId null = all the kindergartens.</summary>
public class FormTemplateRecord
{
    public int Id { get; set; }
    public int SchoolYearId { get; set; }
    public SchoolYearRecord SchoolYear { get; set; } = null!;
    public int? KindergartenId { get; set; }
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public DateTime UpdatedAt { get; set; }
}

/// <summary>
/// A registration form: what was sent, the details the parents filled in, and how it was
/// signed. It belongs to a child's registration for a school year, or to an inquiry
/// (before the child exists); after the manager approves an inquiry's form, to both.
/// </summary>
public class RegistrationForm
{
    public int Id { get; set; }
    public int? ChildSchoolYearId { get; set; }
    public ChildSchoolYear? Registration { get; set; }
    public int? InquiryId { get; set; }
    public Inquiry? Inquiry { get; set; }

    /// <summary>The details the parents filled in (FormDetails as JSON).</summary>
    public string? Details { get; set; }
    public DateTime? DetailsSubmittedAt { get; set; }
    /// <summary>The manager approved the details: they were put in the system.</summary>
    public DateTime? DetailsAppliedAt { get; set; }

    public string? Title { get; set; }
    /// <summary>The form filled for the child, kept exactly as it was sent.</summary>
    public string? Content { get; set; }
    public DateTime? SentAt { get; set; }
    public string? SentTo { get; set; }
    /// <summary>SHA-256 of the code in the personal link. The code itself is never kept.</summary>
    public string? TokenHash { get; set; }
    public DateTime? TokenExpiresAt { get; set; }

    /// <summary>Digital, Upload or Paper; null until signed.</summary>
    public string? SignMethod { get; set; }
    public DateTime? SignedAt { get; set; }
    public string? SignerName { get; set; }
    public string? SignerNationalId { get; set; }
    public byte[]? SignatureImage { get; set; }

    /// <summary>A copy of the operator's details and signature when the form was signed: a later change does not change it.</summary>
    public string? OperatorName { get; set; }
    public string? OperatorNationalId { get; set; }
    public byte[]? OperatorSignature { get; set; }
    public string? SignerIp { get; set; }
    public string? SignerUserAgent { get; set; }
    /// <summary>SHA-256 of the text that was signed.</summary>
    public string? ContentHash { get; set; }

    public string? FileName { get; set; }
    public string? FileContentType { get; set; }
    public byte[]? FileData { get; set; }

    public bool IsSigned => SignMethod is not null;

    /// <summary>Terms for this child only, such as a discount agreed with the family.</summary>
    public string? PersonalTerms { get; set; }

    /// <summary>When the text was filled: the values it was filled with were up to date then.</summary>
    public DateTime? ContentFilledAt { get; set; }

    /// <summary>The form was replaced by a corrected one (after the details changed), and is kept as history.</summary>
    public DateTime? ReplacedAt { get; set; }
    public int? ReplacedByFormId { get; set; }
    public RegistrationForm? ReplacedBy { get; set; }

    /// <summary>Set when loaded: this form is a corrected one, replacing a signed form.</summary>
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public bool Amended { get; set; }
}

public class Employee
{
    public int Id { get; set; }
    public int? UserId { get; set; }
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string NationalId { get; set; } = "";
    public string? Phone { get; set; }
    public string? Email { get; set; }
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
    public int SchoolYearId { get; set; }
    public SchoolYearRecord SchoolYear { get; set; } = null!;
    public int? KindergartenId { get; set; }
    public string SettingKey { get; set; } = "";
    public string SettingValue { get; set; } = "";
    public string? Description { get; set; }
}

/// <summary>Someone other than the parents who may pick the child up.</summary>
public class AuthorizedPickup
{
    public int Id { get; set; }
    public int ChildId { get; set; }
    public string Name { get; set; } = "";
    public string? Relation { get; set; }
    public string Phone { get; set; } = "";
    public byte SortOrder { get; set; }
}

/// <summary>The operator of all the kindergartens (one row): her details and signature for the contracts.</summary>
public class OperatorProfile
{
    public int Id { get; set; } = 1;
    public string? Name { get; set; }
    public string? NationalId { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    /// <summary>PNG, drawn once in the settings.</summary>
    public byte[]? SignatureImage { get; set; }
    public DateTime? SignatureUpdatedAt { get; set; }
}

/// <summary>
/// The holiday calendar of a school year: the general one (KindergartenId null), or a
/// kindergarten's own. Approving it sends it to the parents.
/// </summary>
public class Calendar
{
    public int Id { get; set; }
    public int SchoolYearId { get; set; }
    public SchoolYearRecord SchoolYear { get; set; } = null!;
    public int? KindergartenId { get; set; }
    public Kindergarten? Kindergarten { get; set; }
    public DateTime? ApprovedAt { get; set; }
    /// <summary>The hash of the events when approved: a different hash means it changed since.</summary>
    public string? ApprovedHash { get; set; }
    public DateTime? SentAt { get; set; }
    public int SentCount { get; set; }
    public List<CalendarEvent> Events { get; set; } = [];
}

/// <summary>A holiday (the kindergarten is closed), camp days, or a special day, from one date to another.</summary>
public class CalendarEvent
{
    public int Id { get; set; }
    public int CalendarId { get; set; }
    public Calendar Calendar { get; set; } = null!;
    /// <summary>Holiday, Camp or Special (CalendarEventKind).</summary>
    public string Kind { get; set; } = "Holiday";
    public string Title { get; set; } = "";
    public DateOnly FromDate { get; set; }
    public DateOnly ToDate { get; set; }
    public string? Notes { get; set; }
}

public enum CalendarEventKind { Holiday, Camp, Special }

/// <summary>
/// A member of a kindergarten's staff in a school year: an employee or the operator.
/// Whole positions count for the number of children (6 each, by law).
/// </summary>
public class KindergartenStaffMember
{
    public int Id { get; set; }
    public int SchoolYearId { get; set; }
    public SchoolYearRecord SchoolYear { get; set; } = null!;
    public int KindergartenId { get; set; }
    public int? EmployeeId { get; set; }
    public Employee? Employee { get; set; }
    public bool IsOperator { get; set; }
    /// <summary>The share of a position in this kindergarten: 1 = full, 0.5 = half. Shares add up; only whole positions count.</summary>
    public decimal Share { get; set; } = 1m;
}
