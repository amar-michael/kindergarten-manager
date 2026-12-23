using KindergartenManager.Api.Contracts;
using KindergartenManager.Api.Data;
using KindergartenManager.Api.Services;
using KindergartenManager.Domain.Billing;
using KindergartenManager.Domain.Travel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KindergartenManager.Api.Controllers;

[ApiController]
[Route("api/employees")]
public class EmployeesController(AppDbContext db, SettingsReader settings) : ControllerBase
{
    /// <summary>Active employees, optionally only those who work in one kindergarten.</summary>
    [HttpGet]
    public async Task<IReadOnlyList<EmployeeSummary>> GetAll(int? kindergartenId = null)
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.Today);
        var employees = await db.Employees
            .Where(e => e.IsActive)
            .Where(e => kindergartenId == null || e.Kindergartens.Any(k => k.KindergartenId == kindergartenId))
            .Include(e => e.Kindergartens).ThenInclude(k => k.Kindergarten)
            .AsNoTracking()
            .OrderBy(e => e.FirstName).ThenBy(e => e.LastName)
            .ToListAsync();

        return employees
            .Select(e => new EmployeeSummary(e.Id, e.FirstName, e.LastName,
                e.Kindergartens
                    .Where(k => k.ValidFrom <= today && (k.ValidTo == null || k.ValidTo >= today))
                    .Select(k => k.Kindergarten.Name).Distinct().Order().ToList()))
            .ToList();
    }

    /// <summary>
    /// The travel reimbursement for one month at one kindergarten, from the
    /// approved shifts. The report shows how the amount was chosen.
    /// </summary>
    [HttpGet("{id:int}/travel")]
    public async Task<ActionResult<TravelReport>> GetTravel(int id, int kindergartenId, DateOnly month)
    {
        month = SchoolYear.FirstOfMonth(month);
        DateOnly nextMonth = month.AddMonths(1);

        if (!await db.Employees.AnyAsync(e => e.Id == id))
        {
            return NotFound();
        }

        var fares = await db.EmployeeKindergartens
            .Where(k => k.EmployeeId == id && k.KindergartenId == kindergartenId
                        && k.ValidFrom <= month && (k.ValidTo == null || k.ValidTo >= month))
            .OrderByDescending(k => k.ValidFrom)
            .FirstOrDefaultAsync();
        if (fares is null)
        {
            return NotFound($"Employee {id} has no fares for kindergarten {kindergartenId} in {month:yyyy-MM}.");
        }

        DateTime from = month.ToDateTime(TimeOnly.MinValue);
        DateTime to = nextMonth.ToDateTime(TimeOnly.MinValue);
        var shiftStarts = await db.WorkShifts
            .Where(s => s.EmployeeId == id && s.KindergartenId == kindergartenId && s.Status == "Approved"
                        && s.StartTime >= from && s.StartTime < to)
            .Select(s => s.StartTime)
            .ToListAsync();

        decimal dailyCap = SettingsReader.Number(await settings.GetAsync(month, kindergartenId), "Travel.DailyCap");
        var result = TravelCalculator.Calculate(
            shiftStarts.Select(DateOnly.FromDateTime),
            new TravelFares(fares.DailyFare, fares.WeeklyFare, fares.MonthlyFare),
            dailyCap);

        return new TravelReport(id, kindergartenId, month, result.DaysWorked,
            fares.DailyFare, fares.WeeklyFare, fares.MonthlyFare, dailyCap,
            result.Weeks.Select(w => new TravelWeekInfo(w.WeekStart, w.Days, w.UsedWeeklyPass, w.Amount)).ToList(),
            result.WeeksTotal, result.Method, result.WasCapped, result.Amount);
    }
}
