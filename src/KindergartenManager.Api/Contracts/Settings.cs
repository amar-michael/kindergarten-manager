namespace KindergartenManager.Api.Contracts;

/// <summary>
/// One setting in a school year: the general value, the kindergarten's own value
/// (if it has one), and the value in force.
/// </summary>
public record SettingItem(string Key, string Label, string Unit, decimal? GeneralValue,
    decimal? KindergartenValue, decimal? EffectiveValue);

public record SaveSettingRequest
{
    [System.ComponentModel.DataAnnotations.Required] public int SchoolYearId { get; init; }

    /// <summary>Null = the general value. Otherwise the kindergarten's own value.</summary>
    public int? KindergartenId { get; init; }

    /// <summary>The new value. Null removes a kindergarten's own value, so the general one applies.</summary>
    public decimal? Value { get; init; }

}
