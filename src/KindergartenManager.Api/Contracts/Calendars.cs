using System.ComponentModel.DataAnnotations;

namespace KindergartenManager.Api.Contracts;

public record CalendarEventInfo(int Id, string Kind, string Title, DateOnly FromDate, DateOnly ToDate, string? Notes);

/// <summary>
/// The holiday calendar shown for a place. For a kindergarten without its own calendar,
/// it is the general one (IsOwn false). Id is null when there is no calendar yet.
/// </summary>
/// <param name="Kindergartens">The kindergartens that use this calendar.</param>
/// <param name="FamilyCount">How many families will get it when approved.</param>
public record CalendarInfo(int? Id, int SchoolYearId, int? KindergartenId, bool IsOwn, IReadOnlyList<CalendarEventInfo> Events,
    DateTime? ApprovedAt, bool ChangedSinceApproval, DateTime? SentAt, int SentCount,
    IReadOnlyList<string> Kindergartens, int FamilyCount);

public record SaveCalendarEventRequest
{
    /// <summary>Holiday, Camp or Special.</summary>
    [Required] public string Kind { get; init; } = "Holiday";
    [Required, StringLength(100, MinimumLength = 1)] public string Title { get; init; } = "";
    [Required] public DateOnly FromDate { get; init; }
    /// <summary>Empty = one day.</summary>
    public DateOnly? ToDate { get; init; }
    [StringLength(200)] public string? Notes { get; init; }
}

/// <summary>A parent who gets the calendar. The WhatsApp link opens a ready message (with the dates as text).</summary>
public record CalendarParentInfo(string Name, string? Email, string? Phone, string? WhatsAppLink);

public record CalendarFamilyInfo(int FamilyId, string FamilyName, string KindergartenName, string Children,
    IReadOnlyList<CalendarParentInfo> Parents);

public record CalendarRecipients(string Text, IReadOnlyList<CalendarFamilyInfo> Families);

public record ApproveCalendarResult(int EmailsSent, int FamiliesWithoutEmail, CalendarInfo Calendar);

/// <summary>The operator of the kindergartens, for the contracts. Signature is a PNG data URL.</summary>
public record OperatorInfoDto(string? Name, string? NationalId, string? Signature, DateTime? SignatureUpdatedAt);

public record SaveOperatorRequest
{
    [MaxLength(100)] public string? Name { get; init; }
    public string? NationalId { get; init; }
    /// <summary>A new signature (PNG data URL), "" to delete it, or null to keep it.</summary>
    public string? Signature { get; init; }
}

/// <summary>A day with its Hebrew date: "ט״ו", "טבת", "ט״ו בטבת תשפ״ז", and its special days.</summary>
public record CalendarDayInfo(DateOnly Date, string HebrewDay, string HebrewMonth, string HebrewDate, IReadOnlyList<SpecialDayInfo> Special);

/// <summary>A holiday or a day: Kind is Jewish, Israeli or International.</summary>
public record SpecialDayInfo(string Name, string Kind);
