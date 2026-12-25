using KindergartenManager.Api.Contracts;
using KindergartenManager.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KindergartenManager.Api.Controllers;

/// <summary>
/// Late pickup tiers of a school year: the defaults (KindergartenId null) and each kindergarten's own.
/// A tier is never deleted, only deactivated, because children's periods refer to it.
/// </summary>
[ApiController]
[Route("api/late-pickup-options")]
public class LatePickupOptionsController(AppDbContext db) : ControllerBase
{
    /// <summary>The active tiers of one scope in a year: a kindergarten's own, or the defaults when kindergartenId is empty.</summary>
    [HttpGet]
    public async Task<IReadOnlyList<LatePickupOptionInfo>> GetAll(int schoolYearId, int? kindergartenId) =>
        await db.LatePickupOptions.AsNoTracking()
            .Where(o => o.SchoolYearId == schoolYearId && o.KindergartenId == kindergartenId && o.IsActive)
            .OrderBy(o => o.MinutesAfterClose)
            .Select(o => new LatePickupOptionInfo(o.Id, o.KindergartenId, o.Name, o.MinutesAfterClose, o.MonthlyPrice, null))
            .ToListAsync();

    [HttpPost]
    public async Task<ActionResult<LatePickupOptionInfo>> Create(SaveLatePickupOptionRequest request)
    {
        if (request.KindergartenId is int id && !await db.Kindergartens.AnyAsync(k => k.Id == id))
        {
            ModelState.AddModelError(nameof(request.KindergartenId), "הגן לא קיים.");
            return ValidationProblem(ModelState);
        }

        if (!await db.SchoolYears.AnyAsync(y => y.Id == request.SchoolYearId))
        {
            ModelState.AddModelError(nameof(request.SchoolYearId), "שנת הלימודים לא קיימת.");
            return ValidationProblem(ModelState);
        }

        var option = new LatePickupOption
        {
            SchoolYearId = request.SchoolYearId,
            KindergartenId = request.KindergartenId,
            Name = request.Name.Trim(),
            MinutesAfterClose = (short)request.MinutesAfterClose,
            MonthlyPrice = request.MonthlyPrice,
        };
        db.LatePickupOptions.Add(option);
        await db.SaveChangesAsync();
        return ChildrenController.ToInfo(option, null);
    }

    /// <summary>
    /// Changes a tier. The new price applies to every month of its school year
    /// that is calculated from now on, including for children already in the tier.
    /// </summary>
    [HttpPut("{id:int}")]
    public async Task<ActionResult<LatePickupOptionInfo>> Update(int id, SaveLatePickupOptionRequest request)
    {
        var option = await db.LatePickupOptions.FirstOrDefaultAsync(o => o.Id == id && o.IsActive);
        if (option is null)
        {
            return NotFound();
        }

        option.Name = request.Name.Trim();
        option.MinutesAfterClose = (short)request.MinutesAfterClose;
        option.MonthlyPrice = request.MonthlyPrice;
        await db.SaveChangesAsync();
        return ChildrenController.ToInfo(option, null);
    }

    /// <summary>Removes a tier from the list. Children already in it keep it until it is stopped.</summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Deactivate(int id)
    {
        var option = await db.LatePickupOptions.FirstOrDefaultAsync(o => o.Id == id && o.IsActive);
        if (option is null)
        {
            return NotFound();
        }

        option.IsActive = false;
        await db.SaveChangesAsync();
        return NoContent();
    }
}
