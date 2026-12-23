using KindergartenManager.Domain.Travel;

namespace KindergartenManager.Domain.Tests.Travel;

/// <summary>Section 5.2 of the specification. Fares are invented.</summary>
public class TravelCalculatorTests
{
    private static readonly TravelFares Fares = new(Daily: 15m, Weekly: 60m, Monthly: 220m);

    /// <summary>Work days from Sunday <paramref name="weekStart"/>, for the given number of days.</summary>
    private static IEnumerable<DateOnly> Week(DateOnly weekStart, int days) =>
        Enumerable.Range(0, days).Select(weekStart.AddDays);

    // Sundays in November 2026.
    private static readonly DateOnly Nov1 = new(2026, 11, 1);
    private static readonly DateOnly Nov8 = new(2026, 11, 8);
    private static readonly DateOnly Nov15 = new(2026, 11, 15);
    private static readonly DateOnly Nov22 = new(2026, 11, 22);

    [Fact]
    public void A_short_week_uses_daily_passes()
    {
        var result = TravelCalculator.Calculate(Week(Nov1, 3), Fares);

        Assert.Equal(45m, result.Amount);   // 3 x 15 < 60
        Assert.False(Assert.Single(result.Weeks).UsedWeeklyPass);
    }

    [Fact]
    public void A_full_week_uses_a_weekly_pass()
    {
        var result = TravelCalculator.Calculate(Week(Nov1, 5), Fares);

        Assert.Equal(60m, result.Amount);   // 5 x 15 = 75 > 60
        Assert.True(Assert.Single(result.Weeks).UsedWeeklyPass);
    }

    [Fact]
    public void The_example_from_the_specification_chooses_the_monthly_pass()
    {
        // 3 days, then three full weeks: 45 + 60 + 60 + 60 = 225 > 220.
        var days = Week(Nov1, 3).Concat(Week(Nov8, 5)).Concat(Week(Nov15, 5)).Concat(Week(Nov22, 5));

        var result = TravelCalculator.Calculate(days, Fares);

        Assert.Equal(TravelMethod.Monthly, result.Method);
        Assert.Equal(220m, result.Amount);
        Assert.Equal(225m, result.WeeksTotal);
        Assert.Equal(18, result.DaysWorked);
    }

    [Fact]
    public void Mixed_weeks_are_cheaper_than_a_monthly_pass_when_she_works_less()
    {
        // 2 days + one full week: 30 + 60 = 90 < 220.
        var days = Week(Nov1, 2).Concat(Week(Nov8, 5));

        var result = TravelCalculator.Calculate(days, Fares);

        Assert.Equal(TravelMethod.DailyAndWeekly, result.Method);
        Assert.Equal(90m, result.Amount);
    }

    [Fact]
    public void The_legal_daily_cap_limits_the_amount()
    {
        var result = TravelCalculator.Calculate(Week(Nov1, 3), Fares, dailyCap: 10m);

        Assert.Equal(30m, result.Amount);   // 3 days x cap 10, instead of 45
        Assert.True(result.WasCapped);
    }

    [Fact]
    public void A_missing_weekly_pass_is_not_treated_as_free()
    {
        var fares = new TravelFares(Daily: 15m, Weekly: 0m, Monthly: 0m);

        var result = TravelCalculator.Calculate(Week(Nov1, 5), fares);

        Assert.Equal(75m, result.Amount);
    }

    [Fact]
    public void An_employee_who_walks_gets_nothing()
    {
        var result = TravelCalculator.Calculate(Week(Nov1, 5), new TravelFares(0m, 0m, 0m));

        Assert.Equal(0m, result.Amount);
        Assert.Equal(TravelMethod.None, result.Method);
    }

    [Fact]
    public void The_same_day_reported_twice_counts_once()
    {
        var days = new[] { Nov1, Nov1, Nov1.AddDays(1) };

        Assert.Equal(30m, TravelCalculator.Calculate(days, Fares).Amount);
    }

    [Fact]
    public void A_week_runs_from_Sunday_to_Saturday()
    {
        // Thursday 5 Nov and Sunday 8 Nov are in different weeks.
        var days = new[] { new DateOnly(2026, 11, 5), Nov8 };

        Assert.Equal(2, TravelCalculator.Calculate(days, Fares).Weeks.Count);
    }
}
