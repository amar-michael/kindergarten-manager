using KindergartenManager.Domain.Registrations;

namespace KindergartenManager.Domain.Tests.Registrations;

/// <summary>Capacity: 6 children for each whole position, up to the kindergarten's maximum.</summary>
public class CapacityTests
{
    [Fact]
    public void Six_children_for_each_permanent_staff_member()
    {
        Assert.Equal(12, Capacity.Of(2, 6, 0));
        Assert.Equal(18, Capacity.Of(3, 6, 25));
    }

    [Fact]
    public void Never_more_than_the_maximum()
    {
        Assert.Equal(25, Capacity.Of(5, 6, 25));
    }

    [Fact]
    public void No_staff_means_no_places()
    {
        Assert.Equal(0, Capacity.Of(0, 6, 25));
    }

    [Fact]
    public void Two_halves_that_complete_each_other_are_one_staff_member()
    {
        Assert.Equal(2, Capacity.StaffCounted([1m, 0.5m, 0.5m]));
        Assert.Equal(1, Capacity.StaffCounted([1m, 0.5m]));   // only whole positions count
        Assert.Equal(0, Capacity.StaffCounted([0.5m]));
    }

    [Fact]
    public void Staff_needed_for_the_children()
    {
        Assert.Equal(0m, Capacity.StaffNeeded(12, 2m, 6));
        Assert.Equal(1m, Capacity.StaffNeeded(13, 2m, 6));
        Assert.Equal(2m, Capacity.StaffNeeded(13, 1m, 6));
    }

    [Fact]
    public void Only_the_missing_part_of_a_position_is_needed()
    {
        Assert.Equal(0.5m, Capacity.StaffNeeded(18, 2.5m, 6));   // two full and a half: look for half a position
        Assert.Equal(0m, Capacity.StaffNeeded(17, 3m, 6));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(6, 1)]
    [InlineData(7, 2)]
    [InlineData(13, 3)]
    public void Staff_for_the_children(int children, int staff) => Assert.Equal(staff, Capacity.StaffFor(children, 6));

    [Fact]
    public void Children_staying_late_include_the_later_tiers()
    {
        // 4 until 16:30 (30 min) and 3 until 17:00 (60 min): 7 are there at 16:30, 3 at 17:00.
        var result = Capacity.StayingLate([(60, 3), (30, 4)]);

        Assert.Equal([(30, 7), (60, 3)], result);
    }
}
