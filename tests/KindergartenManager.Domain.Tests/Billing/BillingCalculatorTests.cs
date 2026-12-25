using KindergartenManager.Domain.Billing;

namespace KindergartenManager.Domain.Tests.Billing;

/// <summary>
/// One test per rule in section 4 of the specification.
/// The school year in the examples is 2026/27 (September 2026 to August 2027).
/// </summary>
public class BillingCalculatorTests
{
    private static readonly BillingSettings Settings = BillingSettings.Default;
    private static readonly PricingAgreement FullPrice = new(BasePrice: 3900m);

    private static decimal Total(IEnumerable<ChargeLine> lines) => lines.Sum(l => l.Amount);

    private static IReadOnlyList<ChargeLine> Charge(Enrollment enrollment, int year, int month,
        PricingAgreement? pricing = null, int campDays = 0) =>
        BillingCalculator.CalculateMonth(enrollment, pricing ?? FullPrice, Settings, new DateOnly(year, month, 1), campDays);

    // ---------- 4.1 Regular month ----------

    [Fact]
    public void Regular_month_charges_the_monthly_price()
    {
        var child = new Enrollment(new DateOnly(2026, 9, 1));

        var lines = Charge(child, 2026, 11);

        var line = Assert.Single(lines);
        Assert.Equal(ChargeLineType.Monthly, line.Type);
        Assert.Equal(3900m, line.Amount);
    }

    [Theory]
    [InlineData(DiscountType.Percent, 10, 3510)]
    [InlineData(DiscountType.Fixed, 300, 3600)]
    [InlineData(DiscountType.None, 0, 3900)]
    public void Discounts_reduce_the_monthly_price(DiscountType type, decimal value, decimal expected)
    {
        var pricing = new PricingAgreement(3900m, type, value);

        Assert.Equal(expected, pricing.MonthlyPrice);
    }

    [Fact]
    public void A_discount_never_makes_the_price_negative()
    {
        Assert.Equal(0m, new PricingAgreement(3900m, DiscountType.Fixed, 5000m).MonthlyPrice);
    }

    [Fact]
    public void Nothing_is_charged_before_the_child_starts()
    {
        var child = new Enrollment(new DateOnly(2026, 11, 3));

        Assert.Empty(Charge(child, 2026, 10));
    }

    [Fact]
    public void Nothing_is_charged_after_the_child_left()
    {
        var child = new Enrollment(new DateOnly(2026, 9, 1), EndDate: new DateOnly(2027, 1, 31));

        Assert.Empty(Charge(child, 2027, 2));
    }

    // ---------- 4.2 First payment ----------

    [Fact]
    public void A_renewal_deposit_is_deducted_from_september_of_its_year()
    {
        // The child started a year earlier; the deposit was paid on renewal for 2027.
        var child = new Enrollment(new DateOnly(2026, 9, 1), Deposit: 500m, DepositFromMonth: new DateOnly(2027, 9, 1));

        Assert.Equal(3400m, Total(Charge(child, 2027, 9)));
        Assert.Equal(3900m, Total(Charge(child, 2027, 10)));
        Assert.DoesNotContain(Charge(child, 2027, 6), l => l.Type == ChargeLineType.Deposit);
    }

    [Fact]
    public void Starting_up_to_the_20th_pays_the_month_minus_the_deposit()
    {
        var child = new Enrollment(new DateOnly(2026, 11, 20), Deposit: 500m);

        var lines = Charge(child, 2026, 11);

        Assert.Equal(3400m, Total(lines));
        Assert.Contains(lines, l => l.Type == ChargeLineType.Deposit && l.Amount == -500m);
    }

    [Fact]
    public void Starting_after_the_20th_pays_adaptation_hours_minus_the_deposit()
    {
        var child = new Enrollment(new DateOnly(2026, 10, 25), AdaptationHours: 12m, Deposit: 500m);

        var lines = Charge(child, 2026, 10);

        Assert.Contains(lines, l => l.Type == ChargeLineType.FirstPayment && l.Amount == 600m);
        Assert.Equal(100m, Total(lines));   // 12 x 50 - 500
    }

    [Fact]
    public void A_deposit_larger_than_the_first_payment_carries_over_to_the_next_month()
    {
        // 6 adaptation hours = 300, deposit 500: 200 is left for November.
        var child = new Enrollment(new DateOnly(2026, 10, 25), AdaptationHours: 6m, Deposit: 500m);

        Assert.Equal(0m, Total(Charge(child, 2026, 10)));
        Assert.Equal(3700m, Total(Charge(child, 2026, 11)));
        Assert.Equal(3900m, Total(Charge(child, 2026, 12)));
    }

    // ---------- 4.3 August ----------

    [Theory]
    [InlineData(9, 3900)]
    [InlineData(12, 3900)]
    [InlineData(3, 3900)]
    [InlineData(4, 3100)]   // 80% = 3,120
    [InlineData(5, 2300)]   // 60% = 2,340
    [InlineData(6, 1600)]   // 40% = 1,560
    [InlineData(7, 800)]    // 20% = 780
    public void August_depends_on_the_month_the_child_joined(int startMonth, decimal expected)
    {
        int startYear = startMonth >= 9 ? 2026 : 2027;
        var child = new Enrollment(new DateOnly(startYear, startMonth, 1));

        var line = Assert.Single(Charge(child, 2027, 8));

        Assert.Equal(ChargeLineType.August, line.Type);
        Assert.Equal(expected, line.Amount);
    }

    [Fact]
    public void A_child_who_joined_in_an_earlier_year_pays_full_August()
    {
        var child = new Enrollment(new DateOnly(2025, 9, 1));

        Assert.Equal(3900m, Total(Charge(child, 2027, 8)));
    }

    [Fact]
    public void Starting_after_the_20th_still_counts_as_the_month_the_child_started()
    {
        var child = new Enrollment(new DateOnly(2027, 4, 25), AdaptationHours: 4m);

        Assert.Equal(3100m, Total(Charge(child, 2027, 8)));   // April: 80%
    }

    [Fact]
    public void August_percentage_is_taken_from_the_price_after_discount()
    {
        var child = new Enrollment(new DateOnly(2027, 5, 2));
        var pricing = new PricingAgreement(3900m, DiscountType.Percent, 10m);   // 3,510

        Assert.Equal(2100m, Total(Charge(child, 2027, 8, pricing)));     // 60% = 2,106
    }

    [Fact]
    public void A_child_who_starts_in_August_pays_only_camp_days()
    {
        var child = new Enrollment(new DateOnly(2027, 8, 2));

        var line = Assert.Single(Charge(child, 2027, 8, campDays: 3));

        Assert.Equal(ChargeLineType.Camp, line.Type);
        Assert.Equal(750m, line.Amount);
    }

    [Fact]
    public void A_personal_August_agreement_overrides_the_rule()
    {
        var child = new Enrollment(new DateOnly(2026, 9, 1));
        var pricing = new PricingAgreement(3900m, AugustAmountOverride: 2000m);

        Assert.Equal(2000m, Total(Charge(child, 2027, 8, pricing)));
    }

    [Fact]
    public void A_child_who_leaves_pays_August_by_months_attended_in_the_last_month()
    {
        // September to February = 6 months: 6/11 x 3,900 = 2,127 -> 2,100.
        var child = new Enrollment(new DateOnly(2026, 9, 1), EndDate: new DateOnly(2027, 2, 15));

        var lines = Charge(child, 2027, 2);

        Assert.Contains(lines, l => l.Type == ChargeLineType.Monthly && l.Amount == 3900m);
        Assert.Contains(lines, l => l.Type == ChargeLineType.August && l.Amount == 2100m);
    }

    [Fact]
    public void A_leaver_who_joined_mid_year_counts_only_the_months_attended()
    {
        // January to March = 3 months: 3/11 x 3,900 = 1,064 -> 1,100.
        var child = new Enrollment(new DateOnly(2027, 1, 4), EndDate: new DateOnly(2027, 3, 31));

        Assert.Equal(1100m, BillingCalculator.LeaverAugustAmount(child, FullPrice, Settings));
    }

    [Fact]
    public void A_child_who_stays_until_August_is_not_charged_the_leaver_rule()
    {
        var child = new Enrollment(new DateOnly(2026, 9, 1), EndDate: new DateOnly(2027, 8, 31));

        Assert.DoesNotContain(Charge(child, 2027, 7), l => l.Type == ChargeLineType.August);
        Assert.Equal(3900m, Total(Charge(child, 2027, 8)));
    }

    // ---------- 4.4 Camp ----------

    [Fact]
    public void Camp_days_are_added_on_top_of_the_month()
    {
        var child = new Enrollment(new DateOnly(2026, 9, 1));

        var lines = Charge(child, 2027, 8, campDays: 4);

        Assert.Equal(3900m + 4 * 250m, Total(lines));
    }

    [Fact]
    public void Negative_camp_days_are_rejected()
    {
        var child = new Enrollment(new DateOnly(2026, 9, 1));

        Assert.Throws<ArgumentOutOfRangeException>(() => Charge(child, 2026, 9, campDays: -1));
    }
}
