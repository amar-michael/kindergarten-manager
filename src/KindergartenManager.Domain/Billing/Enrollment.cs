namespace KindergartenManager.Domain.Billing;

/// <summary>When a child is enrolled, and what was paid in advance.</summary>
/// <param name="EndDate">The last day in the kindergarten, or null if still enrolled.</param>
/// <param name="ExtendedDay">The months in which the child stays until 16:30. Empty if never.</param>
public sealed record Enrollment(
    DateOnly StartDate,
    DateOnly? EndDate = null,
    decimal AdaptationHours = 0m,
    decimal Deposit = 0m,
    IReadOnlyList<ExtendedDayPeriod>? ExtendedDay = null)
{
    public IReadOnlyList<ExtendedDayPeriod> ExtendedDayPeriods => ExtendedDay ?? [];

    /// <summary>The extended-day period that covers a month, if any.</summary>
    public ExtendedDayPeriod? ExtendedDayIn(DateOnly month) =>
        ExtendedDayPeriods.FirstOrDefault(p => p.Covers(month));
}
