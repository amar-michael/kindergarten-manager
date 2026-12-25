using KindergartenManager.Api.Contracts;
using KindergartenManager.Api.Data;
using KindergartenManager.Domain.People;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KindergartenManager.Api.Controllers;

/// <summary>
/// The operator of all the kindergartens: name, ID number and signature, for the
/// contracts. A kindergarten can still have its own name (in its contract details).
/// </summary>
[ApiController]
[Route("api/operator")]
public class OperatorController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<OperatorInfoDto> Get() => ToInfo(await db.OperatorProfile.FirstOrDefaultAsync() ?? new OperatorProfile());

    [HttpPut]
    public async Task<ActionResult<OperatorInfoDto>> Save(SaveOperatorRequest request)
    {
        string? id = string.IsNullOrWhiteSpace(request.NationalId) ? null : request.NationalId.Trim();
        if (id is not null && !NationalId.IsValid(id))
        {
            ModelState.AddModelError(nameof(request.NationalId), "מספר הזהות לא תקין.");
        }

        byte[]? signature = null;
        if (!string.IsNullOrEmpty(request.Signature))
        {
            signature = PublicSignController.PngFromDataUrl(request.Signature);
            if (signature is null)
            {
                ModelState.AddModelError(nameof(request.Signature), "החתימה לא תקינה. חותמים שוב.");
            }
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var profile = await db.OperatorProfile.AsTracking().FirstOrDefaultAsync();
        if (profile is null)
        {
            db.OperatorProfile.Add(profile = new OperatorProfile());
        }

        profile.Name = string.IsNullOrWhiteSpace(request.Name) ? null : request.Name.Trim();
        profile.NationalId = id is null ? null : NationalId.Normalize(id);
        if (request.Signature is not null)
        {
            profile.SignatureImage = signature;
            profile.SignatureUpdatedAt = signature is null ? null : DateTime.Now;
        }

        await db.SaveChangesAsync();
        return ToInfo(profile);
    }

    private static OperatorInfoDto ToInfo(OperatorProfile p) => new(p.Name, p.NationalId,
        p.SignatureImage is byte[] png ? "data:image/png;base64," + Convert.ToBase64String(png) : null, p.SignatureUpdatedAt);
}
