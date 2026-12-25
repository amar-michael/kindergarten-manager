using KindergartenManager.Api.Contracts;
using KindergartenManager.Api.Data;
using KindergartenManager.Api.Services;
using KindergartenManager.Domain.Billing;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KindergartenManager.Api.Controllers;

/// <summary>School years: the list, and opening the next one.</summary>
[ApiController]
[Route("api/school-years")]
public class SchoolYearsController(AppDbContext db, SchoolYears years) : ControllerBase
{
    [HttpGet]
    public async Task<IReadOnlyList<SchoolYearInfo>> GetAll() =>
        (await db.SchoolYears.AsNoTracking().OrderBy(y => y.StartYear).ToListAsync()).Select(ToInfo).ToList();

    /// <summary>
    /// Opens the year after the latest one, as a copy of it: settings, late pickup
    /// tiers and opening hours. Only the next year can be opened, not years further ahead.
    /// Children continue only after renewal.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<SchoolYearInfo>> OpenNext()
    {
        var latest = await db.SchoolYears.AsNoTracking().OrderByDescending(y => y.StartYear).FirstOrDefaultAsync();
        if (latest is not null && latest.StartYear >= SchoolYear.StartYearOf(SchoolYears.Today) + 1)
        {
            return ValidationProblem(detail: $"כבר פתוחה שנה עתידית: {SchoolYears.Label(latest)}.");
        }

        return ToInfo(await years.OpenNextAsync());
    }

    /// <summary>
    /// Makes a kindergarten active or not active in a school year. A kindergarten with
    /// children registered (or waiting) for that year cannot be made not active.
    /// </summary>
    [HttpPut("{schoolYearId:int}/kindergartens/{kindergartenId:int}")]
    public async Task<IActionResult> SetKindergartenActive(int schoolYearId, int kindergartenId, SetKindergartenActiveRequest request)
    {
        var year = await db.SchoolYears.FindAsync(schoolYearId);
        var kindergarten = await db.Kindergartens.FirstOrDefaultAsync(k => k.Id == kindergartenId && k.IsActive);
        if (year is null || kindergarten is null)
        {
            return NotFound();
        }

        var row = await db.KindergartenSchoolYears.FindAsync(kindergartenId, schoolYearId);
        if (request.Active && row is null)
        {
            db.KindergartenSchoolYears.Add(new KindergartenSchoolYear { KindergartenId = kindergartenId, SchoolYearId = schoolYearId });
        }
        else if (!request.Active && row is not null)
        {
            int children = await db.ChildSchoolYears.CountAsync(r =>
                r.SchoolYearId == schoolYearId && r.Child.KindergartenId == kindergartenId && r.Status != "Cancelled");
            if (children > 0)
            {
                return ValidationProblem(detail:
                    $"ב{kindergarten.Name} יש {children} ילדים רשומים או ממתינים לשנת {year.Name}. " +
                    "אפשר להפוך את הגן ללא פעיל רק אחרי שאין בו הרשמות לשנה הזו.");
            }

            db.KindergartenSchoolYears.Remove(row);
        }

        await db.SaveChangesAsync();
        return NoContent();
    }

    internal static SchoolYearInfo ToInfo(SchoolYearRecord y) =>
        new(y.Id, y.StartYear, y.Name, SchoolYears.Label(y), y.StartYear == SchoolYear.StartYearOf(SchoolYears.Today));
}
