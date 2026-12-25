using KindergartenManager.Api.Contracts;
using KindergartenManager.Api.Data;
using KindergartenManager.Domain.Registrations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KindergartenManager.Api.Controllers;

/// <summary>
/// The registration form of each school year: a general one, and optionally a
/// kindergarten's own. Written with fields such as {{שם הילד}}.
/// Later (stage 5) only managers may change it.
/// </summary>
[ApiController]
[Route("api/form-templates")]
public class FormTemplatesController(AppDbContext db) : ControllerBase
{
    /// <summary>The kindergarten's own form, or else the general one of the year.</summary>
    [HttpGet]
    public async Task<ActionResult<FormTemplateInfo>> Get(int schoolYearId, int? kindergartenId)
    {
        var own = await Find(schoolYearId, kindergartenId);
        var shown = own ?? (kindergartenId is null ? null : await Find(schoolYearId, null));
        return new FormTemplateInfo(schoolYearId, kindergartenId, shown?.Title ?? "", shown?.Body ?? "",
            own is not null, FormTemplate.Fields);
    }

    [HttpPut]
    public async Task<ActionResult<FormTemplateInfo>> Save(SaveFormTemplateRequest request)
    {
        if (!await db.SchoolYears.AnyAsync(y => y.Id == request.SchoolYearId))
        {
            return ValidationProblem(detail: "שנת הלימודים לא קיימת.");
        }

        var unknown = FormTemplate.UnknownFields(request.Title + "\n" + request.Body);
        if (unknown.Count > 0)
        {
            return ValidationProblem(detail: $"שדות לא מוכרים: {string.Join(", ", unknown.Select(f => "{{" + f + "}}"))}. " +
                                             "בחרו שדה מהרשימה שמעל הטופס.");
        }

        var template = await Find(request.SchoolYearId, request.KindergartenId);
        if (template is null)
        {
            template = new FormTemplateRecord { SchoolYearId = request.SchoolYearId, KindergartenId = request.KindergartenId };
            db.FormTemplates.Add(template);
        }

        template.Title = request.Title.Trim();
        template.Body = request.Body.Replace("\r\n", "\n").TrimEnd();
        template.UpdatedAt = DateTime.Now;
        await db.SaveChangesAsync();
        return await Get(request.SchoolYearId, request.KindergartenId);
    }

    /// <summary>Removes a kindergarten's own form: the general form of the year is used again.</summary>
    [HttpDelete]
    public async Task<ActionResult<FormTemplateInfo>> DeleteOwn(int schoolYearId, int kindergartenId)
    {
        var own = await Find(schoolYearId, kindergartenId);
        if (own is not null)
        {
            db.FormTemplates.Remove(own);
            await db.SaveChangesAsync();
        }

        return await Get(schoolYearId, kindergartenId);
    }

    private Task<FormTemplateRecord?> Find(int schoolYearId, int? kindergartenId) =>
        db.FormTemplates.AsTracking().FirstOrDefaultAsync(t => t.SchoolYearId == schoolYearId && t.KindergartenId == kindergartenId);
}
