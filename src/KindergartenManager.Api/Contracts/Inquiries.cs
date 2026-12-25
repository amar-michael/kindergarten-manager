using System.ComponentModel.DataAnnotations;
using KindergartenManager.Api.Services;
using KindergartenManager.Domain.Registrations;

namespace KindergartenManager.Api.Contracts;

/// <summary>An inquiry, with its form and (after approval) the child.</summary>
public record InquiryInfo(int Id, int KindergartenId, string KindergartenName, string? KindergartenColor,
    int SchoolYearId, string SchoolYearName, string ParentName, string? Phone, string? Email,
    string? ChildName, DateOnly? ChildBirthDate, DateOnly? DesiredStartDate, string? Source, string? Notes,
    InquiryStatus Status, DateTime? VisitAt, DateTime? VisitReminderSentAt, DateTime CreatedAt,
    int? FormId, FormState FormState, bool FormNeedsReview, int? ChildId, RegistrationStatus? RegistrationStatus,
    string? WhatsAppLink, string? VisitReminderWhatsAppLink);

public record SaveInquiryRequest
{
    [Required] public int KindergartenId { get; init; }
    [Required] public int SchoolYearId { get; init; }
    [Required, MaxLength(100)] public string ParentName { get; init; } = "";
    [MaxLength(20)] public string? Phone { get; init; }
    [EmailAddress, MaxLength(200)] public string? Email { get; init; }
    [MaxLength(50)] public string? ChildName { get; init; }
    public DateOnly? ChildBirthDate { get; init; }
    public DateOnly? DesiredStartDate { get; init; }
    [MaxLength(100)] public string? Source { get; init; }
    [MaxLength(1000)] public string? Notes { get; init; }
}

public record ScheduleVisitRequest
{
    [Required] public DateTime VisitAt { get; init; }
}
