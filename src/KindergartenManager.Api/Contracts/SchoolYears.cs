using System.ComponentModel.DataAnnotations;
using KindergartenManager.Domain.Billing;
using KindergartenManager.Domain.Registrations;

namespace KindergartenManager.Api.Contracts;

/// <summary>Places in a kindergarten in a school year.</summary>
/// <param name="Taken">The most children holding a place on the same day during the year.</param>
public record PlacesInfo(int Capacity, int Taken, int Free);

/// <param name="Label">For the screens, e.g. "תשפ״ז (2026–2027)".</param>
/// <param name="IsCurrent">The year that contains today.</param>
public record SchoolYearInfo(int Id, int StartYear, string Name, string Label, bool IsCurrent);

/// <summary>A child's price and late pickup in a school year.</summary>
public record RenewalTerms(decimal BasePrice, DiscountType DiscountType, decimal DiscountValue, decimal MonthlyPrice,
    int? LatePickupOptionId, string? LatePickupName, decimal DepositAmount);

/// <summary>
/// A child who is enrolled at the start of the year. Previous: last year's terms (null for a
/// child who started this year). Renewed: this year's terms, null until the manager approves.
/// Suggested: what the screen offers: this year's base price, the same discount, the matching tier.
/// </summary>
/// <param name="Status">The status of this year's registration, once renewed.</param>
public record RenewalRow(int ChildId, string FirstName, string LastName, string FamilyName,
    RenewalTerms? Previous, RenewalTerms? Renewed, RenewalTerms Suggested, RegistrationStatus? Status);

public record RenewalsInfo(SchoolYearInfo Year, IReadOnlyList<LatePickupOptionInfo> Tiers, IReadOnlyList<RenewalRow> Children,
    PlacesInfo Places);

public record RenewChild
{
    [Required] public int ChildId { get; init; }
    [Range(0, 100000)] public decimal BasePrice { get; init; }
    public DiscountType DiscountType { get; init; } = DiscountType.None;
    [Range(0, 100000)] public decimal DiscountValue { get; init; }
    /// <summary>A late pickup tier of the new year, or null.</summary>
    public int? LatePickupOptionId { get; init; }

    /// <summary>The deposit for the new year, deducted from its first payment.</summary>
    [Range(0, 100000)] public decimal DepositAmount { get; init; }

    /// <summary>The deposit was already paid: registered at once.</summary>
    public bool DepositPaid { get; init; }
}

public record RenewRequest
{
    [Required] public int SchoolYearId { get; init; }
    [Required, MinLength(1)] public IReadOnlyList<RenewChild> Children { get; init; } = [];
}

public record SetKindergartenActiveRequest(bool Active);
