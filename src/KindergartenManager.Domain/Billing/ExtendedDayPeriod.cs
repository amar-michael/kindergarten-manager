namespace KindergartenManager.Domain.Billing;

/// <summary>
/// Months in which a child has late pickup (staying after the kindergarten
/// closes) for a fixed monthly price. Each kindergarten defines its own late
/// pickup tiers, for example 30 minutes for 300 and an hour for 500; the period
/// carries the tier's name and price.
/// Both ends are whole months: <paramref name="FromMonth"/> and <paramref name="ToMonth"/> are included.
/// </summary>
/// <param name="ToMonth">The last month, or null if it has not been stopped.</param>
/// <param name="MonthlyPrice">The tier's monthly price. Discounts do not apply to it.</param>
/// <param name="Name">The tier's name, shown on the charge line.</param>
public sealed record ExtendedDayPeriod(DateOnly FromMonth, DateOnly? ToMonth, decimal MonthlyPrice, string Name = "יציאה מאוחרת")
{
    public bool Covers(DateOnly month)
    {
        month = SchoolYear.FirstOfMonth(month);
        return SchoolYear.FirstOfMonth(FromMonth) <= month
               && (ToMonth is not DateOnly to || month <= SchoolYear.FirstOfMonth(to));
    }
}
