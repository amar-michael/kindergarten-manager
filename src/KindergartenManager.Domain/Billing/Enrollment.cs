namespace KindergartenManager.Domain.Billing;

/// <summary>When a child is enrolled, and what was paid in advance.</summary>
/// <param name="EndDate">The last day in the kindergarten, or null if still enrolled.</param>
/// <param name="Deposit">The deposit of the school year being charged.</param>
/// <param name="ExtendedDay">The months with late pickup, and the tier of each. Empty if never.</param>
/// <param name="DepositFromMonth">
/// The month the deposit starts to be deducted from: the first month of the school year it was
/// paid for (September after a renewal). Null = the child's first month.
/// </param>
public sealed record Enrollment(
    DateOnly StartDate,
    DateOnly? EndDate = null,
    decimal AdaptationHours = 0m,
    decimal Deposit = 0m,
    IReadOnlyList<ExtendedDayPeriod>? ExtendedDay = null,
    DateOnly? DepositFromMonth = null)
{
    public IReadOnlyList<ExtendedDayPeriod> ExtendedDayPeriods => ExtendedDay ?? [];

    /// <summary>The extended-day period that covers a month, if any.</summary>
    public ExtendedDayPeriod? ExtendedDayIn(DateOnly month) =>
        ExtendedDayPeriods.FirstOrDefault(p => p.Covers(month));
}
