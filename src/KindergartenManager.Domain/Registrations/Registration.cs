namespace KindergartenManager.Domain.Registrations;

/// <summary>Where a child stands for one school year.</summary>
public enum RegistrationStatus
{
    /// <summary>Wants a place, but the kindergarten is full.</summary>
    Waitlist,

    /// <summary>
    /// Has a place, held until the due date, while the registration is completed:
    /// the deposit is paid and the registration form (the contract) is signed.
    /// Not registered yet, and not charged.
    /// </summary>
    Pending,

    /// <summary>Paid the deposit and signed the form: registered, and charged.</summary>
    Registered,

    /// <summary>Did not complete the registration in time, gave up the place, or left the waiting list.</summary>
    Cancelled,
}

/// <summary>A child's stay in the kindergarten, for counting places.</summary>
/// <param name="End">The last day, or null if the child stays until the end.</param>
public sealed record Stay(DateOnly Start, DateOnly? End, RegistrationStatus Status, DateOnly? DepositDueDate = null);

/// <summary>
/// Places in a kindergarten. A registered child takes a place; a child completing
/// the registration takes one until the due date; the others do not.
/// </summary>
public static class Places
{
    public static bool HoldsPlace(Stay stay, DateOnly today) => stay.Status switch
    {
        RegistrationStatus.Registered => true,
        RegistrationStatus.Pending => stay.DepositDueDate is not DateOnly due || due >= today,
        _ => false,
    };

    /// <summary>
    /// The largest number of children who hold a place on the same day, between
    /// two dates (both included). Children come and go during the year, so the
    /// count is checked on every day someone starts.
    /// </summary>
    public static int MaxTaken(IEnumerable<Stay> stays, DateOnly from, DateOnly to, DateOnly today)
    {
        var holding = stays.Where(s => HoldsPlace(s, today) && s.Start <= to && (s.End is not DateOnly end || end >= from)).ToList();

        // The number can only go up on the first day or on a day a child starts.
        var days = holding.Select(s => s.Start).Where(d => d > from && d <= to).Append(from).Distinct();
        return days.Select(day => holding.Count(s => s.Start <= day && (s.End is not DateOnly end || end >= day)))
                   .DefaultIfEmpty(0)
                   .Max();
    }

    /// <summary>Whether one more child, staying from <paramref name="from"/> to <paramref name="to"/>, fits.</summary>
    public static bool HasPlace(IEnumerable<Stay> stays, int capacity, DateOnly from, DateOnly to, DateOnly today) =>
        MaxTaken(stays, from, to, today) < capacity;
}

/// <summary>When a registration is complete.</summary>
public static class Completion
{
    /// <summary>
    /// A child is registered only when both are done: the deposit is paid, and the
    /// registration form, which is the contract with the parents, is signed.
    /// </summary>
    public static bool IsComplete(bool depositPaid, bool formSigned) => depositPaid && formSigned;
}
