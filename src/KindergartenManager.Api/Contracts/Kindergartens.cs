using System.ComponentModel.DataAnnotations;

namespace KindergartenManager.Api.Contracts;

/// <param name="SchoolYearIds">The school years in which the kindergarten is active.</param>
public record KindergartenSummary(int Id, string Name, string? Address, int ActiveChildren, string? ThemeColor,
    IReadOnlyList<int> SchoolYearIds);

/// <summary>The kindergarten's color, "#RRGGBB". Null returns to the default gold.</summary>
public record UpdateThemeColorRequest
{
    [RegularExpression("^#[0-9A-Fa-f]{6}$", ErrorMessage = "הצבע צריך להיות בפורמט ‎#RRGGBB.")]
    public string? ThemeColor { get; init; }
}

/// <summary>The kindergarten's details that appear in the registration contract.</summary>
public record KindergartenContractDetails
{
    [MaxLength(200)] public string? Address { get; init; }
    [MaxLength(100)] public string? OperatorName { get; init; }
    public string? OperatorNationalId { get; init; }
}
