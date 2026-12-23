using KindergartenManager.Api.Contracts;
using KindergartenManager.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KindergartenManager.Api.Controllers;

[ApiController]
[Route("api/families")]
public class FamiliesController(AppDbContext db) : ControllerBase
{
    /// <summary>Active families, for choosing a family when adding a child.</summary>
    [HttpGet]
    public async Task<IReadOnlyList<FamilySummary>> GetAll() =>
        await db.Families
            .Where(f => f.IsActive)
            .OrderBy(f => f.FamilyName)
            .Select(f => new FamilySummary(f.Id, f.FamilyName))
            .ToListAsync();
}
