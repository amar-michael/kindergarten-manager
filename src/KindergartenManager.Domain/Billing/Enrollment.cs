namespace KindergartenManager.Domain.Billing;

/// <summary>When a child is enrolled, and what was paid in advance.</summary>
/// <param name="EndDate">The last day in the kindergarten, or null if still enrolled.</param>
public sealed record Enrollment(
    DateOnly StartDate,
    DateOnly? EndDate = null,
    decimal AdaptationHours = 0m,
    decimal Deposit = 0m);
