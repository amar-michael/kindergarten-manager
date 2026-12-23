namespace KindergartenManager.Domain.Billing;

/// <summary>
/// Calculates the charge lines of one child for one month, following
/// section 4 of the specification. It has no database access and no state:
/// the same input always gives the same lines, which is what makes it testable.
/// </summary>
public static class BillingCalculator
{
    public static IReadOnlyList<ChargeLine> CalculateMonth(
        Enrollment enrollment,
        PricingAgreement pricing,
        BillingSettings settings,
        DateOnly month,
        int campDays = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(campDays);
        month = SchoolYear.FirstOfMonth(month);

        if (!IsEnrolledIn(enrollment, month))
        {
            return [];
        }

        var lines = new List<ChargeLine>();
        ChargeLine? tuition = TuitionLine(enrollment, pricing, settings, month);
        if (tuition is not null)
        {
            lines.Add(tuition);
        }

        ChargeLine? leaverAugust = LeaverAugustLine(enrollment, pricing, settings, month);
        if (leaverAugust is not null)
        {
            lines.Add(leaverAugust);
        }

        ChargeLine? deposit = DepositLine(enrollment, pricing, settings, month, lines.Sum(l => l.Amount));
        if (deposit is not null)
        {
            lines.Add(deposit);
        }

        if (campDays > 0)
        {
            lines.Add(new ChargeLine(ChargeLineType.Camp, "קייטנה", campDays, settings.CampDayPrice));
        }

        return lines;
    }

    /// <summary>The August amount for a child who stays until the end of the year.</summary>
    /// <returns>0 when the child started in August itself (camp days only).</returns>
    public static decimal AugustAmount(Enrollment enrollment, PricingAgreement pricing, BillingSettings settings, DateOnly august)
    {
        if (pricing.AugustAmountOverride is decimal agreed)
        {
            return agreed;
        }

        DateOnly startMonth = SchoolYear.FirstOfMonth(enrollment.StartDate);
        DateOnly yearStart = SchoolYear.StartOf(august);

        if (startMonth < yearStart)
        {
            return pricing.MonthlyPrice;                    // joined in an earlier school year
        }

        if (startMonth.Month == 8)
        {
            return 0m;                                      // joined in August: camp only
        }

        if (!settings.AugustPercentByStartMonth.TryGetValue(startMonth.Month, out decimal percent) || percent >= 100m)
        {
            return pricing.MonthlyPrice;                    // September to March: full price
        }

        return RoundTo(pricing.MonthlyPrice * percent / 100m, settings.AugustRounding);
    }

    /// <summary>
    /// The August amount for a child who leaves before August:
    /// months attended out of 11 (September to July).
    /// </summary>
    public static decimal LeaverAugustAmount(Enrollment enrollment, PricingAgreement pricing, BillingSettings settings)
    {
        if (enrollment.EndDate is not DateOnly endDate)
        {
            throw new InvalidOperationException("The child has no end date.");
        }

        if (pricing.AugustAmountOverride is decimal agreed)
        {
            return agreed;
        }

        DateOnly yearStart = SchoolYear.StartOf(endDate);
        DateOnly from = Max(SchoolYear.FirstOfMonth(enrollment.StartDate), yearStart);
        int months = SchoolYear.MonthsInclusive(from, SchoolYear.FirstOfMonth(endDate));
        return RoundTo(pricing.MonthlyPrice * months / SchoolYear.MonthsBeforeAugust, settings.AugustRounding);
    }

    private static bool IsEnrolledIn(Enrollment enrollment, DateOnly month)
    {
        DateOnly startMonth = SchoolYear.FirstOfMonth(enrollment.StartDate);
        if (month < startMonth)
        {
            return false;
        }

        // The month in which the child leaves is still charged in full.
        return enrollment.EndDate is not DateOnly end || month <= SchoolYear.FirstOfMonth(end);
    }

    private static ChargeLine? TuitionLine(Enrollment enrollment, PricingAgreement pricing, BillingSettings settings, DateOnly month)
    {
        if (month.Month == 8)
        {
            decimal august = AugustAmount(enrollment, pricing, settings, month);
            return august == 0m ? null : new ChargeLine(ChargeLineType.August, "אוגוסט", 1, august);
        }

        bool isFirstMonth = month == SchoolYear.FirstOfMonth(enrollment.StartDate);
        if (isFirstMonth && enrollment.StartDate.Day > settings.LateStartDay)
        {
            return new ChargeLine(ChargeLineType.FirstPayment, "שעות הסתגלות",
                enrollment.AdaptationHours, settings.AdaptationHourRate);
        }

        return new ChargeLine(ChargeLineType.Monthly, "שכר לימוד", 1, pricing.MonthlyPrice);
    }

    private static ChargeLine? LeaverAugustLine(Enrollment enrollment, PricingAgreement pricing, BillingSettings settings, DateOnly month)
    {
        if (enrollment.EndDate is not DateOnly end
            || month != SchoolYear.FirstOfMonth(end)
            || end >= SchoolYear.AugustOf(end))
        {
            return null;
        }

        decimal amount = LeaverAugustAmount(enrollment, pricing, settings);
        return amount == 0m ? null : new ChargeLine(ChargeLineType.August, "אוגוסט, יחסי לחודשי ההשתתפות", 1, amount);
    }

    /// <summary>
    /// The deposit is deducted from the first month. If it is larger than the
    /// first month, the rest is deducted from the next months until it is used up.
    /// Only tuition consumes the deposit, not camp days.
    /// </summary>
    private static ChargeLine? DepositLine(
        Enrollment enrollment, PricingAgreement pricing, BillingSettings settings, DateOnly month, decimal amountThisMonth)
    {
        if (enrollment.Deposit <= 0m)
        {
            return null;
        }

        decimal usedBefore = 0m;
        for (DateOnly m = SchoolYear.FirstOfMonth(enrollment.StartDate); m < month; m = m.AddMonths(1))
        {
            decimal earlier = CalculateMonth(enrollment with { Deposit = 0m }, pricing, settings, m).Sum(l => l.Amount);
            usedBefore += Math.Min(earlier, enrollment.Deposit - usedBefore);
            if (usedBefore >= enrollment.Deposit)
            {
                return null;
            }
        }

        decimal credit = Math.Min(enrollment.Deposit - usedBefore, amountThisMonth);
        return credit <= 0m ? null : new ChargeLine(ChargeLineType.Deposit, "קיזוז מקדמה", 1, -credit);
    }

    private static decimal RoundTo(decimal value, decimal step) =>
        step <= 0m ? value : Math.Round(value / step, MidpointRounding.AwayFromZero) * step;

    private static DateOnly Max(DateOnly a, DateOnly b) => a > b ? a : b;
}
