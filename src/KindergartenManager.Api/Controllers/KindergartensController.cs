using KindergartenManager.Api.Contracts;
using KindergartenManager.Api.Data;
using KindergartenManager.Api.Services;
using KindergartenManager.Domain.Billing;
using KindergartenManager.Domain.Registrations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KindergartenManager.Api.Controllers;

[ApiController]
[Route("api/kindergartens")]
public class KindergartensController(AppDbContext db, LatePickupCatalog catalog, SchoolYears years) : ControllerBase
{
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);

    /// <summary>
    /// All kindergartens, with the number of children registered today and the school
    /// years in which each one is active. The pages choose the ones of the year they show.
    /// </summary>
    [HttpGet]
    public async Task<IReadOnlyList<KindergartenSummary>> GetAll()
    {
        DateOnly today = Today;
        short thisYear = (short)SchoolYear.StartYearOf(today);
        return await db.Kindergartens
            .Where(k => k.IsActive)
            .OrderBy(k => k.Name)
            .Select(k => new KindergartenSummary(k.Id, k.Name, k.Address,
                k.Children.Count(c => c.StartDate <= today && (c.EndDate == null || c.EndDate >= today)
                    && c.Registrations.Any(r => r.SchoolYear.StartYear == thisYear && r.Status == "Registered")),
                k.ThemeColor,
                k.SchoolYears.Select(y => y.SchoolYearId).ToList()))
            .ToListAsync();
    }

    /// <summary>
    /// Sets the color that marks the kindergarten in the screens.
    /// Later (stage 5) only the general manager and this kindergarten's manager may call it.
    /// </summary>
    [HttpPut("{kindergartenId:int}/theme-color")]
    public async Task<IActionResult> UpdateThemeColor(int kindergartenId, UpdateThemeColorRequest request)
    {
        Kindergarten? kindergarten = await db.Kindergartens.FindAsync(kindergartenId);
        if (kindergarten is null)
        {
            return NotFound();
        }

        kindergarten.ThemeColor = request.ThemeColor?.ToUpperInvariant();
        await db.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>The kindergarten's details for the registration contract: address and operator.</summary>
    [HttpGet("{kindergartenId:int}/contract-details")]
    public async Task<ActionResult<KindergartenContractDetails>> GetContractDetails(int kindergartenId)
    {
        var k = await db.Kindergartens.FirstOrDefaultAsync(k => k.Id == kindergartenId);
        return k is null ? NotFound() : new KindergartenContractDetails
        {
            Address = k.Address, OperatorName = k.OperatorName, OperatorNationalId = k.OperatorNationalId,
        };
    }

    [HttpPut("{kindergartenId:int}/contract-details")]
    public async Task<ActionResult<KindergartenContractDetails>> UpdateContractDetails(int kindergartenId, KindergartenContractDetails request)
    {
        Kindergarten? k = await db.Kindergartens.FindAsync(kindergartenId);
        if (k is null)
        {
            return NotFound();
        }

        string? id = string.IsNullOrWhiteSpace(request.OperatorNationalId) ? null : request.OperatorNationalId.Trim();
        if (id is not null && !KindergartenManager.Domain.People.NationalId.IsValid(id))
        {
            ModelState.AddModelError(nameof(request.OperatorNationalId), "מספר הזהות לא תקין.");
            return ValidationProblem(ModelState);
        }

        static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
        k.Address = Clean(request.Address);
        k.OperatorName = Clean(request.OperatorName);
        k.OperatorNationalId = id is null ? null : KindergartenManager.Domain.People.NationalId.Normalize(id);
        await db.SaveChangesAsync();
        return await GetContractDetails(kindergartenId);
    }

    /// <summary>The kindergarten's hours in a school year, for each day of the week, Sunday to Saturday.</summary>
    [HttpGet("{kindergartenId:int}/hours")]
    public async Task<ActionResult<IReadOnlyList<DayHoursInfo>>> GetHours(int kindergartenId, int schoolYearId)
    {
        if (!await db.Kindergartens.AnyAsync(k => k.Id == kindergartenId) || await years.GetAsync(schoolYearId) is null)
        {
            return NotFound();
        }

        var hours = await catalog.HoursAsync(kindergartenId, schoolYearId);
        return Enumerable.Range(0, 7).Select(day => hours.FirstOrDefault(h => h.DayOfWeek == day) is { } h
            ? new DayHoursInfo { DayOfWeek = day, IsOpen = true, OpenTime = h.OpenTime, CloseTime = h.CloseTime, LatePickupAllowed = h.LatePickupAllowed }
            : new DayHoursInfo { DayOfWeek = day, IsOpen = false, LatePickupAllowed = false })
            .ToList();
    }

    /// <summary>Replaces the kindergarten's weekly hours in a school year.</summary>
    [HttpPut("{kindergartenId:int}/hours")]
    public async Task<IActionResult> SaveHours(int kindergartenId, int schoolYearId, IReadOnlyList<DayHoursInfo> days)
    {
        if (!await db.Kindergartens.AnyAsync(k => k.Id == kindergartenId) || await years.GetAsync(schoolYearId) is null)
        {
            return NotFound();
        }

        foreach (var day in days.Where(d => d.IsOpen))
        {
            if (day.OpenTime is not TimeOnly open || day.CloseTime is not TimeOnly close || close <= open)
            {
                ModelState.AddModelError($"day{day.DayOfWeek}", "שעת הסיום צריכה להיות אחרי שעת הפתיחה.");
            }
        }

        if (days.Select(d => d.DayOfWeek).Distinct().Count() != days.Count)
        {
            ModelState.AddModelError("", "יום מופיע יותר מפעם אחת.");
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        db.KindergartenHours.RemoveRange(db.KindergartenHours.Where(h => h.KindergartenId == kindergartenId && h.SchoolYearId == schoolYearId));
        db.KindergartenHours.AddRange(days.Where(d => d.IsOpen).Select(d => new KindergartenDayHours
        {
            SchoolYearId = schoolYearId,
            KindergartenId = kindergartenId,
            DayOfWeek = (byte)d.DayOfWeek,
            OpenTime = d.OpenTime!.Value,
            CloseTime = d.CloseTime!.Value,
            LatePickupAllowed = d.LatePickupAllowed,
        }));
        await db.SaveChangesAsync();   // removed and added in one transaction
        return NoContent();
    }

    /// <summary>
    /// The late pickup tiers parents can choose in this kindergarten, with "until" times,
    /// in the school year that contains the date (default: today).
    /// </summary>
    [HttpGet("{kindergartenId:int}/late-pickup-options")]
    public async Task<ActionResult<KindergartenLatePickupOptions>> GetLatePickupOptions(int kindergartenId, DateOnly? date)
    {
        if (!await db.Kindergartens.AnyAsync(k => k.Id == kindergartenId))
        {
            return NotFound();
        }

        var year = await years.ForDateAsync(date ?? Today);
        var (options, usesDefault) = await catalog.OptionsForAsync(kindergartenId, year.Id);
        TimeOnly? closeTime = LatePickupCatalog.UsualCloseTime(await catalog.HoursAsync(kindergartenId, year.Id));
        return new KindergartenLatePickupOptions(usesDefault, options.Select(o => ChildrenController.ToInfo(o, closeTime)).ToList());
    }

    /// <summary>
    /// The children of one kindergarten who have (or had) a place: registered, or waiting for
    /// the deposit. By default only those still enrolled. Children on the waiting list are on
    /// the registration page.
    /// </summary>
    [HttpGet("{kindergartenId:int}/children")]
    public async Task<ActionResult<IReadOnlyList<ChildSummary>>> GetChildren(int kindergartenId, bool includeLeft = false)
    {
        if (!await db.Kindergartens.AnyAsync(k => k.Id == kindergartenId))
        {
            return NotFound();
        }

        DateOnly today = Today;
        DateOnly thisMonth = new(today.Year, today.Month, 1);
        short thisYear = (short)SchoolYear.StartYearOf(today);
        var children = await db.Children.AsNoTracking()
            .Where(c => c.KindergartenId == kindergartenId && (includeLeft || c.EndDate == null || c.EndDate >= today)
                        && c.Registrations.Any(r => r.Status == "Registered" || r.Status == "Pending"))
            .OrderBy(c => c.FirstName).ThenBy(c => c.LastName)
            .Select(c => new
            {
                c.Id, c.FirstName, c.LastName, c.Family.FamilyName, c.StartDate, c.EndDate,
                LatePickupNow = c.ExtendedDays
                    .Where(e => e.FromMonth <= thisMonth && e.ToMonth >= thisMonth)
                    .Select(e => e.LatePickupOption.Name)
                    .FirstOrDefault(),
                Registrations = c.Registrations.Select(r => new { r.SchoolYear.StartYear, r.Status }).ToList(),
            })
            .ToListAsync();

        return children.Select(c =>
        {
            // This school year, or the child's first one if the child starts later.
            int year = Math.Max(thisYear, SchoolYear.StartYearOf(c.StartDate));
            string? status = c.Registrations.FirstOrDefault(r => r.StartYear == year)?.Status;
            bool enrolledNow = c.StartDate <= today && (c.EndDate == null || c.EndDate >= today);
            return new ChildSummary(c.Id, c.FirstName, c.LastName, c.FamilyName, c.StartDate, c.EndDate, c.LatePickupNow,
                enrolledNow && (status is null || status == "Cancelled"),
                status is null ? null : Enum.Parse<RegistrationStatus>(status));
        }).ToList();
    }
}
