namespace KindergartenManager.Domain.Billing;

/// <summary>
/// Months in which a child stays until 16:30 for a fixed monthly addition.
/// Both ends are whole months: <paramref name="FromMonth"/> and <paramref name="ToMonth"/> are included.
/// </summary>
/// <param name="ToMonth">The last month, or null if it has not been stopped.</param>
public sealed record ExtendedDayPeriod(DateOnly FromMonth, DateOnly? ToMonth = null)
{
    public bool Covers(DateOnly month)
    {
        month = SchoolYear.FirstOfMonth(month);
        return SchoolYear.FirstOfMonth(FromMonth) <= month
               && (ToMonth is not DateOnly to || month <= SchoolYear.FirstOfMonth(to));
    }
}
