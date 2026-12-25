using KindergartenManager.Api.Contracts;
using KindergartenManager.Api.Data;
using KindergartenManager.Api.Services;
using KindergartenManager.Domain.People;
using KindergartenManager.Domain.Registrations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace KindergartenManager.Api.Controllers;

/// <summary>
/// The page parents open from the email, without logging in: the personal code in the
/// link is the only key, so it shows only that one form, and works only until the link
/// expires. The parents fill in the details, read the form filled with them, and sign.
/// Requests are limited per address against guessing.
/// </summary>
[ApiController]
[Route("api/public/sign/{token}")]
[EnableRateLimiting("public")]
public class PublicSignController(AppDbContext db, RegistrationForms forms) : ControllerBase
{
    private const string NotValid = "הקישור לא תקין או שפג תוקפו. אפשר לבקש מהגן קישור חדש.";

    [HttpGet]
    public async Task<ActionResult<PublicFormInfo>> Get(string token)
    {
        var form = await FindAsync(token);
        return form is null ? NotFound(new { detail = NotValid }) : await ToInfoAsync(form);
    }

    /// <summary>The parents filled in the details: the form is filled with them, to read before signing.</summary>
    [HttpPost("details")]
    public async Task<ActionResult<PublicFormInfo>> SubmitDetails(string token, FormDetails details)
    {
        var form = await FindAsync(token);
        if (form is null)
        {
            return NotFound(new { detail = NotValid });
        }

        if (form.IsSigned)
        {
            return ValidationProblem(detail: "הטופס כבר נחתם. תודה!");
        }

        foreach (var (field, message) in details.Problems(SchoolYears.Today))
        {
            ModelState.AddModelError(field, message);
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        await forms.SubmitDetailsAsync(form, details);
        await db.SaveChangesAsync();
        return await ToInfoAsync(form);
    }

    [HttpPost]
    public async Task<ActionResult<PublicFormInfo>> Sign(string token, SignFormRequest request)
    {
        var form = await FindAsync(token);
        if (form is null)
        {
            return NotFound(new { detail = NotValid });
        }

        if (form.IsSigned)
        {
            return ValidationProblem(detail: "הטופס כבר נחתם. תודה!");
        }

        if (form.DetailsSubmittedAt is null || form.Content is null)
        {
            return ValidationProblem(detail: "יש למלא קודם את הפרטים.");
        }

        if (request.ContentHash is not null && request.ContentHash != RegistrationForms.Hash(form.Title + "\n" + form.Content))
        {
            return Conflict(new { detail = "הטופס עודכן מאז שנפתח. קראו אותו שוב לפני החתימה.", form = await ToInfoAsync(form) });
        }

        if (!request.Agree)
        {
            ModelState.AddModelError(nameof(request.Agree), "יש לאשר שקראתם את הטופס ואתם מסכימים לו.");
        }

        if (!NationalId.IsValid(request.SignerNationalId))
        {
            ModelState.AddModelError(nameof(request.SignerNationalId), "מספר הזהות לא תקין.");
        }

        byte[]? signature = PngFromDataUrl(request.Signature);
        if (signature is null)
        {
            ModelState.AddModelError(nameof(request.Signature), "יש לחתום במסגרת החתימה.");
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        form.SignMethod = "Digital";
        form.SignedAt = DateTime.Now;
        form.SignerName = request.SignerName.Trim();
        form.SignerNationalId = NationalId.Normalize(request.SignerNationalId);
        form.SignatureImage = signature;
        await forms.StampOperatorAsync(form);
        form.SignerIp = HttpContext.Connection.RemoteIpAddress?.ToString();
        string agent = Request.Headers.UserAgent.ToString();
        form.SignerUserAgent = agent.Length > 400 ? agent[..400] : agent;
        form.ContentHash = RegistrationForms.Hash(form.Title + "\n" + form.Content);

        if (form.Inquiry is { Status: not "Converted" } inquiry)
        {
            inquiry.Status = nameof(InquiryStatus.FormReturned);
        }

        if (form.Registration is { } r)
        {
            await forms.CompleteIfReadyAsync(r);
        }

        await db.SaveChangesAsync();
        return await ToInfoAsync(form);
    }

    private async Task<PublicFormInfo> ToInfoAsync(RegistrationForm f)
    {
        var (kindergarten, year) = RegistrationForms.PlaceOf(f);
        var op = await forms.OperatorOfAsync(f);
        return new PublicFormInfo(f.Title ?? "טופס רישום", f.DetailsSubmittedAt is null ? null : f.Content,
            kindergarten.Name, kindergarten.ThemeColor, year.Name, RegistrationForms.DetailsOf(f),
            f.DetailsSubmittedAt is not null, f.IsSigned, f.SignedAt,
            f.Content is null ? null : RegistrationForms.Hash(f.Title + "\n" + f.Content),
            f.Amended, op.Name, op.Signature is byte[] png ? "data:image/png;base64," + Convert.ToBase64String(png) : null);
    }

    /// <summary>The form of a valid, unexpired link, of a child or an inquiry that is still open.</summary>
    private async Task<RegistrationForm?> FindAsync(string token)
    {
        if (token.Length is < 20 or > 100)
        {
            return null;
        }

        var form = await forms.LoadByTokenHashAsync(RegistrationForms.Hash(token));
        bool open = form?.Registration is { } r
            ? RegistrationService.StatusOf(r) is RegistrationStatus.Pending or RegistrationStatus.Registered or RegistrationStatus.Waitlist
            : form?.Inquiry is { Status: not "NotRelevant" };
        return form is not null && open && form.TokenExpiresAt >= DateTime.Now ? form : null;
    }

    /// <summary>The PNG picture inside "data:image/png;base64,...", or null if it is not a PNG.</summary>
    internal static byte[]? PngFromDataUrl(string dataUrl)
    {
        const string prefix = "data:image/png;base64,";
        if (!dataUrl.StartsWith(prefix, StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            byte[] png = Convert.FromBase64String(dataUrl[prefix.Length..]);
            return png is [0x89, 0x50, 0x4E, 0x47, ..] && png.Length < 300_000 ? png : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
