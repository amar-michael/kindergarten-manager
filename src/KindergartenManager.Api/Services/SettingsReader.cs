using System.Globalization;
using KindergartenManager.Api.Data;
using KindergartenManager.Domain.Billing;
using Microsoft.EntityFrameworkCore;

namespace KindergartenManager.Api.Services;

/// <summary>
/// Reads the Settings table for a school year. A kindergarten's own value wins
/// over the general one (KindergartenId NULL).
/// </summary>
public class SettingsReader(AppDbContext db, SchoolYears years)
{
    /// <summary>The settings of the school year that contains the date. Throws if that year was not opened.</summary>
    public async Task<IReadOnlyDictionary<string, string>> GetAsync(DateOnly date, int? kindergartenId) =>
        await GetForYearAsync((await years.ForDateAsync(date)).Id, kindergartenId);

    public async Task<IReadOnlyDictionary<string, string>> GetForYearAsync(int schoolYearId, int? kindergartenId)
    {
        var rows = await db.Settings.AsNoTracking()
            .Where(s => s.SchoolYearId == schoolYearId && (s.KindergartenId == null || s.KindergartenId == kindergartenId))
            .ToListAsync();

        return rows
            .GroupBy(s => s.SettingKey)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(s => s.KindergartenId.HasValue).First().SettingValue);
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
            LateFineAmount = Number(values, "Billing.LateFineAmount"),
            LateFineGraceMinutes = (int)Number(values, "Billing.LateFineGraceMinutes"),
            LateFineBlockMinutes = (int)Number(values, "Billing.LateFineBlockMinutes"),
            NoRefundFromMonth = (int)Number(values, "Billing.NoRefundFromMonth"),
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
