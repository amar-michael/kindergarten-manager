using KindergartenManager.Api.Contracts;
using KindergartenManager.Api.Data;
using KindergartenManager.Api.Services;
using KindergartenManager.Domain.Registrations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KindergartenManager.Api.Controllers;

/// <summary>
/// Inquiries: parents interested in a kindergarten. The stages: new, a visit is set
/// (the parents get a reminder the day before), visited, the form is sent, the form
/// came back, and the child was registered; or not relevant, at any stage.
/// Later (stage 5) only managers may call it.
/// </summary>
[ApiController]
[Route("api/inquiries")]
public class InquiriesController(AppDbContext db, FormsController formsController) : ControllerBase
{
    /// <summary>The inquiries, newest first. By default without closed ones (registered or not relevant).</summary>
    [HttpGet]
    public async Task<IReadOnlyList<InquiryInfo>> GetAll(int? kindergartenId, int? schoolYearId, bool includeClosed = false)
    {
        var list = await Query()
            .Where(i => (kindergartenId == null || i.KindergartenId == kindergartenId)
                        && (schoolYearId == null || i.SchoolYearId == schoolYearId)
                        && (includeClosed || (i.Status != "Converted" && i.Status != "NotRelevant")))
            .OrderByDescending(i => i.CreatedAt)
            .ToListAsync();
        return list.Select(ToInfo).ToList();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<InquiryInfo>> Get(int id)
    {
        var i = await Query().FirstOrDefaultAsync(i => i.Id == id);
        return i is null ? NotFound() : ToInfo(i);
    }

    [HttpPost]
    public async Task<ActionResult<InquiryInfo>> Create(SaveInquiryRequest request)
    {
        var inquiry = new Inquiry();
        if (await Validate(request) is { } problem)
        {
            return problem;
        }

        Copy(request, inquiry);
        db.Inquiries.Add(inquiry);
        await db.SaveChangesAsync();
        return CreatedAtAction(nameof(Get), new { id = inquiry.Id }, (await Get(inquiry.Id)).Value);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<InquiryInfo>> Update(int id, SaveInquiryRequest request)
    {
        var inquiry = await db.Inquiries.AsTracking().FirstOrDefaultAsync(i => i.Id == id);
        if (inquiry is null)
        {
            return NotFound();
        }

        if (await Validate(request) is { } problem)
        {
            return problem;
        }

        Copy(request, inquiry);
        await db.SaveChangesAsync();
        return await Get(id);
    }

    /// <summary>A visit is set. The parents get an email reminder the day before (if there is an email).</summary>
    [HttpPost("{id:int}/visit")]
    public Task<ActionResult<InquiryInfo>> ScheduleVisit(int id, ScheduleVisitRequest request) =>
        Change(id, i =>
        {
            if (request.VisitAt < DateTime.Now.AddMinutes(-5))
            {
                return "מועד הביקור כבר עבר.";
            }

            i.VisitAt = request.VisitAt;
            i.VisitReminderSentAt = null;   // a new time: a new reminder
            if (i.Status is "New" or "Visited")
            {
                i.Status = nameof(InquiryStatus.VisitScheduled);
            }

            return null;
        });

    [HttpPost("{id:int}/visited")]
    public Task<ActionResult<InquiryInfo>> Visited(int id) =>
        Change(id, i =>
        {
            if (i.Status is "New" or "VisitScheduled")
            {
                i.Status = nameof(InquiryStatus.Visited);
            }

            return null;
        });

    [HttpPost("{id:int}/not-relevant")]
    public Task<ActionResult<InquiryInfo>> NotRelevant(int id) =>
        Change(id, i =>
        {
            if (i.Status == "Converted")
            {
                return "הילד כבר נרשם. מבטלים את ההרשמה בדף רישום ומקומות.";
            }

            i.Status = nameof(InquiryStatus.NotRelevant);
            if (i.Form is not null)
            {
                i.Form.TokenHash = null;   // the link stops working
            }

            return null;
        });

    /// <summary>A closed inquiry is opened again, at the stage it reached.</summary>
    [HttpPost("{id:int}/reopen")]
    public Task<ActionResult<InquiryInfo>> Reopen(int id) =>
        Change(id, i =>
        {
            if (i.Status == "NotRelevant")
            {
                i.Status = (i.Form?.IsSigned == true ? InquiryStatus.FormReturned
                    : i.Form?.SentAt is not null ? InquiryStatus.FormSent
                    : i.VisitAt is not null ? InquiryStatus.VisitScheduled
                    : InquiryStatus.New).ToString();
            }

            return null;
        });

    /// <summary>Makes the inquiry's registration form (if there is none yet) and sends it to the parents.</summary>
    [HttpPost("{id:int}/form/send")]
    public async Task<ActionResult<SendFormResult>> SendForm(int id, SendFormRequest request)
    {
        var inquiry = await db.Inquiries.AsTracking().Include(i => i.Form).FirstOrDefaultAsync(i => i.Id == id);
        if (inquiry is null)
        {
            return NotFound();
        }

        if (inquiry.Status is "Converted" or "NotRelevant")
        {
            return ValidationProblem(detail: "הפנייה סגורה.");
        }

        if (inquiry.Form is null)
        {
            inquiry.Form = new RegistrationForm();
            await db.SaveChangesAsync();
        }

        formsController.ControllerContext = ControllerContext;   // the same request
        return await formsController.Send(inquiry.Form.Id, request);
    }

    private async Task<ActionResult<InquiryInfo>> Change(int id, Func<Inquiry, string?> change)
    {
        var inquiry = await db.Inquiries.AsTracking().Include(i => i.Form).FirstOrDefaultAsync(i => i.Id == id);
        if (inquiry is null)
        {
            return NotFound();
        }

        if (change(inquiry) is string problem)
        {
            return ValidationProblem(detail: problem);
        }

        await db.SaveChangesAsync();
        return await Get(id);
    }

    private async Task<ActionResult?> Validate(SaveInquiryRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Phone) && string.IsNullOrWhiteSpace(request.Email))
        {
            ModelState.AddModelError(nameof(request.Phone), "יש למלא טלפון או מייל.");
        }
        else if (!string.IsNullOrWhiteSpace(request.Phone) && !FormDetails.IsPhone(request.Phone))
        {
            ModelState.AddModelError(nameof(request.Phone), "מספר הטלפון לא תקין.");
        }

        if (request.KindergartenId <= 0)
        {
            ModelState.AddModelError(nameof(request.KindergartenId), "יש לבחור גן.");
        }
        else if (!await db.Kindergartens.AnyAsync(k => k.Id == request.KindergartenId && k.IsActive))
        {
            ModelState.AddModelError(nameof(request.KindergartenId), "הגן לא קיים.");
        }

        var year = await db.SchoolYears.FindAsync(request.SchoolYearId);
        if (year is null)
        {
            ModelState.AddModelError(nameof(request.SchoolYearId), "שנת הלימודים לא קיימת.");
        }
        else if (request.DesiredStartDate is not DateOnly start)
        {
            ModelState.AddModelError(nameof(request.DesiredStartDate), "יש למלא מתי רוצים להתחיל.");
        }
        else
        {
            // The start must be in the school year chosen: 1 September to 31 August.
            var (first, last) = RegistrationService.Dates(year);
            if (start < first || start > last)
            {
                ModelState.AddModelError(nameof(request.DesiredStartDate),
                    $"התאריך צריך להיות בשנת {year.Name}: בין {first:dd/MM/yyyy} ל-{last:dd/MM/yyyy}.");
            }
        }

        return ModelState.IsValid ? null : ValidationProblem(ModelState);
    }

    private static void Copy(SaveInquiryRequest r, Inquiry i)
    {
        static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
        i.KindergartenId = r.KindergartenId;
        i.SchoolYearId = r.SchoolYearId;
        i.ParentName = r.ParentName.Trim();
        i.Phone = Clean(r.Phone);
        i.Email = Clean(r.Email);
        i.ChildName = Clean(r.ChildName);
        i.ChildBirthDate = r.ChildBirthDate;
        i.DesiredStartDate = r.DesiredStartDate;
        i.Source = Clean(r.Source);
        i.Notes = Clean(r.Notes);
    }

    private IQueryable<Inquiry> Query() =>
        db.Inquiries.AsNoTracking()
            .Include(i => i.Kindergarten).Include(i => i.SchoolYear)
            .Include(i => i.Form)
            .Include(i => i.Registration);

    private static InquiryInfo ToInfo(Inquiry i) =>
        new(i.Id, i.KindergartenId, i.Kindergarten.Name, i.Kindergarten.ThemeColor, i.SchoolYearId, i.SchoolYear.Name,
            i.ParentName, i.Phone, i.Email, i.ChildName, i.ChildBirthDate, i.DesiredStartDate, i.Source, i.Notes,
            Enum.Parse<InquiryStatus>(i.Status), i.VisitAt, i.VisitReminderSentAt, i.CreatedAt,
            i.Form?.Id, FormsController.StateOf(i.Form), FormsController.NeedsReview(i.Form),
            i.Registration?.ChildId, i.Registration is null ? null : RegistrationService.StatusOf(i.Registration),
            WhatsApp.Link(i.Phone, VisitReminderText(i) ?? $"שלום {i.ParentName}, כאן {i.Kindergarten.Name}. "),
            VisitReminderText(i) is string reminder ? WhatsApp.Link(i.Phone, reminder) : null);

    private static readonly string[] DayNames = ["ראשון", "שני", "שלישי", "רביעי", "חמישי", "שישי", "שבת"];

    /// <summary>The reminder of a visit that is still ahead; null if there is none.</summary>
    private static string? VisitReminderText(Inquiry i) =>
        i.VisitAt is DateTime at && at > DateTime.Now
            ? $"שלום {i.ParentName}, תזכורת: קבענו ביקור ב{i.Kindergarten.Name} ביום {DayNames[(int)at.DayOfWeek]} {at:dd/MM} בשעה {at:HH:mm}"
              + (string.IsNullOrWhiteSpace(i.Kindergarten.Address) ? "" : $", בכתובת {i.Kindergarten.Address}") + ". מחכים לכם!"
            : null;
}
