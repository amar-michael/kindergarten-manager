using KindergartenManager.Api.Contracts;
using KindergartenManager.Api.Data;
using KindergartenManager.Api.Services;
using KindergartenManager.Domain.Billing;
using KindergartenManager.Domain.Calendar;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KindergartenManager.Api.Controllers;

/// <summary>
/// The holiday calendar of each school year: holidays, camp days and special days.
/// A general calendar, and a kindergarten can have its own. Approving sends it to the parents.
/// </summary>
[ApiController]
[Route("api/calendars")]
public class CalendarsController(AppDbContext db, Calendars calendars) : ControllerBase
{
    /// <summary>The calendar of a year: for a kindergarten its own, or else the general one.</summary>
    [HttpGet]
    public async Task<ActionResult<CalendarInfo>> Get(int schoolYearId, int? kindergartenId)
    {
        if (await db.SchoolYears.FindAsync(schoolYearId) is null)
        {
            return NotFound();
        }

        var c = kindergartenId is int k ? await calendars.ForKindergartenAsync(schoolYearId, k) : await calendars.FindAsync(schoolYearId, null);
        return await ToInfoAsync(c, schoolYearId, kindergartenId);
    }

    /// <summary>
    /// The Hebrew date of each day from one date to another (at most a year), and the Jewish
    /// holidays, Israeli national days and international days on them.
    /// </summary>
    [HttpGet("days")]
    public ActionResult<IReadOnlyList<CalendarDayInfo>> Days(DateOnly from, DateOnly to)
    {
        if (to < from || to.DayNumber - from.DayNumber > 400)
        {
            return BadRequest("טווח תאריכים לא תקין.");
        }

        var special = HebrewDates.Between(from, to).ToLookup(s => s.Date);
        var days = new List<CalendarDayInfo>();
        for (var d = from; d <= to; d = d.AddDays(1))
        {
            var h = HebrewDates.Of(d);
            days.Add(new CalendarDayInfo(d, h.DayText, h.MonthName, h.ToString(),
                special[d].Select(s => new SpecialDayInfo(s.Name, s.Kind.ToString())).ToList()));
        }

        return days;
    }

    /// <summary>Adds a day or days. In a kindergarten without its own calendar, first gives it one (a copy of the general one).</summary>
    [HttpPost("events")]
    public async Task<ActionResult<CalendarInfo>> AddEvent(int schoolYearId, int? kindergartenId, SaveCalendarEventRequest request)
    {
        var year = await db.SchoolYears.FindAsync(schoolYearId);
        if (year is null)
        {
            return NotFound();
        }

        Validate(request, year);
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var c = await OwnAsync(schoolYearId, kindergartenId);
        c.Events.Add(Apply(new CalendarEvent(), request));
        await db.SaveChangesAsync();
        return await Get(schoolYearId, kindergartenId);
    }

    [HttpPut("events/{id:int}")]
    public async Task<ActionResult<CalendarInfo>> UpdateEvent(int id, SaveCalendarEventRequest request)
    {
        var e = await db.CalendarEvents.AsTracking().Include(x => x.Calendar).ThenInclude(c => c.SchoolYear).FirstOrDefaultAsync(x => x.Id == id);
        if (e is null)
        {
            return NotFound();
        }

        Validate(request, e.Calendar.SchoolYear);
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        Apply(e, request);
        await db.SaveChangesAsync();
        return await Get(e.Calendar.SchoolYearId, e.Calendar.KindergartenId);
    }

    [HttpDelete("events/{id:int}")]
    public async Task<ActionResult<CalendarInfo>> DeleteEvent(int id)
    {
        var e = await db.CalendarEvents.AsTracking().Include(x => x.Calendar).FirstOrDefaultAsync(x => x.Id == id);
        if (e is null)
        {
            return NotFound();
        }

        db.CalendarEvents.Remove(e);
        await db.SaveChangesAsync();
        return await Get(e.Calendar.SchoolYearId, e.Calendar.KindergartenId);
    }

    /// <summary>Gives the kindergarten its own calendar: a copy of the general one, to change.</summary>
    [HttpPost("own")]
    public async Task<ActionResult<CalendarInfo>> MakeOwn(int schoolYearId, int kindergartenId)
    {
        await OwnAsync(schoolYearId, kindergartenId);
        await db.SaveChangesAsync();
        return await Get(schoolYearId, kindergartenId);
    }

    /// <summary>The kindergarten goes back to the general calendar; its own is deleted.</summary>
    [HttpDelete("own")]
    public async Task<ActionResult<CalendarInfo>> DeleteOwn(int schoolYearId, int kindergartenId)
    {
        if (await calendars.FindAsync(schoolYearId, kindergartenId, track: true) is { } own)
        {
            db.Calendars.Remove(own);
            await db.SaveChangesAsync();
        }

        return await Get(schoolYearId, kindergartenId);
    }

    /// <summary>The calendar as a designed PDF: for a kindergarten with its name, colour and working days.</summary>
    [HttpGet("pdf")]
    public async Task<IActionResult> Pdf(int schoolYearId, int? kindergartenId)
    {
        var c = kindergartenId is int k ? await calendars.ForKindergartenAsync(schoolYearId, k) : await calendars.FindAsync(schoolYearId, null);
        if (c is null)
        {
            return NotFound();
        }

        var kindergarten = kindergartenId is int id ? await db.Kindergartens.FindAsync(id) : null;
        return File(await calendars.PdfAsync(c, kindergarten), "application/pdf", Calendars.FileName(c, kindergarten));
    }

    /// <summary>Who gets the calendar, with a WhatsApp link per parent (the dates as text).</summary>
    [HttpGet("recipients")]
    public async Task<ActionResult<CalendarRecipients>> Recipients(int schoolYearId, int? kindergartenId)
    {
        var c = await calendars.FindAsync(schoolYearId, kindergartenId);
        if (c is null)
        {
            return NotFound();
        }

        var gans = (await calendars.KindergartensOfAsync(c)).ToDictionary(k => k.Id);
        var families = (await calendars.RecipientsAsync(c)).Select(r =>
        {
            var k = gans[r.KindergartenId];
            string text = Calendars.Text(c, k);
            return new CalendarFamilyInfo(r.FamilyId, r.FamilyName, k.Name, string.Join(", ", r.Children),
                r.Parents.Select(p => new CalendarParentInfo($"{p.FirstName} {p.LastName}", p.Email, p.Phone,
                    WhatsApp.Link(p.Phone, $"שלום {p.FirstName},\n{text}"))).ToList());
        }).ToList();
        return new CalendarRecipients(Calendars.Text(c, c.Kindergarten), families);
    }

    /// <summary>The manager checked the calendar: approve it and email it to the parents.</summary>
    [HttpPost("approve")]
    public async Task<ActionResult<ApproveCalendarResult>> Approve(int schoolYearId, int? kindergartenId)
    {
        var c = await calendars.FindAsync(schoolYearId, kindergartenId, track: true);
        if (c is null || c.Events.Count == 0)
        {
            return ValidationProblem(detail: "הלוח ריק. מוסיפים חופשות וימי קייטנה לפני האישור.");
        }

        int withoutEmail = (await calendars.RecipientsAsync(c)).Count(r => r.Parents.All(p => string.IsNullOrWhiteSpace(p.Email)));
        int sent = await calendars.ApproveAndSendAsync(c);
        await db.SaveChangesAsync();
        return new ApproveCalendarResult(sent, withoutEmail, (await Get(schoolYearId, kindergartenId)).Value!);
    }

    // ---- Helpers ----

    /// <summary>The calendar of exactly this place, made if missing. A kindergarten's new calendar starts as a copy of the general one.</summary>
    private async Task<Calendar> OwnAsync(int schoolYearId, int? kindergartenId)
    {
        if (await calendars.FindAsync(schoolYearId, kindergartenId, track: true) is { } c)
        {
            return c;
        }

        c = new Calendar { SchoolYearId = schoolYearId, KindergartenId = kindergartenId };
        if (kindergartenId is not null && await calendars.FindAsync(schoolYearId, null) is { } general)
        {
            c.Events.AddRange(general.Events.Select(e => new CalendarEvent
            {
                Kind = e.Kind, Title = e.Title, FromDate = e.FromDate, ToDate = e.ToDate, Notes = e.Notes,
            }));
        }

        db.Calendars.Add(c);
        return c;
    }

    private void Validate(SaveCalendarEventRequest r, SchoolYearRecord year)
    {
        if (!Enum.TryParse<CalendarEventKind>(r.Kind, out _))
        {
            ModelState.AddModelError(nameof(r.Kind), "סוג לא מוכר.");
        }

        var first = SchoolYear.FirstMonth(year.StartYear);
        var last = SchoolYear.LastMonth(year.StartYear).AddMonths(1).AddDays(-1);
        var to = r.ToDate ?? r.FromDate;
        if (r.FromDate < first || to > last)
        {
            ModelState.AddModelError(nameof(r.FromDate), $"התאריכים צריכים להיות בשנת הלימודים {year.Name} ({first:dd/MM/yyyy} עד {last:dd/MM/yyyy}).");
        }
        else if (to < r.FromDate)
        {
            ModelState.AddModelError(nameof(r.ToDate), "תאריך הסיום לפני תאריך ההתחלה.");
        }
    }

    private static CalendarEvent Apply(CalendarEvent e, SaveCalendarEventRequest r)
    {
        e.Kind = r.Kind;
        e.Title = r.Title.Trim();
        e.FromDate = r.FromDate;
        e.ToDate = r.ToDate ?? r.FromDate;
        e.Notes = string.IsNullOrWhiteSpace(r.Notes) ? null : r.Notes.Trim();
        return e;
    }

    private async Task<CalendarInfo> ToInfoAsync(Calendar? c, int schoolYearId, int? kindergartenId)
    {
        if (c is null)
        {
            return new CalendarInfo(null, schoolYearId, null, false, [], null, false, null, 0, [], 0);
        }

        var gans = await calendars.KindergartensOfAsync(c);
        int families = (await calendars.RecipientsAsync(c)).Count;
        return new CalendarInfo(c.Id, c.SchoolYearId, c.KindergartenId, kindergartenId is not null && c.KindergartenId == kindergartenId,
            c.Events.OrderBy(e => e.FromDate).Select(e => new CalendarEventInfo(e.Id, e.Kind, e.Title, e.FromDate, e.ToDate, e.Notes)).ToList(),
            c.ApprovedAt, Calendars.ChangedSinceApproval(c), c.SentAt, c.SentCount, gans.Select(k => k.Name).ToList(), families);
    }
}
