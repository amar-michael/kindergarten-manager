namespace KindergartenManager.Domain.Billing;

/// <summary>A fine for picking a child up late on a given day.</summary>
public sealed record LateFine(DateOnly Date, decimal Amount);

/// <summary>
/// The kindergarten's hours on one day of the week.
/// </summary>
/// <param name="LatePickupAllowed">False on a day without late pickup (for example a short Friday).</param>
public sealed record DayHours(TimeOnly OpenTime, TimeOnly CloseTime, bool LatePickupAllowed = true);

/// <summary>The result of checking one late pickup.</summary>
/// <param name="ExpectedBy">The time the child should have been picked up by.</param>
/// <param name="MinutesLate">Minutes after <see cref="ExpectedBy"/>; 0 if on time.</param>
/// <param name="Fine">The fine, or 0 if within the grace period.</param>
public sealed record LatePickupCheck(TimeOnly ExpectedBy, int MinutesLate, decimal Fine);

/// <summary>
/// When a pickup counts as late, and the fine (specification section 4.4א): for each half
/// hour late, or part of one (the length can be changed; 0 = one fine a day).
/// A child picks up by the kindergarten's closing time that day, or, with a
/// late pickup tier, by closing time plus the tier's minutes, on days that
/// allow late pickup. A pickup within the grace period is not fined.
/// </summary>
public static class LatePickupRules
{
    /// <param name="tierMinutes">The child's late pickup minutes this month, or null without a tier.</param>
    public static LatePickupCheck Check(
        DayHours day, int? tierMinutes, TimeOnly pickedUpAt, BillingSettings settings)
    {
        TimeOnly expectedBy = tierMinutes is int minutes && day.LatePickupAllowed
            ? day.CloseTime.AddMinutes(minutes)
            : day.CloseTime;

        int minutesLate = pickedUpAt > expectedBy ? (int)Math.Ceiling((pickedUpAt - expectedBy).TotalMinutes) : 0;
        decimal fine = 0m;
        if (minutesLate > settings.LateFineGraceMinutes)
        {
            // For each block of minutes, or part of one: 40 minutes with blocks of 30 = 2 fines.
            int blocks = settings.LateFineBlockMinutes > 0 ? (minutesLate + settings.LateFineBlockMinutes - 1) / settings.LateFineBlockMinutes : 1;
            fine = blocks * settings.LateFineAmount;
        }

        return new LatePickupCheck(expectedBy, minutesLate, fine);
    }
}
