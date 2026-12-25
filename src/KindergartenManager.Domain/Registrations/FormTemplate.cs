using System.Text.RegularExpressions;

namespace KindergartenManager.Domain.Registrations;

/// <summary>
/// The registration form: a text written once for each school year (and, if
/// needed, for one kindergarten), with fields in double braces, such as
/// {{שם הילד}}, that are filled for each child.
/// </summary>
public static partial class FormTemplate
{
    /// <summary>The fields a form can use, in the order they are offered to the writer.</summary>
    public static readonly IReadOnlyList<string> Fields =
    [
        // The child and the family
        "שם הילד", "מספר זהות הילד", "תאריך לידה", "בריאות ואלרגיות", "קופת חולים", "שם המשפחה",
        "שמות ההורים", "פרטי ההורים", "טלפון", "מייל", "כתובת", "מורשים לאיסוף", "אישור צילום",
        // The kindergarten and the year
        "שם הגן", "כתובת הגן", "שם המפעילה", "מספר זהות המפעילה",
        "שנת הלימודים", "שנת ההתחלה", "שנת הסיום", "חודש ראשון", "חודש אחרון", "תאריך התחלה", "שעות פעילות",
        // Money
        "מחיר חודשי", "הנחה", "מחיר אחרי הנחה", "מקדמה", "מחיר שעת הסתגלות", "יום התחלה מאוחרת", "מחיר יום קייטנה",
        "יציאה מאוחרת", "מחיר יציאה מאוחרת", "אפשרויות יציאה מאוחרת", "קנס איחור", "דקות לקנס", "דקות חסד", "תאריך ללא החזר",
        // This contract
        "תנאים אישיים", "תאריך היום",
    ];

    [GeneratedRegex(@"\{\{\s*([^{}]+?)\s*\}\}")]
    private static partial Regex FieldPattern();

    /// <summary>
    /// Puts the values in the fields. A field without a value stays visible as
    /// "[name]", so that a missing detail is seen before the form is sent.
    /// </summary>
    public static string Fill(string body, IReadOnlyDictionary<string, string> values) =>
        FieldPattern().Replace(body, m =>
        {
            string name = m.Groups[1].Value;
            return values.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value) ? value : $"[{name}]";
        });

    /// <summary>A line to fill in by hand, in place of a detail that is missing.</summary>
    public const string Blank = "________________";

    /// <summary>
    /// The filled text for printing: a detail that is missing ([מספר זהות הילד]) becomes a
    /// line to fill in by hand. Only known fields are changed, not other brackets in the text.
    /// </summary>
    public static string WithBlanks(string content) =>
        System.Text.RegularExpressions.Regex.Replace(content, @"\[([^\[\]\n]+)\]",
            m => Fields.Contains(m.Groups[1].Value) ? Blank : m.Value);

    /// <summary>Fields in the text that do not exist, such as a typing mistake ({{שם הילדד}}).</summary>
    public static IReadOnlyList<string> UnknownFields(string body) =>
        FieldPattern().Matches(body)
            .Select(m => m.Groups[1].Value)
            .Where(name => !Fields.Contains(name))
            .Distinct()
            .ToList();
}
