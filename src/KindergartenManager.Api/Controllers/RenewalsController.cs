using KindergartenManager.Api.Contracts;
using KindergartenManager.Api.Data;
using KindergartenManager.Api.Services;
using KindergartenManager.Domain.Billing;
using KindergartenManager.Domain.Registrations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KindergartenManager.Api.Controllers;

/// <summary>
/// Renewal: a child continues to a new school year only when the manager
/// approves the price (and late pickup tier) for that year, and the parents pay
/// the year's deposit. Until then the child is not charged in the new year.
/// Later (stage 5) only the general manager and this kindergarten's manager may call it.
/// </summary>
[ApiController]
[Route("api/kindergartens/{kindergartenId:int}/renewals")]
public class RenewalsController(AppDbContext db, SchoolYears years, SettingsReader settings, LatePickupCatalog catalog,
    RegistrationService registrations) : ControllerBase
{
    /// <summary>The children enrolled in the year, with last year's terms, this year's (if renewed) and a suggestion.</summary>
    [HttpGet]
    public async Task<ActionResult<RenewalsInfo>> Get(int kindergartenId, int schoolYearId)
    {
        var year = await years.GetAsync(schoolYearId);
        if (year is null || !await db.Kindergartens.AnyAsync(k => k.Id == kindergartenId))
        {
            return NotFound();
        }

        var (tiers, _) = await catalog.OptionsForAsync(kindergartenId, year.Id);
        TimeOnly? closeTime = LatePickupCatalog.UsualCloseTime(await catalog.HoursAsync(kindergartenId, year.Id));
        var values = await settings.GetForYearAsync(year.Id, kindergartenId);
        decimal basePrice = SettingsReader.Number(values, "Billing.BasePrice");
        decimal deposit = SettingsReader.Number(values, "Billing.Deposit");

        var rows = (await ChildrenOfYear(kindergartenId, year).ToListAsync())
            .Select(child =>
            {
                RenewalTerms? previous = TermsIn(child, child.Registrations
                    .Where(p => p.SchoolYear.StartYear < year.StartYear && p.Status == "Registered")
                    .MaxBy(p => p.SchoolYear.StartYear), atYearEnd: true);
                var thisYear = ThisYear(child, year);
                RenewalTerms? renewed = TermsIn(child, thisYear, atYearEnd: false);

                // The same discount, this year's base price, and the tier with the same length.
                var tier = previous?.LatePickupOptionId is null ? null : tiers.FirstOrDefault(t =>
                    t.MinutesAfterClose == child.ExtendedDays.First(e => e.LatePickupOptionId == previous.LatePickupOptionId).LatePickupOption.MinutesAfterClose);
                var discountType = previous?.DiscountType ?? DiscountType.None;
                decimal discountValue = previous?.DiscountValue ?? 0m;
                var suggested = new RenewalTerms(basePrice, discountType, discountValue,
                    new PricingAgreement(basePrice, discountType, discountValue).MonthlyPrice, tier?.Id, tier?.Name, deposit);

                return new RenewalRow(child.Id, child.FirstName, child.LastName, child.Family.FamilyName, previous, renewed, suggested,
                    thisYear is null ? null : RegistrationService.StatusOf(thisYear));
            })
            // Children who joined from the waiting list or registered for this year directly
            // are not renewals: they have no previous year and are handled on the registration page.
            .Where(r => r.Previous is not null)
            .OrderBy(r => r.Renewed is not null).ThenBy(r => r.FirstName).ThenBy(r => r.LastName)
            .ToList();

        return new RenewalsInfo(SchoolYearsController.ToInfo(year),
            tiers.Select(t => ChildrenController.ToInfo(t, closeTime)).ToList(), rows,
            await registrations.PlacesAsync(kindergartenId, year));
    }

    /// <summary>Approves the renewal of children: a price for the year, and optionally a late pickup tier for all of it.</summary>
    [HttpPost]
    public async Task<ActionResult<RenewalsInfo>> Renew(int kindergartenId, RenewRequest request)
    {
        var year = await years.GetAsync(request.SchoolYearId);
        if (year is null)
        {
            return ValidationProblem(detail: "שנת הלימודים לא קיימת.");
        }

        if (!await years.IsActiveAsync(kindergartenId, year.Id))
        {
            return ValidationProblem(detail: $"הגן לא פעיל בשנת {year.Name}, ולכן אי אפשר לחדש אליו. מפעילים אותו בדף ההגדרות.");
        }

        var ids = request.Children.Select(c => c.ChildId).ToList();
        var children = await ChildrenOfYear(kindergartenId, year).Where(c => ids.Contains(c.Id)).AsTracking().ToListAsync();
        var (tiers, _) = await catalog.OptionsForAsync(kindergartenId, year.Id);

        foreach (var item in request.Children)
        {
            var child = children.FirstOrDefault(c => c.Id == item.ChildId);
            if (child is null)
            {
                ModelState.AddModelError($"child{item.ChildId}", "הילד לא רשום לגן הזה בשנה הזו.");
            }
            else if (ThisYear(child, year) is not null)
            {
                ModelState.AddModelError($"child{item.ChildId}", $"החידוש של {child.FirstName} כבר אושר.");
            }

            if (item.DiscountType == DiscountType.Percent && item.DiscountValue > 100)
            {
                ModelState.AddModelError($"child{item.ChildId}", "הנחה באחוזים לא יכולה לעבור 100.");
            }

            if (item.LatePickupOptionId is int tier && tiers.All(t => t.Id != tier))
            {
                ModelState.AddModelError($"child{item.ChildId}", "מדרגת היציאה המאוחרת לא קיימת בגן הזה בשנה הזו.");
            }
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        // Places: the renewed children are counted one by one, in the order sent.
        var (first, last) = RegistrationService.Dates(year);
        var stays = (await registrations.StaysAsync(kindergartenId, year)).ToList();
        int capacity = await registrations.CapacityAsync(kindergartenId, year.Id);
        foreach (var item in request.Children)
        {
            var child = children.First(c => c.Id == item.ChildId);
            var stay = new Stay(child.StartDate > first ? child.StartDate : first,
                child.EndDate is DateOnly end && end < last ? end : null, RegistrationStatus.Registered);
            if (!Places.HasPlace(stays, capacity, stay.Start, stay.End ?? last, SchoolYears.Today))
            {
                ModelState.AddModelError($"child{item.ChildId}",
                    $"אין מקום ל{child.FirstName}: הגן מלא בשנה הזו ({capacity} ילדים). אפשר להגדיל את התפוסה בדף ההגדרות.");
            }

            stays.Add(stay);
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var dueDate = await registrations.DueDateAsync(kindergartenId, year.Id);
        foreach (var item in request.Children)
        {
            var child = children.First(c => c.Id == item.ChildId);

            // A registration that was cancelled (the deposit was not paid) is used again.
            var registration = child.Registrations.FirstOrDefault(p => p.SchoolYearId == year.Id);
            if (registration is null)
            {
                registration = new ChildSchoolYear { SchoolYearId = year.Id };
                child.Registrations.Add(registration);
            }

            registration.BasePrice = item.BasePrice;
            registration.DiscountType = item.DiscountType.ToString();
            registration.DiscountValue = item.DiscountValue;
            registration.DepositAmount = item.DepositAmount;
            registration.WaitlistOrder = null;
            // Registered only after the year's form is signed too; until then the place is held.
            registration.Status = nameof(RegistrationStatus.Pending);
            registration.DepositPaidDate = item.DepositPaid ? SchoolYears.Today : null;
            registration.DepositDueDate = dueDate;

            // Late pickup of the year from an earlier, cancelled renewal is replaced.
            child.ExtendedDays.RemoveAll(e => e.FromMonth >= first && e.FromMonth <= SchoolYear.LastMonth(year.StartYear));
            if (item.LatePickupOptionId is int tier)
            {
                child.ExtendedDays.Add(new ChildExtendedDay
                {
                    FromMonth = child.StartDate > first ? SchoolYear.FirstOfMonth(child.StartDate) : first,
                    ToMonth = SchoolYear.LastMonth(year.StartYear),
                    LatePickupOptionId = tier,
                });
            }
        }

        await db.SaveChangesAsync();   // all the renewals in one transaction
        return await Get(kindergartenId, year.Id);
    }

    /// <summary>The child does not continue: the last day is 31 August, the day before the year starts.</summary>
    [HttpPost("{childId:int}/leave")]
    public async Task<ActionResult<RenewalsInfo>> Leave(int kindergartenId, int childId, int schoolYearId)
    {
        var year = await years.GetAsync(schoolYearId);
        var child = year is null ? null : await ChildrenOfYear(kindergartenId, year).AsTracking().FirstOrDefaultAsync(c => c.Id == childId);
        if (child is null)
        {
            return NotFound();
        }

        var first = SchoolYear.FirstMonth(year!.StartYear);
        if (child.StartDate >= first || ThisYear(child, year) is not null)
        {
            return ValidationProblem(detail: "אפשר לסמן \"לא ממשיך\" רק לילד מהשנה הקודמת שהחידוש שלו לא אושר.");
        }

        child.EndDate = first.AddDays(-1);
        await db.SaveChangesAsync();
        return await Get(kindergartenId, year.Id);
    }

    /// <summary>The kindergarten's children who are enrolled at some time during the year.</summary>
    private IQueryable<Child> ChildrenOfYear(int kindergartenId, SchoolYearRecord year)
    {
        var first = SchoolYear.FirstMonth(year.StartYear);
        var lastDay = SchoolYear.LastMonth(year.StartYear).AddMonths(1).AddDays(-1);
        return db.Children.AsNoTracking()
            .Include(c => c.Family)
            .Include(c => c.Registrations).ThenInclude(p => p.SchoolYear)
            .Include(c => c.ExtendedDays).ThenInclude(e => e.LatePickupOption)
            .Where(c => c.KindergartenId == kindergartenId && c.StartDate <= lastDay && (c.EndDate == null || c.EndDate >= first));
    }

    /// <summary>The child's registration for the year, unless it was cancelled.</summary>
    private static ChildSchoolYear? ThisYear(Child child, SchoolYearRecord year) =>
        child.Registrations.FirstOrDefault(p => p.SchoolYearId == year.Id && p.Status != "Cancelled");

    /// <summary>
    /// A child's terms in the year of a price. The tier is the one at the end of
    /// that year (atYearEnd: for last year, to carry on), or the first one in it.
    /// </summary>
    private static RenewalTerms? TermsIn(Child child, ChildSchoolYear? price, bool atYearEnd)
    {
        if (price is null)
        {
            return null;
        }

        int startYear = price.SchoolYear.StartYear;
        var periods = child.ExtendedDays.Where(e => SchoolYear.StartYearOf(e.FromMonth) == startYear);
        var period = atYearEnd
            ? periods.FirstOrDefault(e => e.ToMonth == SchoolYear.LastMonth(startYear))
            : periods.MinBy(e => e.FromMonth);

        var type = Enum.Parse<DiscountType>(price.DiscountType);
        return new RenewalTerms(price.BasePrice, type, price.DiscountValue,
            new PricingAgreement(price.BasePrice, type, price.DiscountValue).MonthlyPrice,
            period?.LatePickupOptionId, period?.LatePickupOption.Name, price.DepositAmount);
    }
}
