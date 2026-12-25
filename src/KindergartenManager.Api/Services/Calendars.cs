using System.Security.Cryptography;
using System.Text;
using KindergartenManager.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace KindergartenManager.Api.Services;

/// <summary>The operator's details for a kindergarten: its own, or the general ones.</summary>
public record OperatorInfo(string? Name, string? NationalId, byte[]? Signature);

/// <summary>
/// The holiday calendar of a school year: a general one, and a kindergarten can have its
/// own (like the registration form). When the manager approves it, it is emailed to the
/// parents as a PDF. It is also attached to the registration form email.
/// </summary>
public class Calendars(AppDbContext db, PdfDocuments pdf, EmailSender email, ILogger<Calendars> log)
{
    /// <summary>A family that gets the calendar.</summary>
    public record Recipient(int FamilyId, string FamilyName, int KindergartenId, IReadOnlyList<string> Children,
        IReadOnlyList<Parent> Parents);

    // ---- The operator ----

    /// <summary>
    /// The operator for a kindergarten: its own name and ID if set, otherwise the general
    /// ones. The general signature is used only with the general name.
    /// </summary>
    public async Task<OperatorInfo> OperatorForAsync(Kindergarten k)
    {
        var profile = await db.OperatorProfile.FirstOrDefaultAsync();
        bool own = !string.IsNullOrWhiteSpace(k.OperatorName) && k.OperatorName != profile?.Name;
        return new OperatorInfo(own ? k.OperatorName : profile?.Name, k.OperatorNationalId ?? profile?.NationalId,
            own ? null : profile?.SignatureImage);
    }

    // ---- Finding the calendar ----

    private IQueryable<Calendar> WithEvents(bool track) =>
        (track ? db.Calendars.AsTracking() : db.Calendars).Include(c => c.Events).Include(c => c.SchoolYear).Include(c => c.Kindergarten);

    /// <summary>The calendar of exactly this place: the general one (kindergarten null) or the kindergarten's own.</summary>
    public Task<Calendar?> FindAsync(int schoolYearId, int? kindergartenId, bool track = false) =>
        WithEvents(track).FirstOrDefaultAsync(c => c.SchoolYearId == schoolYearId && c.KindergartenId == kindergartenId);

    /// <summary>The calendar a kindergarten uses: its own, or else the general one.</summary>
    public async Task<Calendar?> ForKindergartenAsync(int schoolYearId, int kindergartenId) =>
        await FindAsync(schoolYearId, kindergartenId) ?? await FindAsync(schoolYearId, null);

    /// <summary>Tells whether the events changed since the calendar was approved.</summary>
    public static string HashOf(IEnumerable<CalendarEvent> events)
    {
        var text = string.Join("\n", events.OrderBy(e => e.FromDate).ThenBy(e => e.Title)
            .Select(e => $"{e.Kind}|{e.Title}|{e.FromDate:yyyy-MM-dd}|{e.ToDate:yyyy-MM-dd}|{e.Notes}"));
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }

    public static bool ChangedSinceApproval(Calendar c) => c.ApprovedAt is not null && c.ApprovedHash != HashOf(c.Events);

    /// <summary>The kindergartens that use this calendar in its year.</summary>
    public async Task<List<Kindergarten>> KindergartensOfAsync(Calendar c)
    {
        if (c.KindergartenId is int id)
        {
            return await db.Kindergartens.Where(k => k.Id == id).ToListAsync();
        }

        var withOwn = db.Calendars.Where(x => x.SchoolYearId == c.SchoolYearId && x.KindergartenId != null).Select(x => x.KindergartenId!.Value);
        var active = db.KindergartenSchoolYears.Where(a => a.SchoolYearId == c.SchoolYearId).Select(a => a.KindergartenId);
        return await db.Kindergartens.Where(k => active.Contains(k.Id) && !withOwn.Contains(k.Id)).OrderBy(k => k.Name).ToListAsync();
    }

    // ---- The PDF and the text ----

    public async Task<byte[]> PdfAsync(Calendar c, Kindergarten? kindergarten)
    {
        var workDays = kindergarten is null
            ? new HashSet<int> { 0, 1, 2, 3, 4 }
            : (await db.KindergartenHours.Where(h => h.KindergartenId == kindergarten.Id && h.SchoolYearId == c.SchoolYearId)
                .Select(h => (int)h.DayOfWeek).ToListAsync()).ToHashSet();
        if (workDays.Count == 0)
        {
            workDays = [0, 1, 2, 3, 4];
        }

        return pdf.Calendar(new PdfDocuments.CalendarDocument(
            kindergarten?.Name ?? "כל הגנים", kindergarten?.ThemeColor, c.SchoolYear.Name, c.SchoolYear.StartYear,
            c.Events.Select(e => new PdfDocuments.CalendarItem(e.Kind, e.Title, e.FromDate, e.ToDate, e.Notes)).ToList(),
            workDays));
    }

    public static string FileName(Calendar c, Kindergarten? k) => $"לוח חופשות {c.SchoolYear.Name}{(k is null ? "" : " - " + k.Name)}.pdf";

    /// <summary>The calendar as plain text, for a WhatsApp message (a file cannot be attached to a WhatsApp link).</summary>
    public static string Text(Calendar c, Kindergarten? k)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"לוח חופשות {(k is null ? "" : k.Name + " ")}לשנת הלימודים {c.SchoolYear.Name}:");
        foreach (var e in c.Events.OrderBy(e => e.FromDate))
        {
            string kind = e.Kind switch { "Camp" => " (קייטנה)", "Special" => "", _ => "" };
            sb.AppendLine($"• {PdfDocuments.DateRange(e.FromDate, e.ToDate)}: {e.Title}{kind}");
        }

        return sb.ToString().TrimEnd();
    }

    // ---- Sending ----

    /// <summary>The families of the children registered (or completing registration) in the calendar's kindergartens and year.</summary>
    public async Task<List<Recipient>> RecipientsAsync(Calendar c)
    {
        var gans = (await KindergartensOfAsync(c)).Select(k => k.Id).ToList();
        var children = await db.ChildSchoolYears
            .Where(r => r.SchoolYearId == c.SchoolYearId && (r.Status == "Registered" || r.Status == "Pending")
                        && gans.Contains(r.Child.KindergartenId))
            .Select(r => new { r.Child.FirstName, r.Child.KindergartenId, r.Child.FamilyId, r.Child.Family.FamilyName })
            .ToListAsync();
        var familyIds = children.Select(x => x.FamilyId).Distinct().ToList();
        var parents = await db.Parents.Where(p => familyIds.Contains(p.FamilyId)).ToListAsync();

        return children.GroupBy(x => x.FamilyId)
            .Select(g => new Recipient(g.Key, g.First().FamilyName, g.First().KindergartenId,
                g.Select(x => x.FirstName).ToList(),
                parents.Where(p => p.FamilyId == g.Key).OrderByDescending(p => p.IsPrimaryContact).ToList()))
            .OrderBy(r => r.FamilyName)
            .ToList();
    }

    /// <summary>
    /// The manager checked the calendar: it is marked approved and emailed to every family,
    /// to each parent with an address. Returns how many emails were sent.
    /// </summary>
    public async Task<int> ApproveAndSendAsync(Calendar c)
    {
        var recipients = await RecipientsAsync(c);
        var gans = (await KindergartensOfAsync(c)).ToDictionary(k => k.Id);
        var files = new Dictionary<int, byte[]>();
        int sent = 0;
        foreach (var r in recipients)
        {
            var k = gans[r.KindergartenId];
            if (!files.TryGetValue(k.Id, out var file))
            {
                files[k.Id] = file = await PdfAsync(c, k);
            }

            foreach (var p in r.Parents.Where(p => !string.IsNullOrWhiteSpace(p.Email)))
            {
                try
                {
                    await email.SendAsync(p.Email!, $"{p.FirstName} {p.LastName}", $"לוח החופשות של {k.Name} לשנת {c.SchoolYear.Name}",
                        EmailHtml(k, c, string.Join(", ", r.Children)), [new(FileName(c, k), file)]);
                    sent++;
                }
                catch (Exception e)
                {
                    log.LogWarning(e, "The calendar email to family {Family} failed", r.FamilyId);
                }
            }
        }

        c.ApprovedAt = DateTime.Now;
        c.ApprovedHash = HashOf(c.Events);
        c.SentAt = DateTime.Now;
        c.SentCount = sent;
        return sent;
    }

    /// <summary>The approved calendar of a kindergarten as a file, to attach to the registration form email; null if none.</summary>
    public async Task<EmailSender.Attachment?> AttachmentForAsync(int schoolYearId, Kindergarten k)
    {
        var c = await ForKindergartenAsync(schoolYearId, k.Id);
        return c is { ApprovedAt: not null } ? new EmailSender.Attachment(FileName(c, k), await PdfAsync(c, k)) : null;
    }

    private static string EmailHtml(Kindergarten k, Calendar c, string children)
    {
        string color = k.ThemeColor ?? "#A8873A";
        string E(string s) => System.Net.WebUtility.HtmlEncode(s);
        string rows = string.Concat(c.Events.OrderBy(e => e.FromDate).Select(e =>
            $"<tr><td style=\"padding:4px 8px;color:#555\">{E(PdfDocuments.DateRange(e.FromDate, e.ToDate))}</td><td style=\"padding:4px 8px\">{E(e.Title)}</td></tr>"));
        return $"""
            <div dir="rtl" style="font-family: Arial, sans-serif; font-size: 16px; color: #333; max-width: 600px">
              <h2 style="color: {color}">{E(k.Name)}</h2>
              <p>שלום,</p>
              <p>מצורף לוח החופשות לשנת הלימודים {E(c.SchoolYear.Name)}{(children.Length > 0 ? $" ({E(children)})" : "")}.</p>
              <table style="border-collapse: collapse; font-size: 14px">{rows}</table>
              <p style="font-size: 13px; color: #777; margin-top: 20px">הלוח המלא, עם ימי הקייטנה, בקובץ המצורף.</p>
            </div>
            """;
    }
}
