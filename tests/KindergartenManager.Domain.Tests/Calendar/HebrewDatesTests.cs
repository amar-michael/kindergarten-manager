using KindergartenManager.Domain.Calendar;

namespace KindergartenManager.Domain.Tests.Calendar;

public class HebrewDatesTests
{
    [Theory]
    [InlineData(1, "א׳")]
    [InlineData(11, "י״א")]
    [InlineData(15, "ט״ו")]
    [InlineData(16, "ט״ז")]
    [InlineData(30, "ל׳")]
    [InlineData(5787, "תשפ״ז")]
    public void Numbers_in_Hebrew_letters(int number, string text) => Assert.Equal(text, HebrewDates.Gematria(number));

    [Fact]
    public void The_Hebrew_date_of_a_day()
    {
        var d = HebrewDates.Of(new DateOnly(2026, 9, 12));   // Rosh Hashana 5787

        Assert.Equal("א׳ בתשרי תשפ״ז", d.ToString());
    }

    [Fact]
    public void Adar_in_a_leap_year()
    {
        // 5784 was a leap year; Purim (14 Adar II) was on 24 March 2024.
        var d = HebrewDates.Of(new DateOnly(2024, 3, 24));

        Assert.Equal("י״ד באדר ב׳ תשפ״ד", d.ToString());
        Assert.Contains(HebrewDates.Between(new DateOnly(2024, 3, 24), new DateOnly(2024, 3, 24)), s => s.Name == "פורים");
    }

    [Theory]
    [InlineData("2026-09-12", "ראש השנה")]
    [InlineData("2026-09-21", "יום כיפור")]
    [InlineData("2026-12-05", "חנוכה, נר א")]
    [InlineData("2027-04-22", "פסח")]
    [InlineData("2027-06-01", "יום הילד הבינלאומי")]
    public void Holidays_and_days(string date, string name)
    {
        var day = DateOnly.Parse(date);

        Assert.Contains(HebrewDates.Between(day, day), s => s.Name == name);
    }

    [Fact]
    public void Independence_Day_moves_away_from_Shabbat()
    {
        // 2024: 5 Iyar was a Monday, so Memorial Day was on Monday and Independence Day on Tuesday.
        var days = HebrewDates.Between(new DateOnly(2024, 5, 1), new DateOnly(2024, 5, 31));

        Assert.Equal(new DateOnly(2024, 5, 13), days.Single(d => d.Name == "יום הזיכרון לחללי מערכות ישראל").Date);
        Assert.Equal(new DateOnly(2024, 5, 14), days.Single(d => d.Name == "יום העצמאות").Date);
        Assert.Equal(new DateOnly(2024, 5, 6), days.Single(d => d.Name == "יום הזיכרון לשואה ולגבורה").Date);   // 27 Nisan was a Sunday
    }

    [Fact]
    public void Tisha_BAv_on_Shabbat_moves_to_Sunday()
    {
        var days = HebrewDates.Between(new DateOnly(2025, 8, 1), new DateOnly(2025, 8, 5));

        Assert.Equal(new DateOnly(2025, 8, 3), days.Single(d => d.Name == "תשעה באב").Date);
    }
}
