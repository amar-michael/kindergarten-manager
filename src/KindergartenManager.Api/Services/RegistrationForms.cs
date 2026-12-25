using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KindergartenManager.Api.Data;
using KindergartenManager.Domain.Billing;
using KindergartenManager.Domain.People;
using KindergartenManager.Domain.Registrations;
using Microsoft.EntityFrameworkCore;

namespace KindergartenManager.Api.Services;

/// <summary>Raised when what the user asked for cannot be done; the message is shown as is.</summary>
public class FormRuleException(string message) : Exception(message);

/// <summary>
/// The registration form, which is the contract with the parents. It belongs to a
/// child's registration for a school year, or to an inquiry before the child exists.
/// The parents fill in the details and sign through a personal link; the manager
/// approves the details, and then they are put in the system.
/// </summary>
public class RegistrationForms(AppDbContext db, LatePickupCatalog catalog, RegistrationService registrations,
    SettingsReader settings, SchoolYears years, EmailSender email, IConfiguration config, Calendars calendars, PdfDocuments pdf)
{
    private static readonly CultureInfo Hebrew = CultureInfo.GetCultureInfo("he-IL");
    private static readonly string[] DayLetters = ["א׳", "ב׳", "ג׳", "ד׳", "ה׳", "ו׳", "ש׳"];
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>What the form is filled with: the kindergarten, the year, the price, and the details.</summary>
    private sealed record Context(Kindergarten Kindergarten, SchoolYearRecord Year, DateOnly StartDate,
        decimal BasePrice, DiscountType DiscountType, decimal DiscountValue, decimal Deposit,
        string? TierName, decimal TierPrice, FormDetails Details, string? PersonalTerms);

    // ---- Loading ----

    /// <summary>A form with everything around it: the registration (child, family, late pickup) or the inquiry.</summary>
    public async Task<RegistrationForm?> LoadAsync(int formId) => await Marked(await Forms().FirstOrDefaultAsync(f => f.Id == formId));

    public async Task<RegistrationForm?> LoadByTokenHashAsync(string hash) => await Marked(await Forms().FirstOrDefaultAsync(f => f.TokenHash == hash));

    private async Task<RegistrationForm?> Marked(RegistrationForm? f)
    {
        if (f is not null)
        {
            f.Amended = await db.RegistrationForms.AnyAsync(o => o.ReplacedByFormId == f.Id);
        }

        return f;
    }

    private IQueryable<RegistrationForm> Forms() =>
        db.RegistrationForms.AsTracking()
            .Include(f => f.Inquiry).ThenInclude(i => i!.Kindergarten)
            .Include(f => f.Inquiry).ThenInclude(i => i!.SchoolYear)
            .Include(f => f.Registration).ThenInclude(r => r!.SchoolYear)
            .Include(f => f.Registration).ThenInclude(r => r!.Child).ThenInclude(c => c.Kindergarten)
            .Include(f => f.Registration).ThenInclude(r => r!.Child).ThenInclude(c => c.Family).ThenInclude(f => f.Parents)
            .Include(f => f.Registration).ThenInclude(r => r!.Child).ThenInclude(c => c.ExtendedDays).ThenInclude(e => e.LatePickupOption)
            .Include(f => f.Registration).ThenInclude(r => r!.Child).ThenInclude(c => c.Pickups)
            .AsSplitQuery();

    /// <summary>The kindergarten and the year of a form.</summary>
    public static (Kindergarten Kindergarten, SchoolYearRecord Year) PlaceOf(RegistrationForm f) =>
        f.Registration is { } r ? (r.Child.Kindergarten, r.SchoolYear) : (f.Inquiry!.Kindergarten, f.Inquiry.SchoolYear);

    // ---- The details ----

    /// <summary>The details the parents filled in; or, before that, what the system already knows, to fill in for them.</summary>
    public static FormDetails DetailsOf(RegistrationForm f) =>
        f.Details is not null ? JsonSerializer.Deserialize<FormDetails>(f.Details, Json)!
        : f.Registration is { } r ? CurrentDetails(r.Child, hideIds: true)
        : FromInquiry(f.Inquiry!);

    /// <summary>The child's and the parents' details in the system. ID numbers can be hidden ("•••••0174").</summary>
    public static FormDetails CurrentDetails(Child child, bool hideIds)
    {
        string? Id(string? id) => id is null ? null : hideIds ? Hide(id) : id;
        return new FormDetails(
            new FormChild(child.FirstName, child.LastName, Id(child.NationalId), child.BirthDate, child.Notes)
            {
                HealthFund = child.HealthFund,
                PhotoConsent = child.PhotoConsent,
            },
            child.Family.Parents.OrderByDescending(p => p.IsPrimaryContact).ThenBy(p => p.Id).Take(2)
                .Select(p => new FormParent(p.FirstName, p.LastName, Id(p.NationalId), p.Phone, p.Email)).ToList())
        {
            Address = child.Family.Address,
            Pickups = child.Pickups.OrderBy(p => p.SortOrder).Select(p => new FormPickup(p.Name, p.Relation, p.Phone)).ToList(),
        };
    }

    public static string Hide(string nationalId) => new string('•', 5) + nationalId[^4..];

    private static FormDetails FromInquiry(Inquiry i)
    {
        string[] names = i.ParentName.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        string lastName = names.Length > 1 ? names[1] : "";
        return new FormDetails(
            new FormChild(i.ChildName ?? "", lastName, null, i.ChildBirthDate, null),
            [new FormParent(names.FirstOrDefault() ?? "", lastName, null, i.Phone, i.Email)]);
    }

    /// <summary>
    /// The parents filled in the details: they are kept, and the form text is filled with
    /// them, for the parents to read before signing.
    /// </summary>
    public async Task SubmitDetailsAsync(RegistrationForm f, FormDetails details)
    {
        f.Details = JsonSerializer.Serialize(Trimmed(details), Json);
        f.DetailsSubmittedAt = DateTime.Now;
        var filled = await FillAsync(f) ?? throw new FormRuleException("אין טופס רישום לשנה הזו. פנו לגן.");
        f.Title = filled.Title;
        f.Content = filled.Content;
        f.ContentFilledAt = DateTime.Now;
    }

    private static FormDetails Trimmed(FormDetails d) => new(
        new FormChild(d.Child.FirstName.Trim(), d.Child.LastName.Trim(), Clean(d.Child.NationalId), d.Child.BirthDate, Clean(d.Child.Notes))
        {
            HealthFund = Clean(d.Child.HealthFund),
            PhotoConsent = d.Child.PhotoConsent,
        },
        d.Parents.Take(2).Select(p => new FormParent(p.FirstName.Trim(), p.LastName.Trim(), Clean(p.NationalId), Clean(p.Phone), Clean(p.Email))).ToList())
    {
        Address = Clean(d.Address),
        Pickups = d.Pickups.Take(FormDetails.MaxPickups).Select(p => new FormPickup(p.Name.Trim(), Clean(p.Relation), p.Phone.Trim())).ToList(),
    };

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    /// <summary>An ID number for the system: a hidden one ("•••••0174") keeps the existing number.</summary>
    private static string? ResolveId(string? submitted, string? existing) =>
        submitted is null ? existing : FormDetails.IsHidden(submitted) ? existing : NationalId.Normalize(submitted);

    // ---- Filling the form ----

    /// <summary>The kindergarten's own form for the year, or else the general one.</summary>
    public async Task<FormTemplateRecord?> TemplateForAsync(int schoolYearId, int kindergartenId) =>
        await db.FormTemplates.AsNoTracking()
            .Where(t => t.SchoolYearId == schoolYearId && (t.KindergartenId == kindergartenId || t.KindergartenId == null))
            .OrderByDescending(t => t.KindergartenId)   // the kindergarten's own first (NULL sorts last)
            .FirstOrDefaultAsync();

    /// <summary>
    /// The form of the year filled with the details, as of a date (for "today's date"; default today).
    /// Null if the year has no form.
    /// </summary>
    public async Task<(string Title, string Content)?> FillAsync(RegistrationForm f, DateOnly? asOf = null)
    {
        var context = await ContextAsync(f);
        var template = await TemplateForAsync(context.Year.Id, context.Kindergarten.Id);
        if (template is null)
        {
            return null;
        }

        var values = await ValuesAsync(context, asOf ?? SchoolYears.Today);
        return (FormTemplate.Fill(template.Title, values), FormTemplate.Fill(template.Body, values));
    }

    private async Task<Context> ContextAsync(RegistrationForm f)
    {
        var details = DetailsOf(f);
        if (f.Registration is { } r)
        {
            // Hidden ID numbers are the ones in the system: the form shows them in full.
            var current = CurrentDetails(r.Child, hideIds: false);
            details = details with
            {
                Child = details.Child with { NationalId = ResolveId(details.Child.NationalId, current.Child.NationalId) },
                Parents = details.Parents.Select((p, i) => p with
                {
                    NationalId = ResolveId(p.NationalId, current.Parents.ElementAtOrDefault(i)?.NationalId),
                }).ToList(),
            };

            var first = SchoolYear.FirstMonth(r.SchoolYear.StartYear);
            var last = SchoolYear.LastMonth(r.SchoolYear.StartYear);
            var tier = r.Child.ExtendedDays.FirstOrDefault(e => e.FromMonth >= first && e.FromMonth <= last)?.LatePickupOption;
            return new Context(r.Child.Kindergarten, r.SchoolYear, r.Child.StartDate > first ? r.Child.StartDate : first,
                r.BasePrice, Enum.Parse<DiscountType>(r.DiscountType), r.DiscountValue, r.DepositAmount,
                tier?.Name, tier?.MonthlyPrice ?? 0m, details, f.PersonalTerms);
        }

        // An inquiry: the year's prices for the kindergarten, without a discount yet.
        var i = f.Inquiry!;
        var values = await settings.GetForYearAsync(i.SchoolYearId, i.KindergartenId);
        var yearStart = SchoolYear.FirstMonth(i.SchoolYear.StartYear);
        return new Context(i.Kindergarten, i.SchoolYear, i.DesiredStartDate is DateOnly d && d > yearStart ? d : yearStart,
            SettingsReader.Number(values, "Billing.BasePrice"), DiscountType.None, 0m, SettingsReader.Number(values, "Billing.Deposit"),
            null, 0m, details, f.PersonalTerms);
    }

    private async Task<IReadOnlyDictionary<string, string>> ValuesAsync(Context c, DateOnly today)
    {
        var child = c.Details.Child;
        var parents = c.Details.Parents;
        var pricing = new PricingAgreement(c.BasePrice, c.DiscountType, c.DiscountValue);
        var settingsValues = await settings.GetForYearAsync(c.Year.Id, c.Kindergarten.Id);
        decimal Setting(string key) => SettingsReader.Number(settingsValues, key);
        var op = await calendars.OperatorForAsync(c.Kindergarten);
        var (tiers, _) = await catalog.OptionsForAsync(c.Kindergarten.Id, c.Year.Id);
        var first = SchoolYear.FirstMonth(c.Year.StartYear);
        var last = SchoolYear.LastMonth(c.Year.StartYear);
        string Month(DateOnly d) => d.ToString("MMMM yyyy", Hebrew);
        return new Dictionary<string, string>
        {
            ["בריאות ואלרגיות"] = child.Notes ?? "אין",
            ["קופת חולים"] = child.HealthFund ?? "לא צוין",
            ["פרטי ההורים"] = string.Join("\n", parents.Select(p =>
                string.Join(", ", new[] { $"{p.FirstName} {p.LastName}".Trim(), p.NationalId is null ? null : $"ת״ז {p.NationalId}", p.Phone }
                    .Where(s => !string.IsNullOrEmpty(s))))),
            ["כתובת"] = c.Details.Address ?? "",
            ["מורשים לאיסוף"] = c.Details.Pickups.Count == 0 ? "ההורים בלבד"
                : string.Join(", ", c.Details.Pickups.Select(p => $"{p.Name}{(p.Relation is null ? "" : $" ({p.Relation})")} {p.Phone}")),
            ["אישור צילום"] = child.PhotoConsent switch { true => "מאשרים", false => "לא מאשרים", _ => "" },
            ["שם המפעילה"] = op.Name ?? "",
            ["מספר זהות המפעילה"] = op.NationalId ?? "",
            ["שנת ההתחלה"] = c.Year.StartYear.ToString(),
            ["שנת הסיום"] = (c.Year.StartYear + 1).ToString(),
            ["חודש ראשון"] = Month(first),
            ["חודש אחרון"] = Month(last),
            ["מחיר שעת הסתגלות"] = Money(Setting("Billing.AdaptationHourRate")),
            ["יום התחלה מאוחרת"] = Setting("Billing.LateStartDay").ToString("0"),
            ["מחיר יום קייטנה"] = Money(Setting("Billing.CampDayPrice")),
            ["אפשרויות יציאה מאוחרת"] = tiers.Count == 0 ? "אין"
                : string.Join(", ", tiers.OrderBy(t => t.MinutesAfterClose).Select(t => $"{t.Name}: {Money(t.MonthlyPrice)} לחודש")),
            ["קנס איחור"] = Money(Setting("Billing.LateFineAmount")),
            ["דקות חסד"] = Setting("Billing.LateFineGraceMinutes").ToString("0"),
            ["דקות לקנס"] = Setting("Billing.LateFineBlockMinutes").ToString("0"),
            ["תאריך ללא החזר"] = Setting("Billing.NoRefundFromMonth") is decimal m and >= 1 and <= 8
                ? new DateOnly(c.Year.StartYear + 1, (int)m, 1).ToString("d בMMMM yyyy", Hebrew)
                : "",
            ["תנאים אישיים"] = string.IsNullOrWhiteSpace(c.PersonalTerms) ? "אין" : c.PersonalTerms.Trim(),
            ["שם הילד"] = $"{child.FirstName} {child.LastName}".Trim(),
            ["מספר זהות הילד"] = child.NationalId ?? "",
            ["תאריך לידה"] = child.BirthDate?.ToString("dd/MM/yyyy") ?? "",
            ["שם המשפחה"] = child.LastName,
            ["שמות ההורים"] = string.Join(", ", parents.Select(p => $"{p.FirstName} {p.LastName}".Trim())),
            ["טלפון"] = parents.FirstOrDefault()?.Phone ?? "",
            ["מייל"] = parents.FirstOrDefault()?.Email ?? "",
            ["שם הגן"] = c.Kindergarten.Name,
            ["כתובת הגן"] = c.Kindergarten.Address ?? "",
            ["שנת הלימודים"] = c.Year.Name,
            ["תאריך התחלה"] = c.StartDate.ToString("dd/MM/yyyy"),
            ["שעות פעילות"] = HoursText(await catalog.HoursAsync(c.Kindergarten.Id, c.Year.Id)),
            ["מחיר חודשי"] = Money(c.BasePrice),
            ["הנחה"] = c.DiscountType switch
            {
                DiscountType.Percent => $"{c.DiscountValue.ToString("0.##", Hebrew)}%",
                DiscountType.Fixed => Money(c.DiscountValue),
                _ => "ללא",
            },
            ["מחיר אחרי הנחה"] = Money(pricing.MonthlyPrice),
            ["מקדמה"] = Money(c.Deposit),
            ["יציאה מאוחרת"] = c.TierName ?? "ללא",
            ["מחיר יציאה מאוחרת"] = Money(c.TierPrice),
            ["תאריך היום"] = today.ToString("dd/MM/yyyy"),
        };
    }

    /// <summary>"3,800 ₪"</summary>
    public static string Money(decimal amount) => $"{amount.ToString("#,0.##", Hebrew)} ₪";

    /// <summary>Opening hours in short, days with the same hours together: "א׳–ה׳ 07:30–16:00".</summary>
    public static string HoursText(IReadOnlyList<KindergartenDayHours> hours)
    {
        var parts = new List<string>();
        var days = hours.OrderBy(h => h.DayOfWeek).ToList();
        for (int i = 0; i < days.Count;)
        {
            int j = i;
            while (j + 1 < days.Count && days[j + 1].DayOfWeek == days[j].DayOfWeek + 1
                   && days[j + 1].OpenTime == days[i].OpenTime && days[j + 1].CloseTime == days[i].CloseTime)
            {
                j++;
            }

            string range = i == j ? DayLetters[days[i].DayOfWeek] : $"{DayLetters[days[i].DayOfWeek]}–{DayLetters[days[j].DayOfWeek]}";
            // Left-to-right isolate marks keep "07:30–16:00" in order inside right-to-left text.
            parts.Add($"{range} \u2066{days[i].OpenTime:HH\\:mm}–{days[i].CloseTime:HH\\:mm}\u2069");
            i = j + 1;
        }

        return string.Join(", ", parts);
    }

    // ---- Sending ----

    /// <summary>
    /// Emails the parents a personal link to fill in the details and sign. Sending again
    /// makes a new link; the old one stops working. Returns the link and the address.
    /// </summary>
    public async Task<(string Link, string To, DateTime Expires)> SendAsync(RegistrationForm f, string? otherEmail)
    {
        if (f.IsSigned)
        {
            throw new FormRuleException("הטופס כבר נחתם.");
        }

        var (kindergarten, year) = PlaceOf(f);
        var details = DetailsOf(f);
        var parent = details.Parents.FirstOrDefault();
        string? to = otherEmail ?? details.Parents.Select(p => p.Email).FirstOrDefault(e => !string.IsNullOrWhiteSpace(e));
        if (string.IsNullOrWhiteSpace(to))
        {
            throw new FormRuleException("אין כתובת מייל להורים. כותבים כתובת לשליחה.");
        }

        if (await TemplateForAsync(year.Id, kindergarten.Id) is not { } template)
        {
            throw new FormRuleException($"אין טופס רישום לשנת {year.Name}. כותבים אותו בדף ההגדרות.");
        }

        // The link works until the due date of the place, and at least two weeks.
        var minimum = SchoolYears.Today.AddDays(14);
        var due = f.Registration?.DepositDueDate;
        var expires = (due is DateOnly d && d > minimum ? d : minimum).ToDateTime(new TimeOnly(23, 59));

        string token = NewToken();
        string link = SigningLink(token);
        string childName = details.Child.FirstName;
        string title = FormTemplate.Fill(template.Title, new Dictionary<string, string> { ["שנת הלימודים"] = year.Name });
        // The holiday calendar goes with the form, if the manager already approved one.
        var calendar = await calendars.AttachmentForAsync(year.Id, kindergarten);
        await email.SendAsync(to, parent is null ? to : $"{parent.FirstName} {parent.LastName}",
            $"{title}{(string.IsNullOrEmpty(childName) ? "" : $" - {childName}")}",
            EmailHtml(kindergarten, year, childName, link, expires, calendar is not null),
            calendar is null ? null : [calendar]);

        // Saved by the caller, after sending: a failed email leaves the old link working.
        f.Title ??= title;
        f.SentAt = DateTime.Now;
        f.SentTo = to;
        f.TokenHash = Hash(token);
        f.TokenExpiresAt = expires;
        if (f.Inquiry is { } inquiry && inquiry.Status is "New" or "VisitScheduled" or "Visited")
        {
            inquiry.Status = nameof(InquiryStatus.FormSent);
        }

        return (link, to, expires);
    }

    private static string EmailHtml(Kindergarten kindergarten, SchoolYearRecord year, string childName, string link, DateTime expires, bool withCalendar)
    {
        string color = kindergarten.ThemeColor ?? "#A8873A";
        string E(string s) => System.Net.WebUtility.HtmlEncode(s);
        string of = string.IsNullOrEmpty(childName) ? "" : $" של {E(childName)}";
        return $"""
            <div dir="rtl" style="font-family: Arial, sans-serif; font-size: 16px; color: #333; max-width: 560px">
              <h2 style="color: {color}">{E(kindergarten.Name)}</h2>
              <p>שלום,</p>
              <p>מצורף טופס הרישום{of} לשנת הלימודים {E(year.Name)}.
                 בקישור ממלאים את פרטי הילד וההורים, קוראים את הטופס וחותמים. הטופס הוא ההסכם בינינו.</p>
              <p style="margin: 28px 0">
                <a href="{E(link)}" style="background: {color}; color: #fff; padding: 12px 24px; border-radius: 6px; text-decoration: none">
                  למילוי ולחתימה על הטופס</a>
              </p>
              {(withCalendar ? "<p>מצורף גם לוח החופשות של השנה.</p>" : "")}
              <p style="font-size: 13px; color: #777">הקישור אישי ותקף עד {expires:dd/MM/yyyy}. אין להעביר אותו לאחרים.</p>
            </div>
            """;
    }

    /// <summary>The parents of an inquiry get a reminder the day before the visit.</summary>
    public Task SendVisitReminderAsync(Inquiry i)
    {
        string color = i.Kindergarten.ThemeColor ?? "#A8873A";
        string E(string s) => System.Net.WebUtility.HtmlEncode(s);
        string html = $"""
            <div dir="rtl" style="font-family: Arial, sans-serif; font-size: 16px; color: #333; max-width: 560px">
              <h2 style="color: {color}">{E(i.Kindergarten.Name)}</h2>
              <p>שלום {E(i.ParentName)},</p>
              <p>מזכירים שקבענו ביקור בגן מחר, {i.VisitAt:dd/MM} בשעה {i.VisitAt:HH:mm}.</p>
              <p>כתובת: {E(i.Kindergarten.Address ?? "")}</p>
              <p>מחכים לכם!</p>
            </div>
            """;
        return email.SendAsync(i.Email!, i.ParentName, $"תזכורת: ביקור ב{i.Kindergarten.Name} מחר", html);
    }

    // ---- The personal link ----

    /// <summary>A new code for a signing link: random and impossible to guess. Only its hash is stored.</summary>
    public static string NewToken() => Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

    public static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    public string SigningLink(string token) => $"{(config["App:PublicBaseUrl"] ?? "http://localhost:4200").TrimEnd('/')}/sign/{token}";

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    // ---- Approving the details ----

    /// <summary>
    /// The manager approved the details (after correcting them if needed). For a registration,
    /// the child's and the parents' details are updated. For an inquiry, the family, the child
    /// and the registration are created: with a place it is held until the due date, and when
    /// the kindergarten is full the child goes on the waiting list. The caller saves.
    /// </summary>
    public async Task ApplyAsync(RegistrationForm f, FormDetails details, DateOnly? startDate)
    {
        var problems = details.Problems(SchoolYears.Today);
        if (problems.Count > 0)
        {
            throw new FormRuleException(problems[0].Message);
        }

        details = Trimmed(details);
        if (f.Registration is { } r)
        {
            await UpdateChildAsync(r.Child, details);
        }
        else
        {
            f.Registration = await CreateRegistrationAsync(f.Inquiry!, details, startDate);
            f.Inquiry!.Status = nameof(InquiryStatus.Converted);
        }

        f.Details = JsonSerializer.Serialize(details, Json);
        f.DetailsAppliedAt = DateTime.Now;
        await CompleteIfReadyAsync(f.Registration);
    }

    private async Task UpdateChildAsync(Child child, FormDetails d)
    {
        child.FirstName = d.Child.FirstName;
        child.LastName = d.Child.LastName;
        child.NationalId = await UniqueChildIdAsync(ResolveId(d.Child.NationalId, child.NationalId), child.Id);
        child.BirthDate = d.Child.BirthDate;
        child.Notes = d.Child.Notes;
        child.HealthFund = d.Child.HealthFund;
        child.PhotoConsent = d.Child.PhotoConsent;
        child.Family.Address = d.Address;
        child.Pickups.Clear();
        child.Pickups.AddRange(Pickups(d));

        var parents = child.Family.Parents.OrderByDescending(p => p.IsPrimaryContact).ThenBy(p => p.Id).ToList();
        for (int i = 0; i < d.Parents.Count; i++)
        {
            var given = d.Parents[i];
            var parent = parents.ElementAtOrDefault(i);
            if (parent is null)
            {
                parent = new Parent { IsPrimaryContact = false };
                child.Family.Parents.Add(parent);
            }

            parent.FirstName = given.FirstName;
            parent.LastName = given.LastName;
            parent.NationalId = ResolveId(given.NationalId, parent.NationalId);
            parent.Phone = given.Phone;
            parent.Email = given.Email;
        }
    }

    private static List<AuthorizedPickup> Pickups(FormDetails d) =>
        d.Pickups.Select((p, i) => new AuthorizedPickup { Name = p.Name, Relation = p.Relation, Phone = p.Phone, SortOrder = (byte)i }).ToList();

    private async Task<string?> UniqueChildIdAsync(string? nationalId, int? childId)
    {
        if (nationalId is not null && await db.Children.AnyAsync(c => c.NationalId == nationalId && c.Id != childId))
        {
            throw new FormRuleException("כבר יש במערכת ילד עם מספר הזהות הזה.");
        }

        return nationalId;
    }

    private async Task<ChildSchoolYear> CreateRegistrationAsync(Inquiry i, FormDetails d, DateOnly? startDate)
    {
        if (!await years.IsActiveAsync(i.KindergartenId, i.SchoolYearId))
        {
            throw new FormRuleException($"{i.Kindergarten.Name} לא פעיל בשנת {i.SchoolYear.Name}. מפעילים אותו בדף ההגדרות.");
        }

        var (first, last) = RegistrationService.Dates(i.SchoolYear);
        var start = startDate ?? i.DesiredStartDate ?? first;
        if (start < first || start > last)
        {
            throw new FormRuleException($"תאריך ההתחלה צריך להיות בשנת {i.SchoolYear.Name}.");
        }

        var values = await settings.GetForYearAsync(i.SchoolYearId, i.KindergartenId);
        var registration = new ChildSchoolYear
        {
            SchoolYearId = i.SchoolYearId,
            SchoolYear = i.SchoolYear,
            BasePrice = SettingsReader.Number(values, "Billing.BasePrice"),
            DepositAmount = SettingsReader.Number(values, "Billing.Deposit"),
        };
        if (await registrations.HasPlaceAsync(i.KindergartenId, i.SchoolYear, start, null))
        {
            registration.Status = nameof(RegistrationStatus.Pending);
            registration.DepositDueDate = await registrations.DueDateAsync(i.KindergartenId, i.SchoolYearId);
        }
        else
        {
            registration.Status = nameof(RegistrationStatus.Waitlist);
            registration.WaitlistOrder = await registrations.NextWaitlistOrderAsync(i.KindergartenId, i.SchoolYearId);
        }

        var family = new Family
        {
            FamilyName = d.Child.LastName,
            Address = d.Address,
            IsActive = true,
            Parents = d.Parents.Select((p, index) => new Parent
            {
                FirstName = p.FirstName, LastName = p.LastName, NationalId = ResolveId(p.NationalId, null),
                Phone = p.Phone, Email = p.Email, IsPrimaryContact = index == 0,
            }).ToList(),
        };
        var child = new Child
        {
            Family = family,
            KindergartenId = i.KindergartenId,
            Kindergarten = i.Kindergarten,
            FirstName = d.Child.FirstName,
            LastName = d.Child.LastName,
            NationalId = await UniqueChildIdAsync(ResolveId(d.Child.NationalId, null), null),
            BirthDate = d.Child.BirthDate,
            StartDate = start,
            Notes = d.Child.Notes,
            HealthFund = d.Child.HealthFund,
            PhotoConsent = d.Child.PhotoConsent,
            Pickups = Pickups(d),
            Registrations = [registration],
        };
        registration.Child = child;
        db.Children.Add(child);
        i.Registration = registration;
        return registration;
    }

    // ---- Up to date, and corrected forms ----

    /// <summary>
    /// Whether the form text is still what it would be today: the year's prices, hours and
    /// form, the child's discount, and the personal terms may have changed since it was filled.
    /// "Today's date" is taken as the day it was filled, so it alone does not count as a change.
    /// Returns the up-to-date text when it is different, or null when the form is up to date
    /// (or has no text yet: it is filled when the parents fill in the details).
    /// </summary>
    public async Task<(string Title, string Content)?> NewerTextAsync(RegistrationForm f)
    {
        if (f.Content is null || f.ReplacedAt is not null)
        {
            return null;
        }

        var filledOn = DateOnly.FromDateTime(f.ContentFilledAt ?? f.SignedAt ?? f.SentAt ?? DateTime.Now);
        var now = await FillAsync(f, filledOn);
        return now is { } n && (n.Title != f.Title || n.Content != f.Content) ? n : null;
    }

    // ---- The operator and the PDF ----

    /// <summary>The operator on the form: as kept when it was signed, or else the current one.</summary>
    public async Task<OperatorInfo> OperatorOfAsync(RegistrationForm f)
    {
        if (f.IsSigned && (f.OperatorName is not null || f.OperatorSignature is not null))
        {
            return new OperatorInfo(f.OperatorName, f.OperatorNationalId, f.OperatorSignature);
        }

        return await calendars.OperatorForAsync(PlaceOf(f).Kindergarten);
    }

    /// <summary>Keeps a copy of the operator's details and signature on a form that is being signed.</summary>
    public async Task StampOperatorAsync(RegistrationForm f)
    {
        var op = await calendars.OperatorForAsync(PlaceOf(f).Kindergarten);
        f.OperatorName = op.Name;
        f.OperatorNationalId = op.NationalId;
        f.OperatorSignature = op.Signature;
    }

    /// <summary>
    /// The form as a PDF. Saved: exactly as sent (and signed). Current: filled again with the
    /// details as they are now (price, discount, kindergarten...), to download or send again.
    /// Null if the form was not filled yet.
    /// </summary>
    public async Task<(byte[] File, string Name)?> PdfAsync(RegistrationForm f, bool current)
    {
        var (kindergarten, _) = PlaceOf(f);
        string? title = f.Title, content = f.Content, note = null, footer = null;
        if (current || content is null)
        {
            var filledOn = DateOnly.FromDateTime(f.ContentFilledAt ?? f.SignedAt ?? f.SentAt ?? DateTime.Now);
            if (await FillAsync(f, filledOn) is not { } now)
            {
                return null;
            }

            (title, content) = now;
            note = $"טופס מעודכן לפי הפרטים במערכת ב-{DateTime.Now:dd/MM/yyyy}. טרם נחתם.";
        }

        bool signed = f.IsSigned && !current;
        if (signed && f.SignMethod == "Digital")
        {
            footer = $"נחתם דיגיטלית ב-{f.SignedAt:dd/MM/yyyy HH:mm} · קוד אימות {f.ContentHash?[..12]}";
        }
        else if (signed)
        {
            note = "הטופס נחתם על נייר. העותק החתום (סריקה) שמור בכרטיס הילד.";
        }

        var op = await OperatorOfAsync(f);
        var file = pdf.Form(new PdfDocuments.FormDocument(title ?? "טופס רישום", FormTemplate.WithBlanks(content!), kindergarten.ThemeColor, note, footer,
            new PdfDocuments.Signature("חתימת ההורים", signed ? f.SignerName : null, signed && f.SignerNationalId is string id ? id : null,
                signed ? f.SignatureImage : null, signed ? f.SignedAt : null),
            new PdfDocuments.Signature("חתימת המפעילה", op.Name, null, op.Signature, signed ? f.SignedAt : null)));
        string name = string.Concat((title ?? "טופס רישום").Split(Path.GetInvalidFileNameChars())).Replace('·', '-');
        return (file, $"{name}{(current ? " (מעודכן)" : "")}.pdf");
    }

    /// <summary>The lines of the new text that are not in the old one: what changed, to show the manager.</summary>
    public static IReadOnlyList<string> ChangedLines(string? oldText, string newText)
    {
        var old = (oldText ?? "").Split('\n').Select(l => l.Trim()).ToHashSet();
        return newText.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && !old.Contains(l)).ToList();
    }

    /// <summary>
    /// Fills an unsigned form again with what is up to date. The parents' link keeps working
    /// and shows the new text. The caller saves.
    /// </summary>
    public async Task RefreshAsync(RegistrationForm f)
    {
        if (f.IsSigned)
        {
            throw new FormRuleException("הטופס כבר נחתם. כדי לשנות אותו שולחים טופס מתוקן לחתימה.");
        }

        if (f.Content is not null && await FillAsync(f) is { } filled)
        {
            f.Title = filled.Title;
            f.Content = filled.Content;
            f.ContentFilledAt = DateTime.Now;
        }
    }

    /// <summary>
    /// A signed form whose terms changed (for example a new discount) is replaced by a corrected
    /// one, filled with the same details and the new terms, for the parents to sign again. The
    /// signed form is kept as history. Saves (in steps, inside one transaction) and returns the new form.
    /// </summary>
    public async Task<RegistrationForm> AmendAsync(RegistrationForm old, string? personalTerms)
    {
        if (!old.IsSigned)
        {
            throw new FormRuleException("הטופס עוד לא נחתם: מעדכנים אותו במקום, בלי טופס מתוקן.");
        }

        if (old.ReplacedAt is not null)
        {
            throw new FormRuleException("הטופס הזה כבר הוחלף בטופס מתוקן.");
        }

        var registration = old.Registration;
        var inquiry = old.Inquiry;
        await using var transaction = await db.Database.BeginTransactionAsync();

        // 1. The old form stops being the current one (the database allows one form for each registration).
        old.ReplacedAt = DateTime.Now;
        old.ChildSchoolYearId = null;
        old.InquiryId = null;
        old.Registration = null;
        old.Inquiry = null;
        old.TokenHash = null;
        await db.SaveChangesAsync();

        // 2. The corrected form: the same details, ready for the parents to read and sign.
        var form = new RegistrationForm
        {
            Registration = registration,
            Inquiry = inquiry,
            Details = old.Details ?? JsonSerializer.Serialize(DetailsOf(old), Json),
            DetailsSubmittedAt = DateTime.Now,
            DetailsAppliedAt = old.DetailsAppliedAt,
            PersonalTerms = personalTerms is null ? old.PersonalTerms : (string.IsNullOrWhiteSpace(personalTerms) ? null : personalTerms.Trim()),
        };
        db.RegistrationForms.Add(form);
        var filled = await FillAsync(form) ?? throw new FormRuleException("אין טופס רישום לשנה הזו.");
        form.Title = filled.Title;
        form.Content = filled.Content;
        form.ContentFilledAt = DateTime.Now;
        await db.SaveChangesAsync();

        // 3. The history link.
        old.ReplacedByFormId = form.Id;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return form;
    }

    /// <summary>The current form, at the end of the chain of corrected forms that replaced this one.</summary>
    public async Task<RegistrationForm> CurrentOfAsync(RegistrationForm f)
    {
        var current = f;
        while (current.ReplacedByFormId is int next)
        {
            current = await LoadAsync(next) ?? throw new InvalidOperationException($"Form {next} is missing.");
        }

        return current;
    }

    /// <summary>The forms this one replaced, newest first.</summary>
    public async Task<IReadOnlyList<RegistrationForm>> HistoryAsync(int formId)
    {
        var history = new List<RegistrationForm>();
        int current = formId;
        while (await db.RegistrationForms.AsNoTracking().FirstOrDefaultAsync(f => f.ReplacedByFormId == current) is { } previous)
        {
            history.Add(previous);
            current = previous.Id;
        }

        return history;
    }

    // ---- Completing the registration ----

    /// <summary>
    /// A child completing the registration becomes registered once the deposit is paid
    /// and the form is signed. After the due date the place is no longer held, so it is
    /// given only if one is still free. Returns false if the registration is not complete.
    /// The caller saves.
    /// </summary>
    public async Task<bool> CompleteIfReadyAsync(ChildSchoolYear r)
    {
        if (RegistrationService.StatusOf(r) != RegistrationStatus.Pending
            || !Completion.IsComplete(r.DepositPaidDate is not null, r.Form?.IsSigned == true))
        {
            return false;
        }

        if (r.DepositDueDate < SchoolYears.Today
            && !await registrations.HasPlaceAsync(r.Child.KindergartenId, r.SchoolYear, r.Child.StartDate, r.Child.EndDate, r.ChildId))
        {
            return false;
        }

        r.Status = nameof(RegistrationStatus.Registered);
        r.DepositDueDate = null;   // nothing is held any more: the place is the child's
        return true;
    }
}

/// <summary>The stages of an inquiry.</summary>
public enum InquiryStatus { New, VisitScheduled, Visited, FormSent, FormReturned, Converted, NotRelevant }
