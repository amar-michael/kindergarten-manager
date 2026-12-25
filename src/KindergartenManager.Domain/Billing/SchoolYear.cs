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

    /// <summary>The calendar year in which the school year of <paramref name="date"/> starts: 2026 for September 2026 to August 2027.</summary>
    public static int StartYearOf(DateOnly date) => StartOf(date).Year;

    /// <summary>1 September of a school year.</summary>
    public static DateOnly FirstMonth(int startYear) => new(startYear, 9, 1);

    /// <summary>1 August of a school year: its last month.</summary>
    public static DateOnly LastMonth(int startYear) => new(startYear + 1, 8, 1);

    /// <summary>
    /// The Hebrew year in letters, e.g. "תשפ״ז" for 2026 (5787). The Hebrew year starts in
    /// September or October, so it is the one that covers most of the school year.
    /// </summary>
    public static string HebrewName(int startYear) => KindergartenManager.Domain.Calendar.HebrewDates.Gematria(startYear + 3761);

    /// <summary>Number of calendar months from <paramref name="from"/> to <paramref name="to"/>, both included.</summary>
    public static int MonthsInclusive(DateOnly from, DateOnly to) =>
        (to.Year - from.Year) * 12 + to.Month - from.Month + 1;
}
