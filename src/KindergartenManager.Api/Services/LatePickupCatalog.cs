using KindergartenManager.Api.Data;
using KindergartenManager.Domain.Billing;
using Microsoft.EntityFrameworkCore;

namespace KindergartenManager.Api.Services;

/// <summary>
/// A kindergarten's late pickup tiers and opening hours, in a school year.
/// A kindergarten that has not defined tiers of its own uses the default tiers of that year.
/// </summary>
public class LatePickupCatalog(AppDbContext db)
{
    /// <summary>The tiers parents can choose in this kindergarten in the year, and whether they are the defaults.</summary>
    public async Task<(IReadOnlyList<LatePickupOption> Options, bool UsesDefault)> OptionsForAsync(int kindergartenId, int schoolYearId)
    {
        var tiers = await db.LatePickupOptions.AsNoTracking()
            .Where(o => o.SchoolYearId == schoolYearId && o.IsActive && (o.KindergartenId == kindergartenId || o.KindergartenId == null))
            .OrderBy(o => o.MinutesAfterClose).ToListAsync();

        var own = tiers.Where(o => o.KindergartenId == kindergartenId).ToList();
        return own.Count > 0 ? (own, false) : (tiers.Where(o => o.KindergartenId == null).ToList(), true);
    }

    public async Task<IReadOnlyList<KindergartenDayHours>> HoursAsync(int kindergartenId, int schoolYearId) =>
        await db.KindergartenHours.AsNoTracking()
            .Where(h => h.KindergartenId == kindergartenId && h.SchoolYearId == schoolYearId)
            .OrderBy(h => h.DayOfWeek).ToListAsync();

    /// <summary>The usual closing time of the kindergarten in each school year, by year id.</summary>
    public async Task<IReadOnlyDictionary<int, TimeOnly?>> UsualCloseTimesAsync(int kindergartenId) =>
        (await db.KindergartenHours.AsNoTracking().Where(h => h.KindergartenId == kindergartenId).ToListAsync())
            .GroupBy(h => h.SchoolYearId)
            .ToDictionary(g => g.Key, g => UsualCloseTime(g));

    /// <summary>
    /// The usual closing time on days with late pickup, to show "until 16:30" next to a tier.
    /// Null if the kindergarten has no such days.
    /// </summary>
    public static TimeOnly? UsualCloseTime(IEnumerable<KindergartenDayHours> hours) =>
        hours.Where(h => h.LatePickupAllowed)
            .GroupBy(h => h.CloseTime)
            .OrderByDescending(g => g.Count()).ThenByDescending(g => g.Key)
            .Select(g => (TimeOnly?)g.Key)
            .FirstOrDefault();

    public static DayHours ToDomain(KindergartenDayHours h) => new(h.OpenTime, h.CloseTime, h.LatePickupAllowed);
}
