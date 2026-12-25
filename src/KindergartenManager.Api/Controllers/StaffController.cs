using KindergartenManager.Api.Contracts;
using KindergartenManager.Api.Data;
using KindergartenManager.Api.Services;
using KindergartenManager.Domain.Registrations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KindergartenManager.Api.Controllers;

/// <summary>
/// The staff of each kindergarten, planned for each school year. The number of children
/// allowed comes from it: 6 for each whole position (shares add up), up to the kindergarten's maximum.
/// </summary>
[ApiController]
[Route("api/staff")]
public class StaffController(AppDbContext db, RegistrationService registrations) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<StaffInfo>> Get(int schoolYearId, int kindergartenId)
    {
        var year = await db.SchoolYears.FindAsync(schoolYearId);
        if (year is null || await db.Kindergartens.FindAsync(kindergartenId) is null)
        {
            return NotFound();
        }

        var operatorName = (await db.OperatorProfile.FirstOrDefaultAsync())?.Name ?? "המפעילה";
        var yearStaff = await db.KindergartenStaff.Include(s => s.Employee)
            .Where(s => s.SchoolYearId == schoolYearId).ToListAsync();
        var kindergartenNames = await db.Kindergartens.ToDictionaryAsync(k => k.Id, k => k.Name);
        string NameOf(KindergartenStaffMember s) => s.IsOperator ? operatorName + " (המפעילה)" : $"{s.Employee!.FirstName} {s.Employee.LastName}";
        IReadOnlyList<string> Others(KindergartenStaffMember s) => yearStaff
            .Where(o => o.KindergartenId != kindergartenId && o.EmployeeId == s.EmployeeId && o.IsOperator == s.IsOperator)
            .Select(o => kindergartenNames[o.KindergartenId]).ToList();

        var members = yearStaff.Where(s => s.KindergartenId == kindergartenId)
            .OrderByDescending(s => s.IsOperator).ThenByDescending(s => s.Share).ThenBy(NameOf)
            .Select(s => new StaffMemberInfo(s.Id, s.EmployeeId, s.IsOperator, NameOf(s), s.Share, Others(s)))
            .ToList();

        var details = await registrations.CapacityDetailsAsync(kindergartenId, schoolYearId);
        var places = await registrations.PlacesAsync(kindergartenId, year);
        var taken = members.Select(m => m.EmployeeId).ToHashSet();
        var candidates = new List<StaffCandidate>();
        if (!members.Any(m => m.IsOperator))
        {
            candidates.Add(new StaffCandidate(null, operatorName + " (המפעילה)"));
        }

        candidates.AddRange((await db.Employees.Where(e => e.IsActive).OrderBy(e => e.FirstName).ThenBy(e => e.LastName).ToListAsync())
            .Where(e => !taken.Contains(e.Id)).Select(e => new StaffCandidate(e.Id, $"{e.FirstName} {e.LastName}")));

        return new StaffInfo(members, details.Positions, details.Staff, details.ChildrenPerStaff, details.Maximum, details.Capacity,
            places.Taken, Capacity.StaffNeeded(places.Taken, details.Positions, details.ChildrenPerStaff), candidates);
    }

    /// <summary>
    /// The staff in a month with their contact details, and the children: the most on the same
    /// day of the month, and those staying after closing in each late pickup tier.
    /// </summary>
    [HttpGet("month")]
    public async Task<ActionResult<MonthStaffInfo>> Month(int schoolYearId, int kindergartenId, DateOnly month)
    {
        var year = await db.SchoolYears.FindAsync(schoolYearId);
        if (year is null || await db.Kindergartens.FindAsync(kindergartenId) is null)
        {
            return NotFound();
        }

        var first = new DateOnly(month.Year, month.Month, 1);
        var last = first.AddMonths(1).AddDays(-1);

        // The staff, with contact details
        var op = await db.OperatorProfile.FirstOrDefaultAsync();
        var yearStaff = await db.KindergartenStaff.Include(s => s.Employee).Where(s => s.SchoolYearId == schoolYearId).ToListAsync();
        var names = await db.Kindergartens.ToDictionaryAsync(k => k.Id, k => k.Name);
        var members = yearStaff.Where(s => s.KindergartenId == kindergartenId)
            .OrderByDescending(s => s.IsOperator).ThenByDescending(s => s.Share)
            .Select(s =>
            {
                string name = s.IsOperator ? (op?.Name ?? "המפעילה") : $"{s.Employee!.FirstName} {s.Employee.LastName}";
                string? phone = s.IsOperator ? op?.Phone : s.Employee!.Phone;
                string? email = s.IsOperator ? op?.Email : s.Employee!.Email;
                var others = yearStaff.Where(o => o.KindergartenId != kindergartenId && o.EmployeeId == s.EmployeeId && o.IsOperator == s.IsOperator)
                    .Select(o => names[o.KindergartenId]).ToList();
                return new StaffContactInfo(s.EmployeeId, s.IsOperator, name, s.Share, phone, email, WhatsApp.Link(phone, $"שלום {name.Split(' ')[0]}, "), others);
            })
            .ToList();

        // The children: the most on the same day of the month
        var details = await registrations.CapacityDetailsAsync(kindergartenId, schoolYearId);
        var stays = await registrations.StaysAsync(kindergartenId, year);
        int children = Places.MaxTaken(stays, first, last, SchoolYears.Today);

        // Hours: the usual opening and closing time (the most common one)
        var hours = await db.KindergartenHours.Where(h => h.SchoolYearId == schoolYearId && h.KindergartenId == kindergartenId).ToListAsync();
        TimeOnly? open = hours.GroupBy(h => h.OpenTime).OrderByDescending(g => g.Count()).Select(g => (TimeOnly?)g.Key).FirstOrDefault();
        TimeOnly? close = hours.GroupBy(h => h.CloseTime).OrderByDescending(g => g.Count()).Select(g => (TimeOnly?)g.Key).FirstOrDefault();

        // After closing: children with late pickup in this month, who are in the kindergarten in it
        var late = await db.ChildExtendedDays
            .Where(e => e.FromMonth <= first && e.ToMonth >= first)
            .Join(db.Children.Where(c => c.KindergartenId == kindergartenId && c.StartDate <= last && (c.EndDate == null || c.EndDate >= first)),
                e => e.ChildId, c => c.Id, (e, c) => new { e.LatePickupOption.Name, e.LatePickupOption.MinutesAfterClose })
            .ToListAsync();
        var tiers = late.GroupBy(l => l.MinutesAfterClose).Select(g => ((int)g.Key, g.Count())).ToList();
        var lateInfo = Capacity.StayingLate(tiers)
            .Select(t => new LateStaffInfo(
                late.First(l => l.MinutesAfterClose == t.Minutes).Name,
                close is TimeOnly c ? c.AddMinutes(t.Minutes).ToString("HH:mm") : $"+{t.Minutes} דק׳",
                t.Children, Capacity.StaffFor(t.Children, details.ChildrenPerStaff)))
            .ToList();

        return new MonthStaffInfo(first, members, details.Positions, details.ChildrenPerStaff, details.Maximum, children,
            Capacity.StaffFor(children, details.ChildrenPerStaff), Capacity.StaffNeeded(children, details.Positions, details.ChildrenPerStaff),
            open?.ToString("HH:mm"), close?.ToString("HH:mm"), lateInfo);
    }

    /// <summary>Phone and email of an employee, or of the operator (EmployeeId null).</summary>
    [HttpPut("contact")]
    public async Task<IActionResult> SaveContact(SaveContactRequest request)
    {
        string? phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
        string? email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
        if (request.EmployeeId is int id)
        {
            var e = await db.Employees.AsTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (e is null) return NotFound();
            e.Phone = phone;
            e.Email = email;
        }
        else
        {
            var op = await db.OperatorProfile.AsTracking().FirstOrDefaultAsync();
            if (op is null) { op = new OperatorProfile(); db.OperatorProfile.Add(op); }
            op.Phone = phone;
            op.Email = email;
        }

        await db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPost]
    public async Task<ActionResult<StaffInfo>> Add(int schoolYearId, int kindergartenId, AddStaffRequest request)
    {
        if (request.EmployeeId is int id && !await db.Employees.AnyAsync(e => e.Id == id && e.IsActive))
        {
            return ValidationProblem(detail: "העובדת לא נמצאה.");
        }

        bool exists = await db.KindergartenStaff.AnyAsync(s => s.SchoolYearId == schoolYearId && s.KindergartenId == kindergartenId
            && s.EmployeeId == request.EmployeeId && s.IsOperator == (request.EmployeeId == null));
        if (!exists)
        {
            db.KindergartenStaff.Add(new KindergartenStaffMember
            {
                SchoolYearId = schoolYearId, KindergartenId = kindergartenId, EmployeeId = request.EmployeeId,
                IsOperator = request.EmployeeId is null, Share = request.Share,
            });
            await db.SaveChangesAsync();
        }

        return await Get(schoolYearId, kindergartenId);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<StaffInfo>> Update(int id, UpdateStaffRequest request)
    {
        var s = await db.KindergartenStaff.AsTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (s is null)
        {
            return NotFound();
        }

        s.Share = request.Share;
        await db.SaveChangesAsync();
        return await Get(s.SchoolYearId, s.KindergartenId);
    }

    [HttpDelete("{id:int}")]
    public async Task<ActionResult<StaffInfo>> Remove(int id)
    {
        var s = await db.KindergartenStaff.AsTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (s is null)
        {
            return NotFound();
        }

        db.KindergartenStaff.Remove(s);
        await db.SaveChangesAsync();
        return await Get(s.SchoolYearId, s.KindergartenId);
    }
}
