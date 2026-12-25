using KindergartenManager.Domain.Registrations;

namespace KindergartenManager.Domain.Tests.Registrations;

public class PlacesTests
{
    private static readonly DateOnly Today = new(2027, 5, 1);
    private static readonly DateOnly YearStart = new(2027, 9, 1);
    private static readonly DateOnly YearEnd = new(2028, 8, 31);

    private static Stay Registered(string start, string? end = null) =>
        new(DateOnly.Parse(start), end is null ? null : DateOnly.Parse(end), RegistrationStatus.Registered);

    [Fact]
    public void A_pending_deposit_holds_a_place_until_the_due_date()
    {
        var stay = new Stay(YearStart, null, RegistrationStatus.Pending, new DateOnly(2027, 5, 14));

        Assert.True(Places.HoldsPlace(stay, Today));
        Assert.True(Places.HoldsPlace(stay, new DateOnly(2027, 5, 14)));
        Assert.False(Places.HoldsPlace(stay, new DateOnly(2027, 5, 15)));
    }

    [Theory]
    [InlineData(RegistrationStatus.Waitlist)]
    [InlineData(RegistrationStatus.Cancelled)]
    public void Waiting_and_cancelled_do_not_hold_a_place(RegistrationStatus status)
    {
        Assert.False(Places.HoldsPlace(new Stay(YearStart, null, status), Today));
    }

    [Fact]
    public void Full_when_the_capacity_is_reached()
    {
        var stays = new[] { Registered("2027-09-01"), Registered("2027-09-01") };

        Assert.False(Places.HasPlace(stays, 2, YearStart, YearEnd, Today));
        Assert.True(Places.HasPlace(stays, 3, YearStart, YearEnd, Today));
    }

    [Fact]
    public void A_child_who_leaves_frees_the_place_for_a_later_start()
    {
        var stays = new[] { Registered("2027-09-01"), Registered("2027-09-01", "2027-12-31") };

        Assert.False(Places.HasPlace(stays, 2, YearStart, YearEnd, Today));
        Assert.True(Places.HasPlace(stays, 2, new DateOnly(2028, 1, 1), YearEnd, Today));
    }

    [Fact]
    public void A_child_who_starts_later_takes_the_place_from_then()
    {
        // One child all year, one from March: in September there is room for a child until February only.
        var stays = new[] { Registered("2027-09-01"), Registered("2028-03-01") };

        Assert.True(Places.HasPlace(stays, 2, YearStart, new DateOnly(2028, 2, 28), Today));
        Assert.False(Places.HasPlace(stays, 2, YearStart, YearEnd, Today));
    }

    [Fact]
    public void An_expired_deposit_frees_the_place()
    {
        var stays = new[]
        {
            Registered("2027-09-01"),
            new Stay(YearStart, null, RegistrationStatus.Pending, new DateOnly(2027, 4, 30)),
        };

        Assert.Equal(1, Places.MaxTaken(stays, YearStart, YearEnd, Today));
    }
}
