using KindergartenManager.Api.Contracts;
using KindergartenManager.Api.Data;
using KindergartenManager.Api.Services;
using KindergartenManager.Domain.Billing;
using KindergartenManager.Domain.Registrations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KindergartenManager.Api.Controllers;

/// <summary>
/// Registration for a school year: places, deposits and the waiting list.
/// A child is registered only after paying the deposit; until the due date the
/// place is held. When the kindergarten is full, children wait in a list, in
/// order, and the manager offers a free place after checking with the parents.
/// Later (stage 5) only the general manager and this kindergarten's manager may call it.
/// </summary>
[ApiController]
[Route("api")]
public class RegistrationsController(AppDbContext db, SchoolYears years, RegistrationService registrations, RegistrationForms forms) : ControllerBase
{
    [HttpGet("kindergartens/{kindergartenId:int}/registrations")]
    public async Task<ActionResult<RegistrationsOverview>> Get(int kindergartenId, int schoolYearId)
    {
        var year = await years.GetAsync(schoolYearId);
        if (year is null || !await db.Kindergartens.AnyAsync(k => k.Id == kindergartenId))
        {
            return NotFound();
        }

        var today = SchoolYears.Today;
        var list = await db.ChildSchoolYears.AsNoTracking()
            .Include(r => r.Child).ThenInclude(c => c.Family)
            .Include(r => r.Form)
            .Where(r => r.SchoolYearId == year.Id && r.Child.KindergartenId == kindergartenId && r.Status != "Cancelled")
            .ToListAsync();

        // Forms whose text is no longer what it would be today (prices, discount or the form changed).
        var outdated = new HashSet<int>();
        foreach (var r in list.Where(r => r.Form?.Content is not null))
        {
            if (await forms.LoadAsync(r.Form!.Id) is { } form && await forms.NewerTextAsync(form) is not null)
            {
                outdated.Add(r.Id);
            }
        }

        var rows = list
            .Select(r =>
            {
                var status = RegistrationService.StatusOf(r);
                var type = Enum.Parse<DiscountType>(r.DiscountType);
                return new RegistrationRow(r.Id, r.ChildId, r.Child.FirstName, r.Child.LastName, r.Child.Family.FamilyName,
                    r.Child.StartDate, r.Child.EndDate, status, r.DepositAmount, r.DepositDueDate, r.DepositPaidDate,
                    status == RegistrationStatus.Pending && r.DepositDueDate < today, r.WaitlistOrder,
                    new PricingAgreement(r.BasePrice, type, r.DiscountValue).MonthlyPrice,
                    r.Form?.Id, FormsController.StateOf(r.Form), r.Form?.SentAt, r.Form?.SignedAt, FormsController.NeedsReview(r.Form),
                    outdated.Contains(r.Id));
            })
            .OrderBy(r => r.Status switch
            {
                RegistrationStatus.Pending => 0,
                RegistrationStatus.Registered => 1,
                _ => 2,
            })
            .ThenByDescending(r => r.DepositOverdue)
            .ThenBy(r => r.WaitlistOrder)
            .ThenBy(r => r.FirstName).ThenBy(r => r.LastName)
            .ToList();

        return new RegistrationsOverview(SchoolYearsController.ToInfo(year), await registrations.PlacesAsync(kindergartenId, year), rows);
    }

    /// <summary>The deposit was paid: the child is registered.</summary>
    [HttpPost("registrations/{id:int}/deposit-paid")]
    public async Task<ActionResult<RegistrationsOverview>> DepositPaid(int id, DepositPaidRequest request)
    {
        var r = await FindAsync(id);
        if (r is null)
        {
            return NotFound();
        }

        if (RegistrationService.StatusOf(r) != RegistrationStatus.Pending || r.DepositPaidDate is not null)
        {
            return ValidationProblem(detail: "אפשר לסמן תשלום מקדמה רק לילד שממתין להשלמת הרישום ועוד לא שילם.");
        }

        // After the due date the place is no longer held: check that it is still free.
        if (r.DepositDueDate < SchoolYears.Today
            && !await registrations.HasPlaceAsync(r.Child.KindergartenId, r.SchoolYear, r.Child.StartDate, r.Child.EndDate, r.ChildId))
        {
            return ValidationProblem(detail: "תאריך היעד עבר והמקום כבר לא שמור: הגן מלא. אפשר להעביר את הילד לרשימת ההמתנה.");
        }

        // Registered once the form is signed too.
        r.DepositPaidDate = request.PaidDate ?? SchoolYears.Today;
        await forms.CompleteIfReadyAsync(r);
        await db.SaveChangesAsync();
        return await Get(r.Child.KindergartenId, r.SchoolYearId);
    }

    /// <summary>A new due date for the deposit: the place is held until then.</summary>
    [HttpPost("registrations/{id:int}/due-date")]
    public async Task<ActionResult<RegistrationsOverview>> ExtendDueDate(int id, ExtendDueDateRequest request)
    {
        var r = await FindAsync(id);
        if (r is null)
        {
            return NotFound();
        }

        if (RegistrationService.StatusOf(r) != RegistrationStatus.Pending)
        {
            return ValidationProblem(detail: "אפשר לשנות תאריך יעד רק לילד שממתין למקדמה.");
        }

        if (request.DueDate < SchoolYears.Today)
        {
            return ValidationProblem(detail: "תאריך היעד לא יכול להיות בעבר.");
        }

        if (r.DepositDueDate < SchoolYears.Today
            && !await registrations.HasPlaceAsync(r.Child.KindergartenId, r.SchoolYear, r.Child.StartDate, r.Child.EndDate, r.ChildId))
        {
            return ValidationProblem(detail: "המקום כבר לא שמור והגן מלא, אז אי אפשר להאריך.");
        }

        r.DepositDueDate = request.DueDate;
        await db.SaveChangesAsync();
        return await Get(r.Child.KindergartenId, r.SchoolYearId);
    }

    /// <summary>Cancels the registration (or takes the child off the waiting list). The place is freed.</summary>
    [HttpPost("registrations/{id:int}/cancel")]
    public async Task<ActionResult<RegistrationsOverview>> Cancel(int id)
    {
        var r = await FindAsync(id);
        if (r is null)
        {
            return NotFound();
        }

        if (RegistrationService.StatusOf(r) is RegistrationStatus.Registered or RegistrationStatus.Cancelled)
        {
            return ValidationProblem(detail: "ילד רשום לא מבטלים כאן: מעדכנים לו תאריך עזיבה בעריכת הילד.");
        }

        r.Status = nameof(RegistrationStatus.Cancelled);
        if (r.Form is not null)
        {
            r.Form.TokenHash = null;   // the signing link stops working
        }
        r.WaitlistOrder = null;
        await db.SaveChangesAsync();
        return await Get(r.Child.KindergartenId, r.SchoolYearId);
    }

    /// <summary>Moves a child one place up or down in the waiting list.</summary>
    [HttpPost("registrations/{id:int}/move")]
    public async Task<ActionResult<RegistrationsOverview>> Move(int id, MoveInWaitlistRequest request)
    {
        var r = await FindAsync(id);
        if (r?.WaitlistOrder is not int order)
        {
            return NotFound();
        }

        var neighbours = db.ChildSchoolYears.Where(x =>
            x.SchoolYearId == r.SchoolYearId && x.Child.KindergartenId == r.Child.KindergartenId && x.WaitlistOrder != null);
        var other = request.Up
            ? await neighbours.Where(x => x.WaitlistOrder < order).OrderByDescending(x => x.WaitlistOrder).FirstOrDefaultAsync()
            : await neighbours.Where(x => x.WaitlistOrder > order).OrderBy(x => x.WaitlistOrder).FirstOrDefaultAsync();
        if (other is not null)
        {
            (r.WaitlistOrder, other.WaitlistOrder) = (other.WaitlistOrder, order);
            await db.SaveChangesAsync();
        }

        return await Get(r.Child.KindergartenId, r.SchoolYearId);
    }

    /// <summary>
    /// Gives a child from the waiting list a free place, after the manager checked
    /// that the parents still want it. The child then waits for the deposit.
    /// </summary>
    [HttpPost("registrations/{id:int}/offer-place")]
    public async Task<ActionResult<RegistrationsOverview>> OfferPlace(int id)
    {
        var r = await FindAsync(id);
        if (r is null)
        {
            return NotFound();
        }

        if (RegistrationService.StatusOf(r) != RegistrationStatus.Waitlist)
        {
            return ValidationProblem(detail: "הילד לא ברשימת ההמתנה.");
        }

        if (!await registrations.HasPlaceAsync(r.Child.KindergartenId, r.SchoolYear, r.Child.StartDate, r.Child.EndDate, r.ChildId))
        {
            return ValidationProblem(detail: "אין מקום פנוי בגן לתקופה של הילד.");
        }

        r.Status = nameof(RegistrationStatus.Pending);
        r.WaitlistOrder = null;
        r.DepositDueDate = await registrations.DueDateAsync(r.Child.KindergartenId, r.SchoolYearId);
        await db.SaveChangesAsync();
        return await Get(r.Child.KindergartenId, r.SchoolYearId);
    }

    private Task<ChildSchoolYear?> FindAsync(int id) =>
        db.ChildSchoolYears.Include(r => r.Child).Include(r => r.SchoolYear).Include(r => r.Form).FirstOrDefaultAsync(r => r.Id == id);
}
