using System.Globalization;
using KindergartenManager.Api.Data;
using KindergartenManager.Domain.Billing;
using Microsoft.EntityFrameworkCore;

namespace KindergartenManager.Api.Services;

/// <summary>
/// Reads the Settings table as it was on a given date. A kindergarten's own
/// value wins over the general one (KindergartenId NULL); among those, the
/// latest ValidFrom wins.
/// </summary>
public class SettingsReader(AppDbContext db)
{
    public async Task<IReadOnlyDictionary<string, string>> GetAsync(DateOnly date, int? kindergartenId)
    {
        var rows = await db.Settings
            .Where(s => s.ValidFrom <= date && (s.KindergartenId == null || s.KindergartenId == kindergartenId))
            .ToListAsync();

        return rows
            .GroupBy(s => s.SettingKey)
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(s => s.KindergartenId.HasValue)
                      .ThenByDescending(s => s.ValidFrom)
                      .First().SettingValue);
    }

    public async Task<BillingSettings> GetBillingSettingsAsync(DateOnly date, int kindergartenId)
    {
        var values = await GetAsync(date, kindergartenId);

        var augustPercents = values
            .Where(v => v.Key.StartsWith("Billing.AugustPercent.", StringComparison.Ordinal))
            .ToDictionary(v => int.Parse(v.Key[^2..], CultureInfo.InvariantCulture), v => Number(v.Value));

        return new BillingSettings
        {
            AdaptationHourRate = Number(values, "Billing.AdaptationHourRate"),
            LateStartDay = (int)Number(values, "Billing.LateStartDay"),
            CampDayPrice = Number(values, "Billing.CampDayPrice"),
            ExtendedDayPrice = Number(values, "Billing.ExtendedDayPrice"),
            AugustPercentByStartMonth = augustPercents,
            AugustRounding = Number(values, "Billing.AugustRounding"),
        };
    }

    public static decimal Number(IReadOnlyDictionary<string, string> values, string key) =>
        values.TryGetValue(key, out var value)
            ? Number(value)
            : throw new InvalidOperationException($"Setting '{key}' is missing.");

    // Invariant culture: "3900.50" is read the same way on any computer.
    private static decimal Number(string value) => decimal.Parse(value, CultureInfo.InvariantCulture);
}
