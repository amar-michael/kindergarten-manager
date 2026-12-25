using KindergartenManager.Domain.Billing;

namespace KindergartenManager.Domain.Tests.Billing;

public class SchoolYearTests
{
    [Theory]
    [InlineData(2026, "תשפ״ז")]
    [InlineData(2027, "תשפ״ח")]
    [InlineData(2014, "תשע״ה")]
    [InlineData(1999, "תש״ס")]
    [InlineData(1954, "תשט״ו")]   // 15 is written 9+6
    [InlineData(1955, "תשט״ז")]   // 16 is written 9+7
    public void HebrewName_is_the_year_in_letters(int startYear, string expected)
    {
        Assert.Equal(expected, SchoolYear.HebrewName(startYear));
    }

    [Theory]
    [InlineData("2026-09-01", 2026)]
    [InlineData("2027-08-31", 2026)]
    [InlineData("2027-01-15", 2026)]
    [InlineData("2027-09-01", 2027)]
    public void StartYearOf_september_to_august(string date, int expected)
    {
        Assert.Equal(expected, SchoolYear.StartYearOf(DateOnly.Parse(date)));
    }

    [Fact]
    public void First_and_last_month()
    {
        Assert.Equal(new DateOnly(2026, 9, 1), SchoolYear.FirstMonth(2026));
        Assert.Equal(new DateOnly(2027, 8, 1), SchoolYear.LastMonth(2026));
    }
}
