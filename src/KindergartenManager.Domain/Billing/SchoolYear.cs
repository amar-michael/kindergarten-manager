namespace KindergartenManager.Domain.Billing;

/// <summary>Date helpers for a school year that runs from September to August.</summary>
public static class SchoolYear
{
    /// <summary>Months from September to July, the months a leaving child is measured against.</summary>
    public const int MonthsBeforeAugust = 11;

    public static DateOnly FirstOfMonth(DateOnly date) => new(date.Year, date.Month, 1);

    /// <summary>1 September of the school year that contains <paramref name="date"/>.</summary>
    public static DateOnly StartOf(DateOnly date) =>
        new(date.Month >= 9 ? date.Year : date.Year - 1, 9, 1);

    /// <summary>1 August of the school year that contains <paramref name="date"/>.</summary>
    public static DateOnly AugustOf(DateOnly date) => StartOf(date).AddMonths(11);

    /// <summary>Number of calendar months from <paramref name="from"/> to <paramref name="to"/>, both included.</summary>
    public static int MonthsInclusive(DateOnly from, DateOnly to) =>
        (to.Year - from.Year) * 12 + to.Month - from.Month + 1;
}
