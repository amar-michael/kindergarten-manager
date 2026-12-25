using KindergartenManager.Api.Contracts;
using KindergartenManager.Api.Data;
using KindergartenManager.Api.Services;
using KindergartenManager.Domain.Registrations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KindergartenManager.Api.Controllers;

/// <summary>
/// Registration forms, for the manager: sending to the parents, uploading a signed copy,
/// seeing what was filled in and signed, and approving the details.
/// Later (stage 5) only the general manager and this kindergarten's manager may call it.
/// </summary>
[ApiController]
[Route("api")]
public class FormsController(AppDbContext db, RegistrationForms forms, EmailSender email) : ControllerBase
{
    private const long MaxFileBytes = 10 * 1024 * 1024;

    [HttpGet("forms/{id:int}")]
    public async Task<ActionResult<FormInfo>> Get(int id)
    {
        var f = await forms.LoadAsync(id);
        return f is null ? NotFound() : await ToInfoAsync(f);
    }

    /// <summary>The form of a child's registration for a year, if one was made.</summary>
    [HttpGet("registrations/{registrationId:int}/form")]
    public async Task<ActionResult<FormInfo>> GetForRegistration(int registrationId)
    {
        int? id = await db.RegistrationForms.Where(f => f.ChildSchoolYearId == registrationId).Select(f => (int?)f.Id).FirstOrDefaultAsync();
        return id is int formId ? await Get(formId) : NotFound();
    }

    /// <summary>Makes the form of a child's registration (if there is none yet) and sends it to the parents.</summary>
    [HttpPost("registrations/{registrationId:int}/form/send")]
    public async Task<ActionResult<SendFormResult>> SendForRegistration(int registrationId, SendFormRequest request)
    {
        var r = await db.ChildSchoolYears.AsTracking().Include(r => r.Form).FirstOrDefaultAsync(r => r.Id == registrationId);
        if (r is null)
        {
            return NotFound();
        }

        if (RegistrationService.StatusOf(r) != RegistrationStatus.Pending)
        {
            return ValidationProblem(detail: "שולחים טופס רישום רק לילד שקיבל מקום וממתין להשלמת הרישום.");
        }

        if (r.Form is null)
        {
            r.Form = new RegistrationForm();
            await db.SaveChangesAsync();
        }

        return await Send(r.Form.Id, request);
    }

    /// <summary>Sends the form to the parents. Sending again makes a new link; the old one stops working.</summary>
    [HttpPost("forms/{id:int}/send")]
    public async Task<ActionResult<SendFormResult>> Send(int id, SendFormRequest request)
    {
        var f = await forms.LoadAsync(id);
        if (f is null)
        {
            return NotFound();
        }

        if (f.Registration is { } r && RegistrationService.StatusOf(r) is RegistrationStatus.Cancelled)
        {
            return ValidationProblem(detail: "ההרשמה בוטלה.");
        }

        var (link, to, expires) = await forms.SendAsync(f, request.Email);
        await db.SaveChangesAsync();
        return new SendFormResult(link, to, expires, email.Mode != "Smtp", await ToInfoAsync(f));
    }

    /// <summary>A signed copy (PDF or a picture) is uploaded: the form counts as signed.</summary>
    [HttpPost("forms/{id:int}/upload")]
    [RequestSizeLimit(MaxFileBytes + 64 * 1024)]
    public async Task<ActionResult<FormInfo>> Upload(int id, IFormFile file)
    {
        var f = await forms.LoadAsync(id);
        if (f is null)
        {
            return NotFound();
        }

        if (file.Length is 0 or > MaxFileBytes)
        {
            return ValidationProblem(detail: "הקובץ ריק או גדול מ-10MB.");
        }

        using var memory = new MemoryStream();
        await file.CopyToAsync(memory);
        byte[] data = memory.ToArray();
        string? contentType = KindOf(data);
        if (contentType is null)
        {
            return ValidationProblem(detail: "אפשר להעלות רק PDF או תמונה (JPG, PNG).");
        }

        f.FileName = Path.GetFileName(file.FileName);
        f.FileContentType = contentType;
        f.FileData = data;
        f.TokenHash = null;   // a link sent before stops working
        if (f.SignMethod is null or "Paper")
        {
            f.SignMethod = "Upload";
            f.SignedAt = DateTime.Now;
            await forms.StampOperatorAsync(f);
        }

        if (f.Inquiry is { Status: not "Converted" } inquiry)
        {
            inquiry.Status = nameof(InquiryStatus.FormReturned);
        }

        if (f.Registration is { } r)
        {
            await forms.CompleteIfReadyAsync(r);
        }

        await db.SaveChangesAsync();
        return await ToInfoAsync(f);
    }

    /// <summary>The uploaded signed copy.</summary>
    [HttpGet("forms/{id:int}/file")]
    public async Task<IActionResult> File(int id)
    {
        var form = await db.RegistrationForms.AsNoTracking().FirstOrDefaultAsync(f => f.Id == id);
        return form?.FileData is null ? NotFound() : File(form.FileData, form.FileContentType!, form.FileName);
    }

    /// <summary>
    /// The manager approves the details. For a registration they update the child and the
    /// parents; for an inquiry the family, the child and the registration are created.
    /// </summary>
    [HttpPost("forms/{id:int}/apply")]
    public async Task<ActionResult<FormInfo>> Apply(int id, ApplyDetailsRequest request)
    {
        var f = await forms.LoadAsync(id);
        if (f is null)
        {
            return NotFound();
        }

        if (f.Inquiry is { Status: "Converted" } && f.Registration is null)
        {
            return ValidationProblem(detail: "הפנייה כבר נקלטה.");
        }

        await forms.ApplyAsync(f, request.Details, request.StartDate);
        await db.SaveChangesAsync();
        return await Get(id);
    }

    /// <summary>Fills an unsigned form again with the up-to-date prices, hours and terms.</summary>
    [HttpPost("forms/{id:int}/refresh")]
    public async Task<ActionResult<FormInfo>> Refresh(int id)
    {
        var f = await forms.LoadAsync(id);
        if (f is null)
        {
            return NotFound();
        }

        await forms.RefreshAsync(f);
        await db.SaveChangesAsync();
        return await ToInfoAsync(f);
    }

    /// <summary>Terms for this child only. On an unsigned form the text is filled again with them.</summary>
    [HttpPut("forms/{id:int}/personal-terms")]
    public async Task<ActionResult<FormInfo>> SetPersonalTerms(int id, PersonalTermsRequest request)
    {
        var f = await forms.LoadAsync(id);
        if (f is null)
        {
            return NotFound();
        }

        if (f.IsSigned)
        {
            return ValidationProblem(detail: "הטופס כבר נחתם. תנאים חדשים נשלחים בטופס מתוקן לחתימה.");
        }

        f.PersonalTerms = string.IsNullOrWhiteSpace(request.PersonalTerms) ? null : request.PersonalTerms.Trim();
        await forms.RefreshAsync(f);
        await db.SaveChangesAsync();
        return await ToInfoAsync(f);
    }

    /// <summary>
    /// The signed form's terms changed: a corrected form, with the same details, is sent to the
    /// parents to sign again. The signed form is kept as history.
    /// </summary>
    [HttpPost("forms/{id:int}/amend")]
    public async Task<ActionResult<SendFormResult>> Amend(int id, AmendFormRequest request)
    {
        var f = await forms.LoadAsync(id);
        if (f is null)
        {
            return NotFound();
        }

        if (f.Registration is { } r && RegistrationService.StatusOf(r) is RegistrationStatus.Cancelled)
        {
            return ValidationProblem(detail: "ההרשמה בוטלה.");
        }

        var amended = await forms.AmendAsync(f, request.PersonalTerms);
        return await Send(amended.Id, new SendFormRequest { Email = request.Email });
    }

    /// <summary>The content type by the file's first bytes, not by its name: PDF, PNG or JPEG only.</summary>
    private static string? KindOf(byte[] data) => data switch
    {
        [0x25, 0x50, 0x44, 0x46, ..] => "application/pdf",              // %PDF
        [0x89, 0x50, 0x4E, 0x47, ..] => "image/png",
        [0xFF, 0xD8, 0xFF, ..] => "image/jpeg",
        _ => null,
    };

    public static FormState StateOf(RegistrationForm? f) =>
        f is null ? FormState.NotSent
        : f.IsSigned ? FormState.Signed
        : f.DetailsSubmittedAt is not null ? FormState.Filled
        : f.SentAt is not null ? FormState.Sent
        : FormState.NotSent;

    /// <summary>The parents filled in details that the manager did not approve yet.</summary>
    public static bool NeedsReview(RegistrationForm? f) =>
        f is not null && f.DetailsAppliedAt is null && (f.DetailsSubmittedAt is not null || f.SignMethod == "Upload");

    /// <summary>
    /// The form as a PDF. current=false: as saved (and signed). current=true: filled again
    /// with today's details, e.g. after a change of kindergarten or discount.
    /// </summary>
    [HttpGet("forms/{id:int}/pdf")]
    public async Task<IActionResult> Pdf(int id, bool current = false)
    {
        var f = await forms.LoadAsync(id);
        if (f is null)
        {
            return NotFound();
        }

        return await forms.PdfAsync(f, current) is { } pdf
            ? File(pdf.File, "application/pdf", pdf.Name)
            : ValidationProblem(detail: "אין עדיין טופס רישום לשנה הזו. כותבים אותו בדף ההגדרות.");
    }

    private async Task<FormInfo> ToInfoAsync(RegistrationForm f)
    {
        var newer = f.IsSigned || f.Content is not null ? await forms.NewerTextAsync(f) : null;
        var history = await forms.HistoryAsync(f.Id);
        // A replaced form belongs to the child (or inquiry) of the form that replaced it.
        var owner = f.ReplacedAt is null ? f : await forms.CurrentOfAsync(f);
        var (kindergarten, year) = RegistrationForms.PlaceOf(owner);
        var r = owner.Registration;
        bool? intact = f.ContentHash is null ? null : f.ContentHash == RegistrationForms.Hash(f.Title + "\n" + f.Content);
        var details = f.DetailsSubmittedAt is not null || f.DetailsAppliedAt is not null ? RegistrationForms.DetailsOf(f) : null;
        var (first, last) = RegistrationService.Dates(year);
        var op = await forms.OperatorOfAsync(f);
        return new FormInfo(f.Id, owner.ChildSchoolYearId, owner.InquiryId, r?.ChildId,
            r is not null ? $"{r.Child.FirstName} {r.Child.LastName}" : owner.Inquiry!.ParentName,
            kindergarten.Name, kindergarten.ThemeColor, year.Name, StateOf(f),
            f.Title, f.Content, f.SentAt, f.SentTo, f.TokenHash is null ? null : f.TokenExpiresAt,
            f.SignMethod, f.SignedAt, f.SignerName,
            f.SignerNationalId is string id ? RegistrationForms.Hide(id) : null,
            f.SignatureImage is byte[] png ? "data:image/png;base64," + Convert.ToBase64String(png) : null,
            f.SignerIp, intact, f.FileName,
            details, f.DetailsSubmittedAt, f.DetailsAppliedAt,
            r is null || f.ReplacedAt is not null ? null : RegistrationForms.CurrentDetails(r.Child, hideIds: true),
            f.ReplacedAt is null && NeedsReview(f),
            RegistrationForms.DetailsOf(f).Parents.Select(p => p.Email).FirstOrDefault(e => !string.IsNullOrWhiteSpace(e)),
            owner.Inquiry?.DesiredStartDate, first, last,
            f.PersonalTerms, newer is not null, newer is { } n ? RegistrationForms.ChangedLines(f.Content, n.Content) : [],
            f.ReplacedAt, f.ReplacedByFormId,
            history.Select(h => new FormHistoryItem(h.Id, h.SignedAt, h.SignMethod, h.ReplacedAt)).ToList(),
            op.Name, op.Signature is byte[] opPng ? "data:image/png;base64," + Convert.ToBase64String(opPng) : null);
    }
}
