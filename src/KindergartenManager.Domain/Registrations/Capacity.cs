namespace KindergartenManager.Domain.Registrations;

/// <summary>
/// How many children a kindergarten may have (specification section 4.7): by law, up to
/// a number of children for each staff member (6), and never more than the kindergarten's
/// own maximum (the building, the licence), if it has one. A staff member may work part
/// of a position in the kindergarten: the shares are added up and only whole positions
/// count, so two halves that complete each other are one staff member.
/// </summary>
public static class Capacity
{
    /// <summary>Whole positions: 1 + 0.5 + 0.5 = 2; 1 + 0.5 = 1.</summary>
    public static int StaffCounted(IEnumerable<decimal> shares) => (int)Math.Floor(shares.Sum());

    /// <param name="staff">Whole positions in the kindergarten (the operator too, if she is one of the staff).</param>
    /// <param name="childrenPerStaff">Children for each staff member: 6 by law.</param>
    /// <param name="maximum">The kindergarten's maximum; 0 = none.</param>
    public static int Of(int staff, int childrenPerStaff, int maximum)
    {
        int byStaff = Math.Max(0, staff) * Math.Max(0, childrenPerStaff);
        return maximum > 0 ? Math.Min(byStaff, maximum) : byStaff;
    }

    /// <summary>
    /// How much of a position is missing for this many children: 18 children need 3
    /// positions, so with 2.5 (two full and a half) half a position is missing, not a full one.
    /// </summary>
    public static decimal StaffNeeded(int children, decimal positions, int childrenPerStaff) =>
        childrenPerStaff <= 0 ? 0m : Math.Max(0m, (children + childrenPerStaff - 1) / childrenPerStaff - positions);

    /// <summary>The staff needed for a number of children: 13 children at 6 each = 3.</summary>
    public static int StaffFor(int children, int perStaff) =>
        perStaff <= 0 || children <= 0 ? 0 : (children + perStaff - 1) / perStaff;

    /// <summary>
    /// The children still in the kindergarten at each late pickup tier. A child who stays until
    /// 17:00 is also there at 16:30, so each tier counts its own children and those of the later tiers.
    /// </summary>
    /// <param name="tiers">Minutes after closing, and the children in that tier.</param>
    public static IReadOnlyList<(int Minutes, int Children)> StayingLate(IEnumerable<(int Minutes, int Children)> tiers)
    {
        var list = tiers.OrderBy(t => t.Minutes).ToList();
        return list.Select(t => (t.Minutes, list.Where(o => o.Minutes >= t.Minutes).Sum(o => o.Children))).ToList();
    }
}
