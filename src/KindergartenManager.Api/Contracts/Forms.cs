using System.ComponentModel.DataAnnotations;
using KindergartenManager.Domain.Registrations;

namespace KindergartenManager.Api.Contracts;

/// <summary>The registration form of a year, for the settings page.</summary>
/// <param name="IsOwn">For a kindergarten: it has its own form. Otherwise the general form is shown.</param>
public record FormTemplateInfo(int SchoolYearId, int? KindergartenId, string Title, string Body, bool IsOwn,
    IReadOnlyList<string> Fields);

public record SaveFormTemplateRequest
{
    [Required] public int SchoolYearId { get; init; }
    /// <summary>Null = the general form of the year.</summary>
    public int? KindergartenId { get; init; }
    [Required, MaxLength(200)] public string Title { get; init; } = "";
    [Required, MaxLength(50_000)] public string Body { get; init; } = "";
}

/// <summary>A registration form, for the manager: what was sent, the details the parents filled in, and the signature.</summary>
/// <param name="Name">The child's name, or for an inquiry the parent's name.</param>
/// <param name="Details">The details the parents filled in (null until they do).</param>
/// <param name="Current">For a registration: the details in the system now, to compare (ID numbers hidden).</param>
/// <param name="NeedsReview">The parents filled in details that the manager did not approve yet.</param>
/// <param name="ContentIntact">The text is exactly the one that was signed (its hash matches).</param>
public record FormInfo(int Id, int? RegistrationId, int? InquiryId, int? ChildId, string Name,
    string KindergartenName, string? KindergartenColor, string SchoolYearName, FormState State,
    string? Title, string? Content, DateTime? SentAt, string? SentTo, DateTime? LinkExpiresAt,
    string? SignMethod, DateTime? SignedAt, string? SignerName, string? SignerNationalId, string? SignatureImage,
    string? SignerIp, bool? ContentIntact, string? FileName,
    FormDetails? Details, DateTime? DetailsSubmittedAt, DateTime? DetailsAppliedAt, FormDetails? Current,
    bool NeedsReview, string? SuggestedEmail, DateOnly? DesiredStartDate, DateOnly YearFirstDay, DateOnly YearLastDay,
    string? PersonalTerms, bool Outdated, IReadOnlyList<string> ChangedLines,
    DateTime? ReplacedAt, int? ReplacedByFormId, IReadOnlyList<FormHistoryItem> History,
    string? OperatorName, string? OperatorSignature);

/// <summary>An earlier version of the form, replaced by a corrected one.</summary>
public record FormHistoryItem(int Id, DateTime? SignedAt, string? SignMethod, DateTime? ReplacedAt);

/// <summary>A corrected form for the parents to sign again, with new personal terms if given.</summary>
public record AmendFormRequest
{
    /// <summary>Null keeps the terms of the signed form; empty removes them.</summary>
    [MaxLength(1000)] public string? PersonalTerms { get; init; }
    [EmailAddress, MaxLength(200)] public string? Email { get; init; }
}

public record PersonalTermsRequest
{
    [MaxLength(1000)] public string? PersonalTerms { get; init; }
}

public record SendFormRequest
{
    /// <summary>Default: the parents' email.</summary>
    [EmailAddress, MaxLength(200)] public string? Email { get; init; }
}

/// <summary>The form was sent. Link: the personal link, to copy (for example to WhatsApp).</summary>
/// <param name="SavedOnly">In development the email is only saved in a folder, not sent.</param>
public record SendFormResult(string Link, string SentTo, DateTime ExpiresAt, bool SavedOnly, FormInfo Form);

/// <summary>The manager approves the details (after correcting them if needed).</summary>
/// <param name="StartDate">For an inquiry: the child's first day. Default: the date the parents asked for, or the start of the year.</param>
public record ApplyDetailsRequest
{
    [Required] public FormDetails Details { get; init; } = null!;
    public DateOnly? StartDate { get; init; }
}

/// <summary>What a parent sees through the personal link: only this form.</summary>
/// <param name="Content">The form filled with the details; null until the details are filled in.</param>
public record PublicFormInfo(string Title, string? Content, string KindergartenName, string? KindergartenColor,
    string SchoolYearName, FormDetails Details, bool DetailsSubmitted, bool Signed, DateTime? SignedAt,
    string? ContentHash, bool Amended, string? OperatorName, string? OperatorSignature);

public record SignFormRequest
{
    [Required, MinLength(2), MaxLength(100)] public string SignerName { get; init; } = "";
    [Required] public string SignerNationalId { get; init; } = "";
    /// <summary>The parent confirmed reading the form and agreeing to it.</summary>
    public bool Agree { get; init; }
    /// <summary>The drawn signature, as "data:image/png;base64,...".</summary>
    [Required, MaxLength(400_000)] public string Signature { get; init; } = "";
    /// <summary>The hash of the text the parent read; if the form was updated since, they read it again.</summary>
    [MaxLength(64)] public string? ContentHash { get; init; }
}
