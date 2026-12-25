using KindergartenManager.Api.Data;
using KindergartenManager.Domain.Billing;
using Microsoft.EntityFrameworkCore;

namespace KindergartenManager.Api.Services;

/// <summary>Thrown when something needs a school year that was not opened yet. Answered as 400.</summary>
public class SchoolYearNotOpenException(int startYear)
    : Exception($"שנת הלימודים {SchoolYear.HebrewName(startYear)} (\u2066{startYear}–{startYear + 1}\u2069) עוד לא נפתחה. אפשר לפתוח אותה בדף ההגדרות.")
{
    public int StartYear { get; } = startYear;
}

/// <summary>Finds school years, and opens a new one by copying the previous one.</summary>
public class SchoolYears(AppDbContext db)
{
    public static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);

    /// <summary>
    /// "תשפ״ז (2026–2027)". The years are wrapped in left-to-right isolate marks
    /// (U+2066, U+2069): without them a right-to-left page shows "2027–2026".
    /// </summary>
    public static string Label(SchoolYearRecord y) => $"{y.Name} (\u2066{y.StartYear}–{y.StartYear + 1}\u2069)";

    public Task<SchoolYearRecord?> FindAsync(int startYear) =>
        db.SchoolYears.AsNoTracking().FirstOrDefaultAsync(y => y.StartYear == startYear);

    /// <summary>The school year that contains the date. Throws if it was not opened.</summary>
    public async Task<SchoolYearRecord> ForDateAsync(DateOnly date)
    {
        int startYear = SchoolYear.StartYearOf(date);
        return await FindAsync(startYear) ?? throw new SchoolYearNotOpenException(startYear);
    }

    public Task<SchoolYearRecord?> GetAsync(int id) => db.SchoolYears.AsNoTracking().FirstOrDefaultAsync(y => y.Id == id);

    /// <summary>
    /// Opens the year after the latest one. Its settings, late pickup tiers and
    /// opening hours start as a copy of the latest year, to be changed as needed.
    /// </summary>
    /// <summary>The kindergarten is active in the school year.</summary>
    public Task<bool> IsActiveAsync(int kindergartenId, int schoolYearId) =>
        db.KindergartenSchoolYears.AnyAsync(k => k.KindergartenId == kindergartenId && k.SchoolYearId == schoolYearId);

    public async Task<SchoolYearRecord> OpenNextAsync()
    {
        var latest = await db.SchoolYears.OrderByDescending(y => y.StartYear).FirstOrDefaultAsync();
        short startYear = latest is null ? (short)SchoolYear.StartYearOf(Today) : (short)(latest.StartYear + 1);
        var year = new SchoolYearRecord { StartYear = startYear, Name = SchoolYear.HebrewName(startYear) };
        db.SchoolYears.Add(year);

        if (latest is not null)
        {
            var settings = await db.Settings.AsNoTracking().Where(s => s.SchoolYearId == latest.Id).ToListAsync();
            db.Settings.AddRange(settings.Select(s => new Setting
            {
                SchoolYear = year, KindergartenId = s.KindergartenId, SettingKey = s.SettingKey,
                SettingValue = s.SettingValue, Description = s.Description,
            }));

            var tiers = await db.LatePickupOptions.AsNoTracking().Where(o => o.SchoolYearId == latest.Id && o.IsActive).ToListAsync();
            db.LatePickupOptions.AddRange(tiers.Select(o => new LatePickupOption
            {
                SchoolYear = year, KindergartenId = o.KindergartenId, Name = o.Name,
                MinutesAfterClose = o.MinutesAfterClose, MonthlyPrice = o.MonthlyPrice,
            }));

            var templates = await db.FormTemplates.AsNoTracking().Where(t => t.SchoolYearId == latest.Id).ToListAsync();
            db.FormTemplates.AddRange(templates.Select(t => new FormTemplateRecord
            {
                SchoolYear = year, KindergartenId = t.KindergartenId, Title = t.Title, Body = t.Body, UpdatedAt = DateTime.Now,
            }));

            // The same kindergartens are active in the new year; it can be changed in the settings.
            var kindergartenIds = await db.KindergartenSchoolYears.AsNoTracking()
                .Where(k => k.SchoolYearId == latest.Id).Select(k => k.KindergartenId).ToListAsync();
            db.KindergartenSchoolYears.AddRange(kindergartenIds.Select(id => new KindergartenSchoolYear
            {
                KindergartenId = id, SchoolYear = year,
            }));

            var hours = await db.KindergartenHours.AsNoTracking().Where(h => h.SchoolYearId == latest.Id).ToListAsync();
            db.KindergartenHours.AddRange(hours.Select(h => new KindergartenDayHours
            {
                SchoolYear = year, KindergartenId = h.KindergartenId, DayOfWeek = h.DayOfWeek,
                OpenTime = h.OpenTime, CloseTime = h.CloseTime, LatePickupAllowed = h.LatePickupAllowed,
            }));

            // The staff of each kindergarten, as a start for planning the new year.
            var staff = await db.KindergartenStaff.AsNoTracking().Where(s => s.SchoolYearId == latest.Id).ToListAsync();
            db.KindergartenStaff.AddRange(staff.Select(s => new KindergartenStaffMember
            {
                SchoolYear = year, KindergartenId = s.KindergartenId, EmployeeId = s.EmployeeId, IsOperator = s.IsOperator, Share = s.Share,
            }));
        }

        await db.SaveChangesAsync();   // the year and all the copies in one transaction
        return year;
    }
}
