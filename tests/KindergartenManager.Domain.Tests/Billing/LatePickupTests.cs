using KindergartenManager.Domain.Billing;

namespace KindergartenManager.Domain.Tests.Billing;

/// <summary>
/// Late pickup fines (specification section 4.4א): 50 for each half hour late (or part of it), after 10 minutes of grace,
/// counted from closing time, or from the end of the child's late pickup tier.
/// </summary>
public class LatePickupTests
{
    private static readonly BillingSettings Settings = BillingSettings.Default;   // 50, 10 minutes
    private static readonly DayHours Weekday = new(new TimeOnly(7, 30), new TimeOnly(16, 0));
    private static readonly DayHours ShortFriday = new(new TimeOnly(7, 30), new TimeOnly(13, 0), LatePickupAllowed: false);

    private static LatePickupCheck Check(DayHours day, int? tier, int hour, int minute) =>
        LatePickupRules.Check(day, tier, new TimeOnly(hour, minute), Settings);

    [Fact]
    public void On_time_is_not_late()
    {
        var check = Check(Weekday, null, 16, 0);

        Assert.Equal(0, check.MinutesLate);
        Assert.Equal(0m, check.Fine);
    }

    [Fact]
    public void Within_the_grace_period_there_is_no_fine()
    {
        var check = Check(Weekday, null, 16, 10);

        Assert.Equal(10, check.MinutesLate);
        Assert.Equal(0m, check.Fine);
    }

    [Fact]
    public void After_the_grace_period_the_fine_is_charged()
    {
        Assert.Equal(50m, Check(Weekday, null, 16, 11).Fine);    // 11 minutes: one half hour
        Assert.Equal(50m, Check(Weekday, null, 16, 30).Fine);    // 30 minutes: still one
        Assert.Equal(100m, Check(Weekday, null, 16, 40).Fine);   // 40 minutes: two half hours
        Assert.Equal(150m, Check(Weekday, null, 17, 30).Fine);   // 90 minutes: three
    }

    [Fact]
    public void Blocks_of_zero_minutes_mean_one_fine_a_day()
    {
        var perDay = Settings with { LateFineBlockMinutes = 0 };

        Assert.Equal(50m, LatePickupRules.Check(Weekday, null, new TimeOnly(17, 30), perDay).Fine);
    }

    [Fact]
    public void A_child_with_a_tier_is_late_only_after_the_tier_ends()
    {
        var check = Check(Weekday, 30, 16, 35);

        Assert.Equal(new TimeOnly(16, 30), check.ExpectedBy);
        Assert.Equal(0m, check.Fine);
        Assert.Equal(50m, Check(Weekday, 30, 16, 45).Fine);
    }

    [Fact]
    public void The_tier_follows_the_closing_time_of_the_day()
    {
        var shortDay = Weekday with { CloseTime = new TimeOnly(13, 0) };

        Assert.Equal(new TimeOnly(13, 30), Check(shortDay, 30, 13, 0).ExpectedBy);
    }

    [Fact]
    public void A_day_without_late_pickup_counts_from_closing_time_even_with_a_tier()
    {
        var check = Check(ShortFriday, 30, 13, 20);

        Assert.Equal(new TimeOnly(13, 0), check.ExpectedBy);
        Assert.Equal(50m, check.Fine);
    }

    [Fact]
    public void Fines_are_added_to_the_month_and_do_not_use_up_the_deposit()
    {
        // Starts on 1 November with a 500 deposit: 3,900 - 500 + two fines of 50.
        var child = new Enrollment(new DateOnly(2026, 11, 1), Deposit: 500m);
        LateFine[] fines =
        [
            new(new DateOnly(2026, 11, 3), 50m),
            new(new DateOnly(2026, 11, 17), 50m),
            new(new DateOnly(2026, 12, 1), 50m),   // another month
            new(new DateOnly(2026, 11, 20), 0m),   // within grace: no line
        ];

        var lines = BillingCalculator.CalculateMonth(child, new PricingAgreement(3900m), Settings,
            new DateOnly(2026, 11, 1), lateFines: fines);

        var fineLines = lines.Where(l => l.Type == ChargeLineType.LateFine).ToList();
        Assert.Equal(2, fineLines.Count);
        Assert.Equal("איחור באיסוף 03/11", fineLines[0].Description);
        Assert.Equal(3900m - 500m + 100m, lines.Sum(l => l.Amount));
    }
}
