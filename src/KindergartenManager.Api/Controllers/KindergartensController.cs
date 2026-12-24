using KindergartenManager.Api.Contracts;
using KindergartenManager.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KindergartenManager.Api.Controllers;

[ApiController]
[Route("api/kindergartens")]
public class KindergartensController(AppDbContext db) : ControllerBase
{
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);

    /// <summary>All active kindergartens, with the number of children enrolled today.</summary>
    [HttpGet]
    public async Task<IReadOnlyList<KindergartenSummary>> GetAll()
    {
        DateOnly today = Today;
        return await db.Kindergartens
            .Where(k => k.IsActive)
            .OrderBy(k => k.Name)
            .Select(k => new KindergartenSummary(k.Id, k.Name, k.Address,
                k.Children.Count(c => c.StartDate <= today && (c.EndDate == null || c.EndDate >= today)),
                k.ThemeColor))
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

    /// <summary>The children of one kindergarten. By default only those still enrolled.</summary>
    [HttpGet("{kindergartenId:int}/children")]
    public async Task<ActionResult<IReadOnlyList<ChildSummary>>> GetChildren(int kindergartenId, bool includeLeft = false)
    {
        if (!await db.Kindergartens.AnyAsync(k => k.Id == kindergartenId))
        {
            return NotFound();
        }

        DateOnly today = Today;
        DateOnly thisMonth = new(today.Year, today.Month, 1);
        return await db.Children
            .Where(c => c.KindergartenId == kindergartenId && (includeLeft || c.EndDate == null || c.EndDate >= today))
            .OrderBy(c => c.FirstName).ThenBy(c => c.LastName)
            .Select(c => new ChildSummary(c.Id, c.FirstName, c.LastName, c.Family.FamilyName, c.StartDate, c.EndDate,
                c.ExtendedDays.Any(e => e.FromMonth <= thisMonth && (e.ToMonth == null || e.ToMonth >= thisMonth))))
            .ToListAsync();
    }
}
