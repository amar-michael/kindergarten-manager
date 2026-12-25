using KindergartenManager.Api.Contracts;
using KindergartenManager.Api.Data;
using KindergartenManager.Api.Services;
using KindergartenManager.Domain.Billing;
using KindergartenManager.Domain.People;
using KindergartenManager.Domain.Registrations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KindergartenManager.Api.Controllers;

[ApiController]
[Route("api/children")]
public class ChildrenController(AppDbContext db, SettingsReader settings, LatePickupCatalog catalog, SchoolYears years,
    RegistrationService registrations) : ControllerBase
{
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ChildDetails>> Get(int id)
    {
        var child = await db.Children
            .Include(c => c.Family).ThenInclude(f => f.Parents)
            .Include(c => c.Kindergarten)
            .Include(c => c.Registrations).ThenInclude(p => p.SchoolYear)
            .Include(c => c.Registrations).ThenInclude(p => p.Form)
            .Include(c => c.ExtendedDays).ThenInclude(e => e.LatePickupOption)
            .Include(c => c.LatePickups)
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id);

        if (child is null)
        {
            return NotFound();
        }

        // "Until 16:30" next to each tier, by the closing time in the tier's year.
        var closeTimes = await catalog.UsualCloseTimesAsync(child.KindergartenId);

        // This year's registration, or the first one for a child who has not started yet.
        var today = SchoolYears.Today;
        var prices = child.Registrations.OrderBy(p => p.SchoolYear.StartYear).ToList();
        var price = RegistrationIn(child, today) ?? prices.FirstOrDefault(p => p.SchoolYear.StartYear >= SchoolYear.StartYearOf(today))
                    ?? prices.LastOrDefault();
        return new ChildDetails(
            child.Id, child.FirstName, child.LastName, Mask(child.NationalId), child.BirthDate,
            child.KindergartenId, child.Kindergarten.Name, child.Kindergarten.ThemeColor, child.FamilyId, child.Family.FamilyName,
            child.StartDate, child.EndDate, child.AdaptationHours, price?.DepositAmount ?? 0m, child.Notes,
            price is null ? null : ToInfo(price),
            child.Family.Parents
                .OrderByDescending(p => p.IsPrimaryContact)
                .Select(p => new ParentInfo(p.Id, p.FirstName, p.LastName, p.Phone, p.Email, p.IsPrimaryContact))
                .ToList(),
            ToEnrollment(child).ExtendedDayIn(today) is not null,
            child.ExtendedDays
                .OrderBy(e => e.FromMonth)
                .Select(e => new ExtendedDayInfo(e.Id, e.FromMonth, e.ToMonth,
                    ToInfo(e.LatePickupOption, closeTimes.GetValueOrDefault(e.LatePickupOption.SchoolYearId))))
                .ToList(),
            child.LatePickups
                .OrderByDescending(l => l.PickupDate)
                .Select(l => new LatePickupInfo(l.Id, l.PickupDate, l.PickedUpAt, l.ExpectedBy, l.MinutesLate, l.FineAmount, l.Notes))
                .ToList(),
            prices.Select(ToInfo).ToList(),
            await NoRefundAsync(child));
    }

    private static PriceInfo ToInfo(ChildSchoolYear p) =>
        new(p.SchoolYearId, p.SchoolYear.Name, p.BasePrice, ToDomain(p).DiscountType, p.DiscountValue, ToDomain(p).MonthlyPrice,
            p.Id, RegistrationService.StatusOf(p), p.DepositAmount, p.DepositDueDate, p.DepositPaidDate);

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

        // The child's first school year must be open: its prices are needed.
        var year = await years.FindAsync(SchoolYear.StartYearOf(request.StartDate));
        if (year is null)
        {
            ModelState.AddModelError(nameof(request.StartDate),
                new SchoolYearNotOpenException(SchoolYear.StartYearOf(request.StartDate)).Message);
        }
        else if (!await years.IsActiveAsync(request.KindergartenId, year.Id))
        {
            ModelState.AddModelError(nameof(request.KindergartenId), $"הגן לא פעיל בשנת {year.Name}. מפעילים אותו בדף ההגדרות.");
        }
        else if (request.LatePickupOptionId is int optionId && !await IsOfferedAsync(optionId, request.KindergartenId, year.Id))
        {
            ModelState.AddModelError(nameof(request.LatePickupOptionId), "מדרגת היציאה המאוחרת לא קיימת בגן הזה בשנה הזו.");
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
            await settings.GetForYearAsync(year!.Id, request.KindergartenId), "Billing.BasePrice");

        // A place: held until the due date, while the deposit is paid and the form signed.
        // No place: the waiting list.
        var registration = new ChildSchoolYear
        {
            SchoolYearId = year!.Id,
            BasePrice = basePrice,
            DiscountType = request.DiscountType.ToString(),
            DiscountValue = request.DiscountValue,
            DepositAmount = request.Deposit,
        };
        if (!await registrations.HasPlaceAsync(request.KindergartenId, year, request.StartDate, null))
        {
            registration.Status = nameof(RegistrationStatus.Waitlist);
            registration.WaitlistOrder = await registrations.NextWaitlistOrderAsync(request.KindergartenId, year.Id);
        }
        else
        {
            // Registered only after the form is signed too; until then the place is held.
            registration.Status = nameof(RegistrationStatus.Pending);
            registration.DepositDueDate = await registrations.DueDateAsync(request.KindergartenId, year.Id);
            registration.DepositPaidDate = request.DepositPaid ? request.DepositPaidDate ?? SchoolYears.Today : null;
        }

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
            Notes = request.Notes,
            Registrations = [registration],
            ExtendedDays = request.LatePickupOptionId is int tier
                ?
                [
                    new ChildExtendedDay
                    {
                        FromMonth = SchoolYear.FirstOfMonth(request.StartDate),
                        ToMonth = SchoolYear.LastMonth(year.StartYear),
                        LatePickupOptionId = tier,
                    },
                ]
                : [],
        };

        db.Children.Add(child);
        await db.SaveChangesAsync();   // the child and the registration are saved in one transaction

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
        if (request.NoRefundExempt is bool exempt && request.EndDate is DateOnly leaving
            && await db.ChildSchoolYears.AsTracking().Include(r => r.SchoolYear)
                   .FirstOrDefaultAsync(r => r.ChildId == id && r.SchoolYear.StartYear == SchoolYear.StartYearOf(leaving)) is { } registration)
        {
            registration.NoRefundExempt = exempt;
        }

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
        var child = await db.Children
            .Include(c => c.Registrations).ThenInclude(p => p.SchoolYear)
            .Include(c => c.Registrations).ThenInclude(p => p.Form)
            .Include(c => c.ExtendedDays).ThenInclude(e => e.LatePickupOption)
            .Include(c => c.LatePickups)
            .AsNoTracking()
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
        var monthEnd = month.AddMonths(1).AddDays(-1);
        var billingSettings = await settings.GetBillingSettingsAsync(month, child.KindergartenId);

        // Leaving from June on: by the contract the family pays until the end of the year.
        var billedEnd = BillingCalculator.BilledEndDate(child.EndDate, RegistrationIn(child, month)?.NoRefundExempt == true, billingSettings);
        if (child.StartDate > monthEnd || (billedEnd is DateOnly end && end < month))
        {
            return Ok(new ChargePreview(id, month, [], 0m));   // not enrolled in that month
        }

        // Only a registered child (who paid the year's deposit) is charged.
        int startYear = SchoolYear.StartYearOf(month);
        string yearName = SchoolYear.HebrewName(startYear);
        var price = RegistrationIn(child, month);
        string? notice = price is null
            ? $"החידוש לשנת {yearName} לא אושר עדיין, ולכן אין חיוב. מאשרים במסך החידוש של הגן."
            : RegistrationService.StatusOf(price) switch
            {
                RegistrationStatus.Pending => $"הרישום לשנת {yearName} עוד לא הושלם (חסר: {Missing(price)}). המקום שמור עד {price.DepositDueDate:dd/MM/yyyy}. אין חיוב עד אז.",
                RegistrationStatus.Waitlist => $"הילד ברשימת ההמתנה לשנת {yearName}, ולכן אין חיוב.",
                RegistrationStatus.Cancelled => $"ההרשמה לשנת {yearName} בוטלה, ולכן אין חיוב.",
                _ => null,
            };
        if (notice is not null)
        {
            return Ok(new ChargePreview(id, month, [], 0m, notice));
        }

        // The year's deposit is deducted from the first payment of that year.
        var enrollment = ToEnrollment(child) with
        {
            EndDate = billedEnd,
            Deposit = price!.DepositAmount,
            DepositFromMonth = SchoolYear.FirstMonth(startYear),
        };

        var fines = child.LatePickups.Select(l => new LateFine(l.PickupDate, l.FineAmount)).ToList();
        var lines = BillingCalculator.CalculateMonth(enrollment, ToDomain(price), billingSettings, month, campDays, fines)
            .Select(l => new ChargeLinePreview(l.Type, l.Description, l.Quantity, l.UnitPrice, l.Amount))
            .ToList();

        return new ChargePreview(id, month, lines, lines.Sum(l => l.Amount));
    }

    /// <summary>The child has late pickup, in a tier, from a month on.</summary>
    [HttpPost("{id:int}/extended-day")]
    public async Task<ActionResult<ChildDetails>> StartExtendedDay(int id, StartExtendedDayRequest request)
    {
        var child = await db.Children.Include(c => c.ExtendedDays).FirstOrDefaultAsync(c => c.Id == id);
        if (child is null)
        {
            return NotFound();
        }

        // A period lasts until the end of its school year: a tier belongs to one year.
        var from = SchoolYear.FirstOfMonth(request.FromMonth);
        var year = await years.ForDateAsync(from);
        var to = SchoolYear.LastMonth(year.StartYear);
        if (from < SchoolYear.FirstOfMonth(child.StartDate))
        {
            ModelState.AddModelError(nameof(request.FromMonth), "החודש לפני תחילת הלימודים של הילד.");
        }

        // A new period may not overlap an existing one.
        if (child.ExtendedDays.Any(e => e.FromMonth <= to && e.ToMonth >= from))
        {
            ModelState.AddModelError(nameof(request.FromMonth), "לילד כבר יש יציאה מאוחרת בחודש הזה או אחריו באותה שנה.");
        }

        if (!await IsOfferedAsync(request.LatePickupOptionId, child.KindergartenId, year.Id))
        {
            ModelState.AddModelError(nameof(request.LatePickupOptionId), "מדרגת היציאה המאוחרת לא קיימת בגן הזה בשנה הזו.");
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        child.ExtendedDays.Add(new ChildExtendedDay { FromMonth = from, ToMonth = to, LatePickupOptionId = request.LatePickupOptionId });
        await db.SaveChangesAsync();
        return await Get(id);
    }

    /// <summary>The child stops late pickup after a month. That month is still charged.</summary>
    [HttpPost("{id:int}/extended-day/stop")]
    public async Task<ActionResult<ChildDetails>> StopExtendedDay(int id, StopExtendedDayRequest request)
    {
        var child = await db.Children.Include(c => c.ExtendedDays).FirstOrDefaultAsync(c => c.Id == id);
        if (child is null)
        {
            return NotFound();
        }

        // The period that includes the chosen month ends with it.
        var last = SchoolYear.FirstOfMonth(request.LastMonth);
        var open = child.ExtendedDays.FirstOrDefault(e => e.FromMonth <= last && e.ToMonth >= last);
        if (open is null)
        {
            ModelState.AddModelError(nameof(request.LastMonth), "אין לילד יציאה מאוחרת בחודש הזה.");
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        open!.ToMonth = last;
        await db.SaveChangesAsync();
        return await Get(id);
    }

    /// <summary>
    /// Records that the child was picked up late. The fine is calculated now, by
    /// the kindergarten's hours that day, the child's tier and the settings, and
    /// stored with the record.
    /// </summary>
    [HttpPost("{id:int}/late-pickups")]
    public async Task<ActionResult<ChildDetails>> RecordLatePickup(int id, RecordLatePickupRequest request)
    {
        var child = await db.Children
            .Include(c => c.ExtendedDays).ThenInclude(e => e.LatePickupOption)
            .Include(c => c.LatePickups)
            .FirstOrDefaultAsync(c => c.Id == id);
        if (child is null)
        {
            return NotFound();
        }

        var pickupYear = await years.ForDateAsync(request.PickupDate);
        var day = (await catalog.HoursAsync(child.KindergartenId, pickupYear.Id))
            .FirstOrDefault(h => h.DayOfWeek == (byte)request.PickupDate.DayOfWeek);
        if (day is null)
        {
            ModelState.AddModelError(nameof(request.PickupDate), "הגן סגור ביום הזה.");
        }

        if (request.PickupDate < child.StartDate || (child.EndDate is DateOnly end && request.PickupDate > end))
        {
            ModelState.AddModelError(nameof(request.PickupDate), "הילד לא היה רשום לגן בתאריך הזה.");
        }

        if (child.LatePickups.Any(l => l.PickupDate == request.PickupDate))
        {
            ModelState.AddModelError(nameof(request.PickupDate), "כבר נרשם איחור לילד בתאריך הזה.");
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        int? tierMinutes = child.ExtendedDays
            .FirstOrDefault(e => ToPeriod(e).Covers(request.PickupDate))?.LatePickupOption.MinutesAfterClose;
        var billingSettings = await settings.GetBillingSettingsAsync(request.PickupDate, child.KindergartenId);
        var check = LatePickupRules.Check(LatePickupCatalog.ToDomain(day!), tierMinutes, request.PickedUpAt, billingSettings);
        if (check.MinutesLate == 0)
        {
            return ValidationProblem(detail: $"האיסוף בזמן: הילד היה צריך להיאסף עד {check.ExpectedBy:HH:mm}.");
        }

        child.LatePickups.Add(new LatePickup
        {
            PickupDate = request.PickupDate,
            PickedUpAt = request.PickedUpAt,
            ExpectedBy = check.ExpectedBy,
            MinutesLate = (short)check.MinutesLate,
            FineAmount = check.Fine,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
        });
        await db.SaveChangesAsync();
        return await Get(id);
    }

    [HttpDelete("{id:int}/late-pickups/{latePickupId:int}")]
    public async Task<ActionResult<ChildDetails>> DeleteLatePickup(int id, int latePickupId)
    {
        var latePickup = await db.LatePickups.FirstOrDefaultAsync(l => l.Id == latePickupId && l.ChildId == id);
        if (latePickup is null)
        {
            return NotFound();
        }

        db.LatePickups.Remove(latePickup);
        await db.SaveChangesAsync();
        return await Get(id);
    }

    /// <summary>Whether a tier is active and offered in the kindergarten in the year (its own, or the defaults).</summary>
    private async Task<bool> IsOfferedAsync(int optionId, int kindergartenId, int schoolYearId) =>
        (await catalog.OptionsForAsync(kindergartenId, schoolYearId)).Options.Any(o => o.Id == optionId);

    internal static LatePickupOptionInfo ToInfo(LatePickupOption o, TimeOnly? closeTime) =>
        new(o.Id, o.KindergartenId, o.Name, o.MinutesAfterClose, o.MonthlyPrice, closeTime?.AddMinutes(o.MinutesAfterClose));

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

    /// <summary>What is still missing to complete a registration, in words.</summary>
    private static string Missing(ChildSchoolYear r) => string.Join(" ו", new[]
    {
        r.DepositPaidDate is null ? "תשלום מקדמה" : null,
        r.Form?.IsSigned == true ? null : "טופס רישום חתום",
    }.OfType<string>());

    /// <summary>The child's registration for the school year that contains the date. Null until the renewal is approved.</summary>
    /// <summary>For a child leaving from June on: until when the family pays, by the contract.</summary>
    private async Task<NoRefundInfo?> NoRefundAsync(Child child)
    {
        if (child.EndDate is not DateOnly end)
        {
            return null;
        }

        BillingSettings billing;
        try
        {
            billing = await settings.GetBillingSettingsAsync(end, child.KindergartenId);
        }
        catch (SchoolYearNotOpenException)
        {
            return null;
        }

        bool exempt = RegistrationIn(child, end)?.NoRefundExempt == true;
        var billedIfNotExempt = BillingCalculator.BilledEndDate(end, false, billing);
        if (billedIfNotExempt == end)
        {
            return null;   // leaving before June: nothing to say
        }

        return new NoRefundInfo(new DateOnly(SchoolYear.AugustOf(end).Year, billing.NoRefundFromMonth, 1), exempt,
            exempt ? end : billedIfNotExempt!.Value);
    }

    private static ChildSchoolYear? RegistrationIn(Child child, DateOnly date) =>
        child.Registrations.FirstOrDefault(p => p.SchoolYear.StartYear == SchoolYear.StartYearOf(date));

    /// <summary>The child's dates and late pickup. The deposit is set by the caller, for the year being charged.</summary>
    private static Enrollment ToEnrollment(Child child) =>
        new(child.StartDate, child.EndDate, child.AdaptationHours, 0m, child.ExtendedDays.Select(ToPeriod).ToList());

    private static ExtendedDayPeriod ToPeriod(ChildExtendedDay e) =>
        new(e.FromMonth, e.ToMonth, e.LatePickupOption.MonthlyPrice, e.LatePickupOption.Name);

    private static PricingAgreement ToDomain(ChildSchoolYear p) =>
        new(p.BasePrice, Enum.Parse<DiscountType>(p.DiscountType), p.DiscountValue, p.AugustAmountOverride);

    private static string? Mask(string? nationalId) =>
        nationalId is null ? null : new string('*', 6) + nationalId[^3..];
}
