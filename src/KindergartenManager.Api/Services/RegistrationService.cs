using KindergartenManager.Api.Contracts;
using KindergartenManager.Api.Data;
using KindergartenManager.Domain.Billing;
using KindergartenManager.Domain.Registrations;
using Microsoft.EntityFrameworkCore;

namespace KindergartenManager.Api.Services;

/// <summary>
/// Places in a kindergarten in a school year, and the deposit rules: who holds a
/// place, whether one more child fits, and the deposit due date.
/// </summary>
public class RegistrationService(AppDbContext db, SettingsReader settings)
{
    public static string StatusText(RegistrationStatus status) => status switch
    {
        RegistrationStatus.Waitlist => "ברשימת המתנה",
        RegistrationStatus.Pending => "ממתין להשלמת רישום",
        RegistrationStatus.Registered => "רשום",
        _ => "בוטל",
    };

    public static RegistrationStatus StatusOf(ChildSchoolYear r) => Enum.Parse<RegistrationStatus>(r.Status);

    /// <summary>The number of children allowed: 6 for each whole position of the year's staff, up to the kindergarten's maximum.</summary>
    public async Task<int> CapacityAsync(int kindergartenId, int schoolYearId) =>
        (await CapacityDetailsAsync(kindergartenId, schoolYearId)).Capacity;

    /// <param name="Positions">The shares added up, e.g. 2.5.</param>
    /// <param name="Staff">Whole positions, which count: 2.</param>
    public record CapacityDetails(decimal Positions, int Staff, int ChildrenPerStaff, int Maximum, int Capacity);

    public async Task<CapacityDetails> CapacityDetailsAsync(int kindergartenId, int schoolYearId)
    {
        var values = await settings.GetForYearAsync(schoolYearId, kindergartenId);
        int perStaff = (int)SettingsReader.Number(values, "Kindergarten.ChildrenPerStaff");
        int maximum = (int)SettingsReader.Number(values, "Kindergarten.Capacity");
        var shares = await db.KindergartenStaff.Where(s => s.SchoolYearId == schoolYearId && s.KindergartenId == kindergartenId)
            .Select(s => s.Share).ToListAsync();
        int staff = KindergartenManager.Domain.Registrations.Capacity.StaffCounted(shares);
        return new CapacityDetails(shares.Sum(), staff, perStaff, maximum, KindergartenManager.Domain.Registrations.Capacity.Of(staff, perStaff, maximum));
    }

    /// <summary>The day by which a deposit asked for today must be paid.</summary>
    public async Task<DateOnly> DueDateAsync(int kindergartenId, int schoolYearId) =>
        SchoolYears.Today.AddDays((int)SettingsReader.Number(
            await settings.GetForYearAsync(schoolYearId, kindergartenId), "Billing.DepositDueDays"));

    /// <summary>The children's stays in the kindergarten during the year, inside the year's dates.</summary>
    public async Task<IReadOnlyList<Stay>> StaysAsync(int kindergartenId, SchoolYearRecord year, int? exceptChildId = null)
    {
        var rows = await db.ChildSchoolYears.AsNoTracking()
            .Where(r => r.SchoolYearId == year.Id && r.Child.KindergartenId == kindergartenId && r.ChildId != exceptChildId)
            .Select(r => new { r.Status, r.DepositDueDate, r.Child.StartDate, r.Child.EndDate })
            .ToListAsync();

        var (first, last) = Dates(year);
        return rows.Select(r => new Stay(
                r.StartDate > first ? r.StartDate : first,
                r.EndDate is DateOnly end && end < last ? end : null,
                Enum.Parse<RegistrationStatus>(r.Status),
                r.DepositDueDate))
            .ToList();
    }

    /// <summary>Whether a child staying from <paramref name="start"/> to the end of the year (or its end date) fits.</summary>
    public async Task<bool> HasPlaceAsync(int kindergartenId, SchoolYearRecord year, DateOnly start, DateOnly? end, int? exceptChildId = null)
    {
        var (first, last) = Dates(year);
        var from = start > first ? start : first;
        var to = end is DateOnly e && e < last ? e : last;
        return Places.HasPlace(await StaysAsync(kindergartenId, year, exceptChildId),
            await CapacityAsync(kindergartenId, year.Id), from, to, SchoolYears.Today);
    }

    /// <summary>Capacity, and the places taken from today (or the start of the year) to its end.</summary>
    public async Task<PlacesInfo> PlacesAsync(int kindergartenId, SchoolYearRecord year)
    {
        // Children who already left do not count.
        var (first, last) = Dates(year);
        if (SchoolYears.Today > first)
        {
            first = SchoolYears.Today;
        }

        int capacity = await CapacityAsync(kindergartenId, year.Id);
        int taken = Places.MaxTaken(await StaysAsync(kindergartenId, year), first, last, SchoolYears.Today);
        return new PlacesInfo(capacity, taken, Math.Max(0, capacity - taken));
    }

    /// <summary>The next place at the end of the waiting list.</summary>
    public async Task<int> NextWaitlistOrderAsync(int kindergartenId, int schoolYearId) =>
        (await db.ChildSchoolYears
            .Where(r => r.SchoolYearId == schoolYearId && r.Child.KindergartenId == kindergartenId && r.WaitlistOrder != null)
            .MaxAsync(r => r.WaitlistOrder) ?? 0) + 1;

    /// <summary>1 September and 31 August of the year.</summary>
    public static (DateOnly First, DateOnly Last) Dates(SchoolYearRecord year) =>
        (SchoolYear.FirstMonth(year.StartYear), SchoolYear.LastMonth(year.StartYear).AddMonths(1).AddDays(-1));
}
