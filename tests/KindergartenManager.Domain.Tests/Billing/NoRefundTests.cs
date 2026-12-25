using KindergartenManager.Domain.Billing;

namespace KindergartenManager.Domain.Tests.Billing;

/// <summary>A child who leaves after 1 June pays until the end of the school year, unless exempted.</summary>
public class NoRefundTests
{
    private static readonly BillingSettings Settings = BillingSettings.Default;   // from June

    [Fact]
    public void Leaving_from_June_is_charged_until_the_end_of_August()
    {
        Assert.Equal(new DateOnly(2027, 8, 31), BillingCalculator.BilledEndDate(new DateOnly(2027, 6, 1), false, Settings));
        Assert.Equal(new DateOnly(2027, 8, 31), BillingCalculator.BilledEndDate(new DateOnly(2027, 7, 15), false, Settings));
    }

    [Fact]
    public void Leaving_before_June_is_charged_until_the_end_date()
    {
        Assert.Equal(new DateOnly(2027, 5, 31), BillingCalculator.BilledEndDate(new DateOnly(2027, 5, 31), false, Settings));
        Assert.Equal(new DateOnly(2026, 12, 15), BillingCalculator.BilledEndDate(new DateOnly(2026, 12, 15), false, Settings));
    }

    [Fact]
    public void The_manager_can_exempt_the_family()
    {
        Assert.Equal(new DateOnly(2027, 6, 20), BillingCalculator.BilledEndDate(new DateOnly(2027, 6, 20), true, Settings));
    }

    [Fact]
    public void The_rule_can_be_turned_off()
    {
        var off = Settings with { NoRefundFromMonth = 0 };

        Assert.Equal(new DateOnly(2027, 6, 20), BillingCalculator.BilledEndDate(new DateOnly(2027, 6, 20), false, off));
    }

    [Fact]
    public void A_child_charged_until_the_end_of_the_year_pays_the_full_August()
    {
        var end = BillingCalculator.BilledEndDate(new DateOnly(2027, 6, 20), false, Settings);
        var enrollment = new Enrollment(new DateOnly(2026, 9, 1), end);
        var pricing = new PricingAgreement(3900m, DiscountType.None, 0m);

        var july = BillingCalculator.CalculateMonth(enrollment, pricing, Settings, new DateOnly(2027, 7, 1));
        var august = BillingCalculator.CalculateMonth(enrollment, pricing, Settings, new DateOnly(2027, 8, 1));

        Assert.Equal(3900m, july.Sum(l => l.Amount));
        Assert.Equal(3900m, august.Sum(l => l.Amount));
    }
}
