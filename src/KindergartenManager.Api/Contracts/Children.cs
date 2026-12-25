using System.ComponentModel.DataAnnotations;
using KindergartenManager.Domain.Billing;
using KindergartenManager.Domain.Registrations;

namespace KindergartenManager.Api.Contracts;

// What the API sends and receives. They are separate from the table classes,
// so the database can change without breaking the screens, and so fields
// that should not leave the server simply are not here.

/// <param name="LatePickupNow">The child's late pickup tier this month, or null.</param>
/// <param name="NeedsRenewal">Enrolled in this school year, but the manager has not approved a price for it yet.</param>
/// <param name="Status">The registration for this school year (or for the child's first year, if later). Null = none.</param>
public record ChildSummary(int Id, string FirstName, string LastName, string FamilyName,
    DateOnly StartDate, DateOnly? EndDate, string? LatePickupNow, bool NeedsRenewal, RegistrationStatus? Status);

public record ParentInfo(int Id, string FirstName, string LastName, string? Phone, string? Email,
    bool IsPrimaryContact);

/// <summary>The child's registration for one school year: price, status and deposit.</summary>
public record PriceInfo(int SchoolYearId, string SchoolYearName, decimal BasePrice, DiscountType DiscountType,
    decimal DiscountValue, decimal MonthlyPrice, int RegistrationId, RegistrationStatus Status,
    decimal DepositAmount, DateOnly? DepositDueDate, DateOnly? DepositPaidDate);

/// <param name="NationalIdMasked">Only the last 3 digits, e.g. "******123".</param>
public record ChildDetails(int Id, string FirstName, string LastName, string? NationalIdMasked,
    DateOnly? BirthDate, int KindergartenId, string KindergartenName, string? KindergartenColor, int FamilyId, string FamilyName,
    DateOnly StartDate, DateOnly? EndDate, decimal AdaptationHours, decimal Deposit, string? Notes,
    PriceInfo? CurrentPrice, IReadOnlyList<ParentInfo> Parents,
    bool ExtendedDayNow, IReadOnlyList<ExtendedDayInfo> ExtendedDays, IReadOnlyList<LatePickupInfo> LatePickups,
    IReadOnlyList<PriceInfo> Prices, NoRefundInfo? NoRefund);

/// <summary>
/// The child leaves from 1 June on (the month is a setting): by the contract the family pays
/// until the end of the school year, unless the manager exempted it.
/// </summary>
/// <param name="BilledUntil">The last day charged: the end of the year, or the end date if exempt.</param>
public record NoRefundInfo(DateOnly FromDate, bool Exempt, DateOnly BilledUntil);

/// <summary>Months with late pickup, in one tier. Both are the 1st of a month, in the same school year.</summary>
public record ExtendedDayInfo(int Id, DateOnly FromMonth, DateOnly ToMonth, LatePickupOptionInfo Option);

/// <summary>Start late pickup in a tier from a month (any date in it).</summary>
public record StartExtendedDayRequest
{
    [Required] public DateOnly FromMonth { get; init; }
    [Required] public int LatePickupOptionId { get; init; }
}

/// <summary>Stop late pickup after a month (any date in it): that month is still charged.</summary>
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

    /// <summary>Leave empty to use the base price of the start date's school year.</summary>
    [Range(0, 100000)] public decimal? BasePrice { get; init; }
    public DiscountType DiscountType { get; init; } = DiscountType.None;
    [Range(0, 100000)] public decimal DiscountValue { get; init; }
    [StringLength(500)] public string? Notes { get; init; }

    /// <summary>A late pickup tier from the first month, or null.</summary>
    public int? LatePickupOptionId { get; init; }

    /// <summary>The deposit was already paid: the child is registered at once (if there is a place).</summary>
    public bool DepositPaid { get; init; }
    public DateOnly? DepositPaidDate { get; init; }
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

    /// <summary>Exempt the family from paying until the end of the year (leaving in June or later). Null = no change.</summary>
    public bool? NoRefundExempt { get; init; }
}

public record ChargeLinePreview(ChargeLineType Type, string Description, decimal Quantity,
    decimal UnitPrice, decimal Amount);

/// <param name="Notice">Why there are no lines, when it is not obvious, e.g. a renewal that was not approved.</param>
public record ChargePreview(int ChildId, DateOnly Month, IReadOnlyList<ChargeLinePreview> Lines, decimal Total,
    string? Notice = null);
