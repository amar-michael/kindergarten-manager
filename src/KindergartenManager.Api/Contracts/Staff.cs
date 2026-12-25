namespace KindergartenManager.Api.Contracts;

/// <summary>A member of a kindergarten's staff in a year, with her share of a position there (1 = full, 0.5 = half).</summary>
public record StaffMemberInfo(int Id, int? EmployeeId, bool IsOperator, string Name, decimal Share, IReadOnlyList<string> OtherKindergartens);

/// <param name="Positions">The shares added up, e.g. 2.5.</param>
/// <param name="StaffCounted">Whole positions, which count: 2.</param>
/// <param name="Capacity">The number of children allowed: ChildrenPerStaff x StaffCounted, up to Maximum (0 = none).</param>
/// <param name="Children">Children registered or completing registration (places taken).</param>
/// <param name="StaffNeeded">The part of a position missing for the children already taken (e.g. 0.5); 0 if enough.</param>
public record StaffInfo(IReadOnlyList<StaffMemberInfo> Members, decimal Positions, int StaffCounted, int ChildrenPerStaff, int Maximum,
    int Capacity, int Children, decimal StaffNeeded, IReadOnlyList<StaffCandidate> Candidates);

/// <summary>Who can be added: an active employee, or the operator (EmployeeId null).</summary>
public record StaffCandidate(int? EmployeeId, string Name);

public record AddStaffRequest
{
    /// <summary>Null = the operator.</summary>
    public int? EmployeeId { get; init; }
    [System.ComponentModel.DataAnnotations.Range(0.05, 1)] public decimal Share { get; init; } = 1m;
}

public record UpdateStaffRequest
{
    [System.ComponentModel.DataAnnotations.Range(0.05, 1)] public decimal Share { get; init; }
}

/// <summary>A member of the staff with her contact details, for the kindergarten page.</summary>
public record StaffContactInfo(int? EmployeeId, bool IsOperator, string Name, decimal Share, string? Phone, string? Email,
    string? WhatsAppLink, IReadOnlyList<string> OtherKindergartens);

/// <summary>Children staying after closing in a late pickup tier, and the staff they need.</summary>
public record LateStaffInfo(string Name, string Until, int Children, int StaffNeeded);

/// <summary>
/// The staff of a kindergarten in a month, and what the children need: the most children on
/// the same day of the month (by their start and end dates), and the staff for them, also after closing.
/// </summary>
/// <param name="StaffNeeded">Whole staff needed during the day: Children / ChildrenPerStaff, rounded up.</param>
/// <param name="Missing">The part of a position missing (e.g. 0.5); 0 if there is enough.</param>
public record MonthStaffInfo(DateOnly Month, IReadOnlyList<StaffContactInfo> Members, decimal Positions, int ChildrenPerStaff,
    int Maximum, int Children, int StaffNeeded, decimal Missing, string? OpenTime, string? CloseTime, IReadOnlyList<LateStaffInfo> Late);

public record SaveContactRequest
{
    /// <summary>Null = the operator.</summary>
    public int? EmployeeId { get; init; }
    [System.ComponentModel.DataAnnotations.MaxLength(20)] public string? Phone { get; init; }
    [System.ComponentModel.DataAnnotations.EmailAddress, System.ComponentModel.DataAnnotations.MaxLength(200)] public string? Email { get; init; }
}
