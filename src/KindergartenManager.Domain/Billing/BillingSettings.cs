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

    /// <summary>
    /// Monthly addition for staying until 16:30. Discounts do not apply to it.
    /// </summary>
    public decimal ExtendedDayPrice { get; init; }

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
        ExtendedDayPrice = 300m,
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
