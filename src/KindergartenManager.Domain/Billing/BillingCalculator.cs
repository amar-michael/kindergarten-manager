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

        if (ExtendedDayLine(enrollment, settings, month, tuition) is ChargeLine extendedDay)
        {
            lines.Add(extendedDay);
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

    /// <summary>
    /// The August amount for a child who stays until the end of the year,
    /// including the 16:30 addition if the child has it in August.
    /// Each part gets the August percentage of the month it started in, and the
    /// sum is rounded once, so the parents pay one round amount.
    /// </summary>
    /// <returns>0 when the child started in August itself (camp days only).</returns>
    public static decimal AugustAmount(Enrollment enrollment, PricingAgreement pricing, BillingSettings settings, DateOnly august)
    {
        DateOnly yearStart = SchoolYear.StartOf(august);
        DateOnly startMonth = SchoolYear.FirstOfMonth(enrollment.StartDate);

        decimal extendedDay = 0m;
        bool extendedDayReduced = false;
        if (enrollment.ExtendedDayIn(august) is ExtendedDayPeriod period)
        {
            DateOnly from = Max(SchoolYear.FirstOfMonth(period.FromMonth), startMonth);
            decimal percent = AugustPercent(from, yearStart, settings);
            extendedDay = settings.ExtendedDayPrice * percent / 100m;
            extendedDayReduced = percent < 100m;
        }

        if (pricing.AugustAmountOverride is decimal agreed)
        {
            // A personal deal covers tuition only; the 16:30 addition follows the rule.
            return agreed + (extendedDayReduced ? RoundTo(extendedDay, settings.AugustRounding) : extendedDay);
        }

        decimal tuitionPercent = AugustPercent(startMonth, yearStart, settings);
        decimal total = pricing.MonthlyPrice * tuitionPercent / 100m + extendedDay;
        return tuitionPercent < 100m || extendedDayReduced ? RoundTo(total, settings.AugustRounding) : total;
    }

    /// <summary>
    /// The August amount for a child who leaves before August:
    /// months attended out of 11 (September to July), and the same for the
    /// months with the 16:30 addition. Rounded once.
    /// </summary>
    public static decimal LeaverAugustAmount(Enrollment enrollment, PricingAgreement pricing, BillingSettings settings)
    {
        if (enrollment.EndDate is not DateOnly endDate)
        {
            throw new InvalidOperationException("The child has no end date.");
        }

        DateOnly yearStart = SchoolYear.StartOf(endDate);
        DateOnly from = Max(SchoolYear.FirstOfMonth(enrollment.StartDate), yearStart);
        DateOnly lastMonth = SchoolYear.FirstOfMonth(endDate);

        int extendedMonths = 0;
        for (DateOnly m = from; m <= lastMonth; m = m.AddMonths(1))
        {
            if (enrollment.ExtendedDayIn(m) is not null)
            {
                extendedMonths++;
            }
        }

        decimal extendedDay = settings.ExtendedDayPrice * extendedMonths / SchoolYear.MonthsBeforeAugust;

        if (pricing.AugustAmountOverride is decimal agreed)
        {
            return agreed + RoundTo(extendedDay, settings.AugustRounding);
        }

        int months = SchoolYear.MonthsInclusive(from, lastMonth);
        decimal tuition = pricing.MonthlyPrice * months / SchoolYear.MonthsBeforeAugust;
        return RoundTo(tuition + extendedDay, settings.AugustRounding);
    }

    /// <summary>
    /// The percentage of August paid by something that started in <paramref name="startMonth"/>:
    /// 100 if it started in an earlier school year or between September and March,
    /// the setting for April to July, and 0 if it started in August itself.
    /// </summary>
    private static decimal AugustPercent(DateOnly startMonth, DateOnly yearStart, BillingSettings settings)
    {
        if (startMonth < yearStart)
        {
            return 100m;
        }

        if (startMonth.Month == 8)
        {
            return 0m;
        }

        return settings.AugustPercentByStartMonth.TryGetValue(startMonth.Month, out decimal percent) && percent < 100m
            ? percent
            : 100m;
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
            string description = enrollment.ExtendedDayIn(month) is null ? "אוגוסט" : "אוגוסט, כולל תוספת 16:30";
            return august == 0m ? null : new ChargeLine(ChargeLineType.August, description, 1, august);
        }

        bool isFirstMonth = month == SchoolYear.FirstOfMonth(enrollment.StartDate);
        if (isFirstMonth && enrollment.StartDate.Day > settings.LateStartDay)
        {
            return new ChargeLine(ChargeLineType.FirstPayment, "שעות הסתגלות",
                enrollment.AdaptationHours, settings.AdaptationHourRate);
        }

        return new ChargeLine(ChargeLineType.Monthly, "שכר לימוד", 1, pricing.MonthlyPrice);
    }

    /// <summary>
    /// The 16:30 addition in a regular month. Not in the adaptation month (the
    /// adaptation hours already reflect the child's hours) and not in August,
    /// where it is part of the August amount.
    /// </summary>
    private static ChargeLine? ExtendedDayLine(Enrollment enrollment, BillingSettings settings, DateOnly month, ChargeLine? tuition)
    {
        if (tuition?.Type != ChargeLineType.Monthly || enrollment.ExtendedDayIn(month) is null)
        {
            return null;
        }

        return new ChargeLine(ChargeLineType.ExtendedDay, "תוספת שהייה עד 16:30", 1, settings.ExtendedDayPrice);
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
