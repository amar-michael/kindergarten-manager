using KindergartenManager.Domain.Billing;

namespace KindergartenManager.Domain.Tests.Billing;

/// <summary>
/// Late pickup (specification section 4.4א): the tier's monthly price (300 here), no discount,
/// not in the adaptation month, and in August like tuition, rounded together.
/// </summary>
public class ExtendedDayTests
{
    private static readonly BillingSettings Settings = BillingSettings.Default;
    private static readonly PricingAgreement FullPrice = new(BasePrice: 3900m);
    private static readonly DateOnly September = new(2026, 9, 1);

    private static IReadOnlyList<ExtendedDayPeriod> From(int year, int month, int? toYear = null, int? toMonth = null) =>
        [new ExtendedDayPeriod(new DateOnly(year, month, 1), toYear is int y ? new DateOnly(y, toMonth!.Value, 1) : null, 300m, "חצי שעה")];

    private static IReadOnlyList<ChargeLine> Charge(Enrollment child, int year, int month, PricingAgreement? pricing = null) =>
        BillingCalculator.CalculateMonth(child, pricing ?? FullPrice, Settings, new DateOnly(year, month, 1));

    private static decimal Total(IEnumerable<ChargeLine> lines) => lines.Sum(l => l.Amount);

    [Fact]
    public void A_regular_month_adds_300()
    {
        var child = new Enrollment(September, ExtendedDay: From(2026, 9));

        var lines = Charge(child, 2026, 11);

        Assert.Equal(2, lines.Count);
        var extra = Assert.Single(lines, l => l.Type == ChargeLineType.ExtendedDay);
        Assert.Equal(300m, extra.Amount);
        Assert.Equal(4200m, Total(lines));
    }

    [Fact]
    public void The_discount_does_not_apply_to_the_addition()
    {
        var child = new Enrollment(September, ExtendedDay: From(2026, 9));
        var sibling = new PricingAgreement(3900m, DiscountType.Percent, 10m);   // 3,510

        Assert.Equal(3810m, Total(Charge(child, 2026, 11, sibling)));
    }

    [Fact]
    public void A_child_without_the_addition_pays_only_tuition()
    {
        var child = new Enrollment(September);

        Assert.DoesNotContain(Charge(child, 2026, 11), l => l.Type == ChargeLineType.ExtendedDay);
    }

    [Fact]
    public void The_adaptation_month_has_no_addition()
    {
        // Starts on 25 October: October is paid by adaptation hours only.
        var child = new Enrollment(new DateOnly(2026, 10, 25), AdaptationHours: 6m, ExtendedDay: From(2026, 10));

        var october = Charge(child, 2026, 10);

        Assert.DoesNotContain(october, l => l.Type == ChargeLineType.ExtendedDay);
        Assert.Equal(300m, Total(october));                // 6 hours x 50
        Assert.Equal(4200m, Total(Charge(child, 2026, 11)));
    }

    [Fact]
    public void The_addition_can_start_in_the_middle_of_the_year()
    {
        var child = new Enrollment(September, ExtendedDay: From(2027, 1));

        Assert.Equal(3900m, Total(Charge(child, 2026, 12)));
        Assert.Equal(4200m, Total(Charge(child, 2027, 1)));
    }

    [Fact]
    public void The_addition_can_stop_after_a_given_month()
    {
        var child = new Enrollment(September, ExtendedDay: From(2026, 9, 2027, 2));

        Assert.Equal(4200m, Total(Charge(child, 2027, 2)));
        Assert.Equal(3900m, Total(Charge(child, 2027, 3)));
    }

    [Fact]
    public void August_adds_the_full_300_when_it_started_by_March()
    {
        var child = new Enrollment(September, ExtendedDay: From(2026, 9));

        var line = Assert.Single(Charge(child, 2027, 8));

        Assert.Equal(ChargeLineType.August, line.Type);
        Assert.Equal(4200m, line.Amount);
        Assert.Contains("יציאה מאוחרת", line.Description);
    }

    [Fact]
    public void August_with_a_discount_and_the_full_addition_is_not_rounded()
    {
        var child = new Enrollment(September, ExtendedDay: From(2026, 9));
        var sibling = new PricingAgreement(3900m, DiscountType.Percent, 10m);

        Assert.Equal(3810m, Total(Charge(child, 2027, 8, sibling)));
    }

    [Fact]
    public void August_reduces_an_addition_that_started_in_April_and_rounds_the_total()
    {
        // 3,900 + 300 x 80% = 4,140, rounded to 4,100.
        var child = new Enrollment(September, ExtendedDay: From(2027, 4));

        Assert.Equal(4100m, Total(Charge(child, 2027, 8)));
    }

    [Fact]
    public void August_for_a_child_who_started_in_May_with_the_addition()
    {
        // (3,900 + 300) x 60% = 2,520, rounded to 2,500.
        var child = new Enrollment(new DateOnly(2027, 5, 2), ExtendedDay: From(2027, 5));

        Assert.Equal(2500m, Total(Charge(child, 2027, 8)));
    }

    [Fact]
    public void August_has_no_addition_if_it_stopped_before_August()
    {
        var child = new Enrollment(September, ExtendedDay: From(2026, 9, 2027, 3));

        var line = Assert.Single(Charge(child, 2027, 8));

        Assert.Equal(3900m, line.Amount);
        Assert.Equal("אוגוסט", line.Description);
    }

    [Fact]
    public void A_leaver_pays_the_addition_in_proportion_to_its_months()
    {
        // Leaves on 31 January after 5 months, all with the addition:
        // (3,900 + 300) x 5 / 11 = 1,909.09, rounded to 1,900.
        var child = new Enrollment(September, EndDate: new DateOnly(2027, 1, 31), ExtendedDay: From(2026, 9));

        var january = Charge(child, 2027, 1);

        Assert.Equal(1900m, Assert.Single(january, l => l.Type == ChargeLineType.August).Amount);
        Assert.Equal(3900m + 300m + 1900m, Total(january));
    }

    [Fact]
    public void A_leaver_counts_only_the_months_with_the_addition()
    {
        // 5 months of tuition and 2 with the addition (December and January):
        // 3,900 x 5 / 11 + 300 x 2 / 11 = 1,772.73 + 54.55 = 1,827.27, rounded to 1,800.
        var child = new Enrollment(September, EndDate: new DateOnly(2027, 1, 31), ExtendedDay: From(2026, 12));

        Assert.Equal(1800m, BillingCalculator.LeaverAugustAmount(child, FullPrice, Settings));
    }

    [Fact]
    public void The_deposit_is_also_deducted_from_the_addition()
    {
        // Starts on 1 November: 3,900 + 300 = 4,200, minus the 500 deposit.
        var child = new Enrollment(new DateOnly(2026, 11, 1), Deposit: 500m, ExtendedDay: From(2026, 11));

        Assert.Equal(3700m, Total(Charge(child, 2026, 11)));
    }

    [Fact]
    public void The_line_shows_the_tier_name_and_price()
    {
        var child = new Enrollment(September,
            ExtendedDay: [new ExtendedDayPeriod(September, null, 500m, "שעה")]);

        var line = Assert.Single(Charge(child, 2026, 11), l => l.Type == ChargeLineType.ExtendedDay);

        Assert.Equal(500m, line.Amount);
        Assert.Equal("יציאה מאוחרת: שעה", line.Description);
    }

    [Fact]
    public void A_leaver_who_changed_tiers_pays_each_month_at_its_price()
    {
        // September to November at 300, December and January at 500:
        // 3,900 x 5 / 11 + (300 x 3 + 500 x 2) / 11 = 1,772.73 + 172.73 = 1,945.45, rounded to 1,900.
        var child = new Enrollment(September, EndDate: new DateOnly(2027, 1, 31), ExtendedDay:
        [
            new ExtendedDayPeriod(September, new DateOnly(2026, 11, 1), 300m),
            new ExtendedDayPeriod(new DateOnly(2026, 12, 1), null, 500m),
        ]);

        Assert.Equal(1900m, BillingCalculator.LeaverAugustAmount(child, FullPrice, Settings));
    }
}
