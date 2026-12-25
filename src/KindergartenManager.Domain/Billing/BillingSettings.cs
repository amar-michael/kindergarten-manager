namespace KindergartenManager.Domain.Billing;

/// <summary>
/// Prices and rules that the owner can change. In the application they are
/// read from the Settings table; here they are plain values, so the rules can
/// be tested without a database.
/// </summary>
public sealed record BillingSettings
{
    /// <summary>Price of one adaptation hour, for a child who starts after <see cref="LateStartDay"/>.</summary>
    public decimal AdaptationHourRate { get; init; }

    /// <summary>A child who starts after this day of the month pays by adaptation hours.</summary>
    public int LateStartDay { get; init; }

    public decimal CampDayPrice { get; init; }

    /// <summary>The fine for picking a child up late, for each <see cref="LateFineBlockMinutes"/> (or part of them).</summary>
    public decimal LateFineAmount { get; init; }

    /// <summary>A pickup up to this many minutes late is not fined.</summary>
    public int LateFineGraceMinutes { get; init; }

    /// <summary>The fine is charged for each this many minutes late, or part of them. 0 = one fine a day, however late.</summary>
    public int LateFineBlockMinutes { get; init; }

    /// <summary>
    /// A child who leaves from the first of this month (6 = June) on pays until the end of the
    /// school year, unless the manager exempts the family. 0 = no such rule.
    /// </summary>
    public int NoRefundFromMonth { get; init; }

    /// <summary>
    /// August percentage by the month the child started (4 = April).
    /// Months that are not listed pay 100%.
    /// </summary>
    public IReadOnlyDictionary<int, decimal> AugustPercentByStartMonth { get; init; } =
        new Dictionary<int, decimal>();

    /// <summary>Reduced August amounts are rounded to the nearest multiple of this.</summary>
    public decimal AugustRounding { get; init; } = 1;

    /// <summary>The values agreed in the specification (section 4).</summary>
    public static BillingSettings Default { get; } = new()
    {
        AdaptationHourRate = 50m,
        LateStartDay = 20,
        CampDayPrice = 250m,
        LateFineAmount = 50m,
        LateFineGraceMinutes = 10,
        LateFineBlockMinutes = 30,
        NoRefundFromMonth = 6,
        AugustPercentByStartMonth = new Dictionary<int, decimal>
        {
            [4] = 80m,
            [5] = 60m,
            [6] = 40m,
            [7] = 20m,
        },
        AugustRounding = 100m,
    };
}
