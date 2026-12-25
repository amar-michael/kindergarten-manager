using System.ComponentModel.DataAnnotations;
using KindergartenManager.Domain.Registrations;

namespace KindergartenManager.Api.Contracts;

/// <summary>A child's registration for the year, as the registration page shows it.</summary>
/// <param name="DepositOverdue">Completing the registration, and the due date has passed: the place is no longer held.</param>
public record RegistrationRow(int Id, int ChildId, string FirstName, string LastName, string FamilyName,
    DateOnly StartDate, DateOnly? EndDate, RegistrationStatus Status, decimal DepositAmount,
    DateOnly? DepositDueDate, DateOnly? DepositPaidDate, bool DepositOverdue, int? WaitlistOrder, decimal MonthlyPrice,
    int? FormId, FormState FormState, DateTime? FormSentAt, DateTime? FormSignedAt, bool FormNeedsReview,
    bool FormOutdated);

/// <summary>Where the registration form stands: not sent, sent, details filled in (not signed yet), or signed.</summary>
public enum FormState { NotSent, Sent, Filled, Signed }

public record RegistrationsOverview(SchoolYearInfo Year, PlacesInfo Places, IReadOnlyList<RegistrationRow> Rows);

public record DepositPaidRequest
{
    /// <summary>Default: today.</summary>
    public DateOnly? PaidDate { get; init; }
}

public record ExtendDueDateRequest
{
    [Required] public DateOnly DueDate { get; init; }
}

public record MoveInWaitlistRequest
{
    /// <summary>True = one place earlier; false = one place later.</summary>
    public bool Up { get; init; }
}
