using System.ComponentModel.DataAnnotations;

namespace KindergartenManager.Api.Contracts;

public record KindergartenSummary(int Id, string Name, string? Address, int ActiveChildren, string? ThemeColor);

/// <summary>The kindergarten's color, "#RRGGBB". Null returns to the default gold.</summary>
public record UpdateThemeColorRequest
{
    [RegularExpression("^#[0-9A-Fa-f]{6}$", ErrorMessage = "הצבע צריך להיות בפורמט ‎#RRGGBB.")]
    public string? ThemeColor { get; init; }
}
