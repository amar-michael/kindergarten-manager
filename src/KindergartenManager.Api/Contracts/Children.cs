using System.ComponentModel.DataAnnotations;
using KindergartenManager.Domain.Billing;

namespace KindergartenManager.Api.Contracts;

// What the API sends and receives. They are separate from the table classes,
// so the database can change without breaking the screens, and so fields
// that should not leave the server simply are not here.

/// <param name="ExtendedDayNow">Stays until 16:30 this month.</param>
public record ChildSummary(int Id, string FirstName, string LastName, string FamilyName,
    DateOnly StartDate, DateOnly? EndDate, bool ExtendedDayNow);

public record ParentInfo(int Id, string FirstName, string LastName, string? Phone, string? Email,
    bool IsPrimaryContact);

public record PriceInfo(decimal BasePrice, DiscountType DiscountType, decimal DiscountValue,
    decimal MonthlyPrice, DateOnly ValidFrom);

/// <param name="NationalIdMasked">Only the last 3 digits, e.g. "******123".</param>
public record ChildDetails(int Id, string FirstName, string LastName, string? NationalIdMasked,
    DateOnly? BirthDate, int KindergartenId, string KindergartenName, string? KindergartenColor, int FamilyId, string FamilyName,
    DateOnly StartDate, DateOnly? EndDate, decimal AdaptationHours, decimal Deposit, string? Notes,
    PriceInfo? CurrentPrice, IReadOnlyList<ParentInfo> Parents,
    bool ExtendedDayNow, IReadOnlyList<ExtendedDayInfo> ExtendedDays);

/// <summary>Months with the 16:30 addition. Both are the 1st of a month; ToMonth null = not stopped.</summary>
public record ExtendedDayInfo(int Id, DateOnly FromMonth, DateOnly? ToMonth);

/// <summary>Start staying until 16:30 from a month (any date in it).</summary>
public record StartExtendedDayRequest
{
    [Required] public DateOnly FromMonth { get; init; }
}

/// <summary>Stop staying until 16:30 after a month (any date in it): that month is still charged.</summary>
public record StopExtendedDayRequest
{
    [Required] public DateOnly LastMonth { get; init; }
}

public record CreateChildRequest
{
    [Required] public int FamilyId { get; init; }
    [Required] public int KindergartenId { get; init; }
    [Required, StringLength(50, MinimumLength = 1)] public string FirstName { get; init; } = "";
    [Required, StringLength(50, MinimumLength = 1)] public string LastName { get; init; } = "";
    public string? NationalId { get; init; }
    public DateOnly? BirthDate { get; init; }
    [Required] public DateOnly StartDate { get; init; }
    [Range(0, 200)] public decimal AdaptationHours { get; init; }
    [Range(0, 100000)] public decimal Deposit { get; init; }

    /// <summary>Leave empty to use the current base price from the settings.</summary>
    [Range(0, 100000)] public decimal? BasePrice { get; init; }
    public DiscountType DiscountType { get; init; } = DiscountType.None;
    [Range(0, 100000)] public decimal DiscountValue { get; init; }
    [StringLength(500)] public string? Notes { get; init; }

    /// <summary>Stays until 16:30 from the first month.</summary>
    public bool ExtendedDay { get; init; }
}

public record UpdateChildRequest
{
    [Required, StringLength(50, MinimumLength = 1)] public string FirstName { get; init; } = "";
    [Required, StringLength(50, MinimumLength = 1)] public string LastName { get; init; } = "";

    /// <summary>A new ID number, or empty to keep the stored one.</summary>
    public string? NationalId { get; init; }
    public DateOnly? BirthDate { get; init; }
    public DateOnly? EndDate { get; init; }
    [StringLength(500)] public string? Notes { get; init; }
}

public record ChargeLinePreview(ChargeLineType Type, string Description, decimal Quantity,
    decimal UnitPrice, decimal Amount);

public record ChargePreview(int ChildId, DateOnly Month, IReadOnlyList<ChargeLinePreview> Lines, decimal Total);
