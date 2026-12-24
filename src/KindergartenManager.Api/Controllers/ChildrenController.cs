using KindergartenManager.Api.Contracts;
using KindergartenManager.Api.Data;
using KindergartenManager.Api.Services;
using KindergartenManager.Domain.Billing;
using KindergartenManager.Domain.People;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KindergartenManager.Api.Controllers;

[ApiController]
[Route("api/children")]
public class ChildrenController(AppDbContext db, SettingsReader settings) : ControllerBase
{
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ChildDetails>> Get(int id)
    {
        var child = await db.Children
            .Include(c => c.Family).ThenInclude(f => f.Parents)
            .Include(c => c.Kindergarten)
            .Include(c => c.PricingAgreements)
            .Include(c => c.ExtendedDays)
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id);

        if (child is null)
        {
            return NotFound();
        }

        // Today's price, or the first one for a child who has not started yet.
        var today = DateOnly.FromDateTime(DateTime.Today);
        var price = PriceOn(child, today)
                    ?? child.PricingAgreements.OrderBy(p => p.ValidFrom).FirstOrDefault();
        return new ChildDetails(
            child.Id, child.FirstName, child.LastName, Mask(child.NationalId), child.BirthDate,
            child.KindergartenId, child.Kindergarten.Name, child.Kindergarten.ThemeColor, child.FamilyId, child.Family.FamilyName,
            child.StartDate, child.EndDate, child.AdaptationHours, child.DepositAmount, child.Notes,
            price is null ? null : new PriceInfo(price.BasePrice, ToDomain(price).DiscountType,
                price.DiscountValue, ToDomain(price).MonthlyPrice, price.ValidFrom),
            child.Family.Parents
                .OrderByDescending(p => p.IsPrimaryContact)
                .Select(p => new ParentInfo(p.Id, p.FirstName, p.LastName, p.Phone, p.Email, p.IsPrimaryContact))
                .ToList(),
            ToEnrollment(child).ExtendedDayIn(today) is not null,
            child.ExtendedDays
                .OrderBy(e => e.FromMonth)
                .Select(e => new ExtendedDayInfo(e.Id, e.FromMonth, e.ToMonth))
                .ToList());
    }

    [HttpPost]
    public async Task<ActionResult<ChildDetails>> Create(CreateChildRequest request)
    {
        if (!await db.Families.AnyAsync(f => f.Id == request.FamilyId))
        {
            ModelState.AddModelError(nameof(request.FamilyId), "המשפחה לא קיימת.");
        }

        if (!await db.Kindergartens.AnyAsync(k => k.Id == request.KindergartenId && k.IsActive))
        {
            ModelState.AddModelError(nameof(request.KindergartenId), "הגן לא קיים.");
        }

        string? nationalId = await ValidateNationalIdAsync(request.NationalId, childId: null);
        if (request.DiscountType == DiscountType.Percent && request.DiscountValue > 100)
        {
            ModelState.AddModelError(nameof(request.DiscountValue), "הנחה באחוזים לא יכולה לעבור 100.");
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        decimal basePrice = request.BasePrice ?? SettingsReader.Number(
            await settings.GetAsync(request.StartDate, request.KindergartenId), "Billing.BasePrice");

        var child = new Child
        {
            FamilyId = request.FamilyId,
            KindergartenId = request.KindergartenId,
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            NationalId = nationalId,
            BirthDate = request.BirthDate,
            StartDate = request.StartDate,
            AdaptationHours = request.AdaptationHours,
            DepositAmount = request.Deposit,
            Notes = request.Notes,
            PricingAgreements =
            [
                new ChildPricing
                {
                    BasePrice = basePrice,
                    DiscountType = request.DiscountType.ToString(),
                    DiscountValue = request.DiscountValue,
                    ValidFrom = request.StartDate,
                },
            ],
            ExtendedDays = request.ExtendedDay
                ? [new ChildExtendedDay { FromMonth = SchoolYear.FirstOfMonth(request.StartDate) }]
                : [],
        };

        db.Children.Add(child);
        await db.SaveChangesAsync();   // the child and the price are saved in one transaction

        return CreatedAtAction(nameof(Get), new { id = child.Id }, (await Get(child.Id)).Value);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<ChildDetails>> Update(int id, UpdateChildRequest request)
    {
        var child = await db.Children.FirstOrDefaultAsync(c => c.Id == id);
        if (child is null)
        {
            return NotFound();
        }

        // The full ID number is never sent to the browser, so an empty field means
        // "keep the stored number", not "delete it".
        string? nationalId = await ValidateNationalIdAsync(request.NationalId, childId: id) ?? child.NationalId;
        if (request.EndDate is DateOnly end && end < child.StartDate)
        {
            ModelState.AddModelError(nameof(request.EndDate), "תאריך העזיבה לפני תאריך ההתחלה.");
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        child.FirstName = request.FirstName.Trim();
        child.LastName = request.LastName.Trim();
        child.NationalId = nationalId;
        child.BirthDate = request.BirthDate;
        child.EndDate = request.EndDate;
        child.Notes = request.Notes;
        await db.SaveChangesAsync();

        return await Get(id);
    }

    /// <summary>
    /// What the child would be charged for a month, calculated by the billing
    /// rules. Nothing is saved: approving charges comes in stage 7.
    /// </summary>
    /// <param name="month">Any date in the month, e.g. 2026-11-01.</param>
    [HttpGet("{id:int}/charge-preview")]
    public async Task<ActionResult<ChargePreview>> PreviewCharge(int id, DateOnly month, int campDays = 0)
    {
        var child = await db.Children.Include(c => c.PricingAgreements).Include(c => c.ExtendedDays).AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id);
        if (child is null)
        {
            return NotFound();
        }

        if (campDays < 0)
        {
            return ValidationProblem(detail: "מספר ימי הקייטנה לא יכול להיות שלילי.");
        }

        month = SchoolYear.FirstOfMonth(month);
        var price = PriceOn(child, month.AddMonths(1).AddDays(-1));
        if (price is null)
        {
            return Ok(new ChargePreview(id, month, [], 0m));   // not enrolled yet in that month
        }

        var billingSettings = await settings.GetBillingSettingsAsync(month, child.KindergartenId);
        var enrollment = ToEnrollment(child);

        var lines = BillingCalculator.CalculateMonth(enrollment, ToDomain(price), billingSettings, month, campDays)
            .Select(l => new ChargeLinePreview(l.Type, l.Description, l.Quantity, l.UnitPrice, l.Amount))
            .ToList();

        return new ChargePreview(id, month, lines, lines.Sum(l => l.Amount));
    }

    /// <summary>The child stays until 16:30 from a month on.</summary>
    [HttpPost("{id:int}/extended-day")]
    public async Task<ActionResult<ChildDetails>> StartExtendedDay(int id, StartExtendedDayRequest request)
    {
        var child = await db.Children.Include(c => c.ExtendedDays).FirstOrDefaultAsync(c => c.Id == id);
        if (child is null)
        {
            return NotFound();
        }

        var from = SchoolYear.FirstOfMonth(request.FromMonth);
        if (from < SchoolYear.FirstOfMonth(child.StartDate))
        {
            ModelState.AddModelError(nameof(request.FromMonth), "החודש לפני תחילת הלימודים של הילד.");
        }

        // A new period may not overlap an existing one.
        if (child.ExtendedDays.Any(e => e.ToMonth is null || e.ToMonth >= from))
        {
            ModelState.AddModelError(nameof(request.FromMonth), "הילד כבר נשאר עד 16:30 בחודש הזה או אחריו.");
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        child.ExtendedDays.Add(new ChildExtendedDay { FromMonth = from });
        await db.SaveChangesAsync();
        return await Get(id);
    }

    /// <summary>The child stops staying until 16:30 after a month. That month is still charged.</summary>
    [HttpPost("{id:int}/extended-day/stop")]
    public async Task<ActionResult<ChildDetails>> StopExtendedDay(int id, StopExtendedDayRequest request)
    {
        var child = await db.Children.Include(c => c.ExtendedDays).FirstOrDefaultAsync(c => c.Id == id);
        if (child is null)
        {
            return NotFound();
        }

        var open = child.ExtendedDays.FirstOrDefault(e => e.ToMonth is null);
        var last = SchoolYear.FirstOfMonth(request.LastMonth);
        if (open is null)
        {
            ModelState.AddModelError(nameof(request.LastMonth), "אין תוספת 16:30 פעילה להפסקה.");
        }
        else if (last < open.FromMonth)
        {
            ModelState.AddModelError(nameof(request.LastMonth), "החודש האחרון לפני החודש שבו התוספת התחילה.");
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        open!.ToMonth = last;
        await db.SaveChangesAsync();
        return await Get(id);
    }

    /// <summary>Checks the ID number and that no other child has it. Returns it padded to 9 digits.</summary>
    private async Task<string?> ValidateNationalIdAsync(string? value, int? childId)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (!NationalId.IsValid(value))
        {
            ModelState.AddModelError("NationalId", "מספר תעודת הזהות לא תקין.");
            return null;
        }

        string normalized = NationalId.Normalize(value);
        if (await db.Children.AnyAsync(c => c.NationalId == normalized && c.Id != childId))
        {
            ModelState.AddModelError("NationalId", "ילד אחר כבר רשום עם מספר הזהות הזה.");
        }

        return normalized;
    }

    /// <summary>The pricing agreement in force on a date, if any.</summary>
    private static ChildPricing? PriceOn(Child child, DateOnly date) =>
        child.PricingAgreements
            .Where(p => p.ValidFrom <= date && (p.ValidTo == null || p.ValidTo >= date))
            .OrderByDescending(p => p.ValidFrom)
            .FirstOrDefault();

    private static Enrollment ToEnrollment(Child child) =>
        new(child.StartDate, child.EndDate, child.AdaptationHours, child.DepositAmount,
            child.ExtendedDays.Select(e => new ExtendedDayPeriod(e.FromMonth, e.ToMonth)).ToList());

    private static PricingAgreement ToDomain(ChildPricing p) =>
        new(p.BasePrice, Enum.Parse<DiscountType>(p.DiscountType), p.DiscountValue, p.AugustAmountOverride);

    private static string? Mask(string? nationalId) =>
        nationalId is null ? null : new string('*', 6) + nationalId[^3..];
}
