namespace KindergartenManager.Domain.Travel;

/// <summary>Public transport fares on an employee's route to one kindergarten. 0 = no such pass.</summary>
public sealed record TravelFares(decimal Daily, decimal Weekly, decimal Monthly);

public enum TravelMethod
{
    None,
    DailyAndWeekly,
    Monthly,
}

/// <summary>What was chosen for one week (Sunday to Saturday).</summary>
public sealed record TravelWeek(DateOnly WeekStart, int Days, bool UsedWeeklyPass, decimal Amount);

/// <summary>The result, with enough detail for the accountant to check it.</summary>
public sealed record TravelResult(
    decimal Amount,
    TravelMethod Method,
    int DaysWorked,
    IReadOnlyList<TravelWeek> Weeks,
    decimal WeeksTotal,
    bool WasCapped);

/// <summary>
/// Picks the cheapest way to pay for an employee's travel in one month
/// (specification, section 5.2):
/// 1. For each week, the cheaper of a weekly pass and daily passes.
/// 2. The sum of the weeks, compared with a monthly pass.
/// 3. The result is limited by the legal daily cap times the days worked.
/// </summary>
public static class TravelCalculator
{
    /// <param name="workDays">The days the employee worked at this kindergarten in the month.</param>
    /// <param name="dailyCap">The legal daily maximum. 0 = no cap.</param>
    public static TravelResult Calculate(IEnumerable<DateOnly> workDays, TravelFares fares, decimal dailyCap = 0m)
    {
        ArgumentNullException.ThrowIfNull(workDays);
        ArgumentNullException.ThrowIfNull(fares);

        List<DateOnly> days = workDays.Distinct().Order().ToList();
        if (days.Count == 0 || fares.Daily <= 0m)
        {
            return new TravelResult(0m, TravelMethod.None, days.Count, [], 0m, false);
        }

        List<TravelWeek> weeks = days
            .GroupBy(WeekStart)
            .Select(week => PriceWeek(week.Key, week.Count(), fares))
            .ToList();
        decimal weeksTotal = weeks.Sum(w => w.Amount);

        bool monthlyIsCheaper = fares.Monthly > 0m && fares.Monthly < weeksTotal;
        decimal amount = monthlyIsCheaper ? fares.Monthly : weeksTotal;
        TravelMethod method = monthlyIsCheaper ? TravelMethod.Monthly : TravelMethod.DailyAndWeekly;

        bool capped = false;
        if (dailyCap > 0m && amount > dailyCap * days.Count)
        {
            amount = dailyCap * days.Count;
            capped = true;
        }

        return new TravelResult(amount, method, days.Count, weeks, weeksTotal, capped);
    }

    private static TravelWeek PriceWeek(DateOnly weekStart, int days, TravelFares fares)
    {
        decimal byDay = fares.Daily * days;
        bool weeklyIsCheaper = fares.Weekly > 0m && fares.Weekly < byDay;
        return new TravelWeek(weekStart, days, weeklyIsCheaper, weeklyIsCheaper ? fares.Weekly : byDay);
    }

    /// <summary>The Sunday that starts the week of <paramref name="day"/>.</summary>
    private static DateOnly WeekStart(DateOnly day) => day.AddDays(-(int)day.DayOfWeek);
}
