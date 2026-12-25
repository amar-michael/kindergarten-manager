using System.ComponentModel.DataAnnotations;

namespace KindergartenManager.Api.Contracts;

/// <summary>A late pickup tier.</summary>
/// <param name="UntilTime">Closing time plus the tier's minutes on a usual day, e.g. 16:30. Null when there is no kindergarten context.</param>
public record LatePickupOptionInfo(int Id, int? KindergartenId, string Name, int MinutesAfterClose,
    decimal MonthlyPrice, TimeOnly? UntilTime);

/// <summary>The tiers of one kindergarten. UsesDefault: it has none of its own, so the defaults apply.</summary>
public record KindergartenLatePickupOptions(bool UsesDefault, IReadOnlyList<LatePickupOptionInfo> Options);

public record SaveLatePickupOptionRequest
{
    /// <summary>The school year of a new tier. Ignored when updating.</summary>
    public int SchoolYearId { get; init; }

    /// <summary>Null for a default tier. Ignored when updating.</summary>
    public int? KindergartenId { get; init; }
    [Required, StringLength(50, MinimumLength = 1)] public string Name { get; init; } = "";
    [Range(1, 240)] public int MinutesAfterClose { get; init; }
    [Range(0, 100000)] public decimal MonthlyPrice { get; init; }
}

/// <summary>A kindergarten's hours on one day. Closed days have IsOpen false and no times.</summary>
public record DayHoursInfo
{
    /// <summary>0 = Sunday … 6 = Saturday.</summary>
    [Range(0, 6)] public int DayOfWeek { get; init; }
    public bool IsOpen { get; init; }
    public TimeOnly? OpenTime { get; init; }
    public TimeOnly? CloseTime { get; init; }
    public bool LatePickupAllowed { get; init; } = true;
}

/// <summary>A recorded late pickup.</summary>
public record LatePickupInfo(int Id, DateOnly PickupDate, TimeOnly PickedUpAt, TimeOnly ExpectedBy,
    int MinutesLate, decimal FineAmount, string? Notes);

public record RecordLatePickupRequest
{
    [Required] public DateOnly PickupDate { get; init; }
    [Required] public TimeOnly PickedUpAt { get; init; }
    [StringLength(200)] public string? Notes { get; init; }
}
