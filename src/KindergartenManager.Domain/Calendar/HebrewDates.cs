using System.Globalization;
using System.Text;

namespace KindergartenManager.Domain.Calendar;

/// <summary>Jewish holidays and their eves, Israeli national days, and international days.</summary>
public enum SpecialDayKind { Jewish, Israeli, International }

public record SpecialDay(DateOnly Date, string Name, SpecialDayKind Kind);

/// <summary>A day in the Hebrew calendar, in letters: ט״ו בטבת תשפ״ז.</summary>
public record HebrewDate(int Year, int Month, int Day, string DayText, string MonthName, string YearText)
{
    public override string ToString() => $"{DayText} ב{MonthName} {YearText}";
}

/// <summary>
/// The Hebrew date of a day, and the special days of a period: Jewish holidays (as kept in
/// Israel), Israeli national days (moved away from Shabbat as the law says), and
/// international days that kindergartens mark. Uses .NET's Hebrew calendar.
/// </summary>
public static class HebrewDates
{
    private static readonly HebrewCalendar Calendar = new();

    private static readonly string[] Months = ["תשרי", "חשוון", "כסלו", "טבת", "שבט", "אדר", "ניסן", "אייר", "סיוון", "תמוז", "אב", "אלול"];
    private static readonly string[] LeapMonths = ["תשרי", "חשוון", "כסלו", "טבת", "שבט", "אדר א׳", "אדר ב׳", "ניסן", "אייר", "סיוון", "תמוז", "אב", "אלול"];

    /// <summary>A number in Hebrew letters: 1 = א׳, 15 = ט״ו, 787 = תשפ״ז.</summary>
    public static string Gematria(int number)
    {
        int n = number % 1000;
        var letters = new StringBuilder();
        while (n >= 400) { letters.Append('ת'); n -= 400; }
        foreach (var (value, letter) in Hundreds)
        {
            if (n >= value) { letters.Append(letter); n -= value; }
        }

        // 15 and 16 are written 9+6 and 9+7, so they do not spell the name of God.
        if (n is 15 or 16)
        {
            letters.Append('ט').Append(n == 15 ? 'ו' : 'ז');
            n = 0;
        }

        foreach (var (value, letter) in TensAndOnes)
        {
            if (n >= value) { letters.Append(letter); n -= value; }
        }

        string text = letters.ToString();
        return text.Length == 1 ? text + "׳" : text[..^1] + "״" + text[^1];
    }

    private static readonly (int, char)[] Hundreds = [(300, 'ש'), (200, 'ר'), (100, 'ק')];
    private static readonly (int, char)[] TensAndOnes =
    [
        (90, 'צ'), (80, 'פ'), (70, 'ע'), (60, 'ס'), (50, 'נ'), (40, 'מ'), (30, 'ל'), (20, 'כ'), (10, 'י'),
        (9, 'ט'), (8, 'ח'), (7, 'ז'), (6, 'ו'), (5, 'ה'), (4, 'ד'), (3, 'ג'), (2, 'ב'), (1, 'א'),
    ];

    public static HebrewDate Of(DateOnly date)
    {
        var d = date.ToDateTime(TimeOnly.MinValue);
        int year = Calendar.GetYear(d), month = Calendar.GetMonth(d), day = Calendar.GetDayOfMonth(d);
        string monthName = (Calendar.IsLeapYear(year) ? LeapMonths : Months)[month - 1];
        return new HebrewDate(year, month, day, Gematria(day), monthName, Gematria(year));
    }

    // ---- Special days ----

    private enum M { Tishrei, Cheshvan, Kislev, Tevet, Shevat, Adar, Nisan, Iyar, Sivan, Tammuz, Av, Elul }

    /// <summary>The number of a month in a Hebrew year: in a leap year Adar is Adar II, and the months after it move by one.</summary>
    private static int MonthNumber(int year, M month)
    {
        int n = (int)month + 1;
        return Calendar.IsLeapYear(year) && month >= M.Adar ? n + 1 : n;
    }

    private static DateOnly Day(int year, M month, int day) =>
        DateOnly.FromDateTime(Calendar.ToDateTime(year, MonthNumber(year, month), day, 0, 0, 0, 0));

    /// <summary>The special days from one date to another, both included.</summary>
    public static IReadOnlyList<SpecialDay> Between(DateOnly from, DateOnly to)
    {
        var days = new List<SpecialDay>();
        int firstYear = Of(from).Year, lastYear = Of(to).Year;
        for (int y = firstYear; y <= lastYear; y++)
        {
            days.AddRange(JewishAndIsraeli(y));
        }

        for (int y = from.Year; y <= to.Year; y++)
        {
            days.AddRange(International.Select(i => new SpecialDay(new DateOnly(y, i.Month, i.Day), i.Name, SpecialDayKind.International)));
        }

        return days.Where(d => d.Date >= from && d.Date <= to).OrderBy(d => d.Date).ThenBy(d => d.Kind).ToList();
    }

    private static IEnumerable<SpecialDay> JewishAndIsraeli(int y)
    {
        SpecialDay J(DateOnly date, string name) => new(date, name, SpecialDayKind.Jewish);
        SpecialDay I(DateOnly date, string name) => new(date, name, SpecialDayKind.Israeli);

        // The eve of Rosh Hashana is the last day of the year before.
        yield return J(Day(y, M.Tishrei, 1).AddDays(-1), "ערב ראש השנה");
        yield return J(Day(y, M.Tishrei, 1), "ראש השנה");
        yield return J(Day(y, M.Tishrei, 2), "ראש השנה");
        yield return J(Day(y, M.Tishrei, 9), "ערב יום כיפור");
        yield return J(Day(y, M.Tishrei, 10), "יום כיפור");
        yield return J(Day(y, M.Tishrei, 14), "ערב סוכות");
        yield return J(Day(y, M.Tishrei, 15), "סוכות");
        for (int d = 16; d <= 20; d++) yield return J(Day(y, M.Tishrei, d), "חול המועד סוכות");
        yield return J(Day(y, M.Tishrei, 21), "הושענא רבה");
        yield return J(Day(y, M.Tishrei, 22), "שמחת תורה");
        yield return I(Day(y, M.Cheshvan, 12), "יום הזיכרון ליצחק רבין");
        yield return J(Day(y, M.Cheshvan, 29), "חג הסיגד");
        var hanukkah = Day(y, M.Kislev, 25);
        for (int d = 0; d < 8; d++) yield return J(hanukkah.AddDays(d), $"חנוכה, נר {Gematria(d + 1).Replace("׳", "")}");
        yield return J(Day(y, M.Shevat, 15), "ט״ו בשבט");
        yield return I(Day(y, M.Shevat, 30), "יום המשפחה");
        yield return J(Day(y, M.Adar, 13), "תענית אסתר");
        yield return J(Day(y, M.Adar, 14), "פורים");
        yield return J(Day(y, M.Adar, 15), "שושן פורים");
        yield return J(Day(y, M.Nisan, 14), "ערב פסח");
        yield return J(Day(y, M.Nisan, 15), "פסח");
        for (int d = 16; d <= 20; d++) yield return J(Day(y, M.Nisan, d), "חול המועד פסח");
        yield return J(Day(y, M.Nisan, 21), "שביעי של פסח");

        // Holocaust Remembrance Day: 27 Nisan, but not next to Shabbat (Friday → Thursday, Sunday → Monday).
        var shoah = Day(y, M.Nisan, 27);
        shoah = shoah.DayOfWeek switch { DayOfWeek.Friday => shoah.AddDays(-1), DayOfWeek.Sunday => shoah.AddDays(1), _ => shoah };
        yield return I(shoah, "יום הזיכרון לשואה ולגבורה");

        // Independence Day: 5 Iyar, moved away from Shabbat (Friday or Saturday → Thursday; Monday → Tuesday).
        // Memorial Day is the day before it.
        var independence = Day(y, M.Iyar, 5);
        independence = independence.DayOfWeek switch
        {
            DayOfWeek.Friday => independence.AddDays(-1),
            DayOfWeek.Saturday => independence.AddDays(-2),
            DayOfWeek.Monday => independence.AddDays(1),
            _ => independence,
        };
        yield return I(independence.AddDays(-1), "יום הזיכרון לחללי מערכות ישראל");
        yield return I(independence, "יום העצמאות");
        yield return J(Day(y, M.Iyar, 18), "ל״ג בעומר");
        yield return I(Day(y, M.Iyar, 28), "יום ירושלים");
        yield return J(Day(y, M.Sivan, 5), "ערב שבועות");
        yield return J(Day(y, M.Sivan, 6), "שבועות");

        // Tisha B'Av: 9 Av; on Shabbat it moves to Sunday.
        var av9 = Day(y, M.Av, 9);
        yield return J(av9.DayOfWeek == DayOfWeek.Saturday ? av9.AddDays(1) : av9, "תשעה באב");
        yield return J(Day(y, M.Av, 15), "ט״ו באב");
    }

    /// <summary>International days that kindergartens mark (always on the same date).</summary>
    private static readonly (int Month, int Day, string Name)[] International =
    [
        (1, 1, "השנה האזרחית החדשה"),
        (2, 4, "יום הסרטן העולמי"),
        (3, 8, "יום האישה הבינלאומי"),
        (3, 21, "יום תסמונת דאון העולמי"),
        (4, 2, "יום המודעות לאוטיזם"),
        (4, 22, "יום כדור הארץ"),
        (5, 15, "יום המשפחה הבינלאומי"),
        (6, 1, "יום הילד הבינלאומי"),
        (6, 5, "יום הסביבה העולמי"),
        (9, 21, "יום השלום הבינלאומי"),
        (10, 5, "יום המורה הבינלאומי"),
        (10, 16, "יום המזון העולמי"),
        (11, 13, "יום הטוב העולמי"),
        (11, 20, "יום זכויות הילד"),
        (12, 3, "יום האנשים עם מוגבלות הבינלאומי"),
    ];
}
