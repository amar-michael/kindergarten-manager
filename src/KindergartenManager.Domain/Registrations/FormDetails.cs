using System.Net.Mail;
using KindergartenManager.Domain.People;

namespace KindergartenManager.Domain.Registrations;

/// <summary>The child's details, as the parents fill them in the registration form.</summary>
/// <param name="Notes">Health, allergies and anything the staff should know.</param>
public sealed record FormChild(string FirstName, string LastName, string? NationalId, DateOnly? BirthDate, string? Notes)
{
    /// <summary>כללית, מכבי, מאוחדת, לאומית: needed by the staff in an emergency.</summary>
    public string? HealthFund { get; init; }

    /// <summary>The parents agree that the child appears in photos sent to the kindergarten's parents. Null = not answered.</summary>
    public bool? PhotoConsent { get; init; }
}

/// <summary>Someone other than the parents who may pick the child up.</summary>
public sealed record FormPickup(string Name, string? Relation, string Phone);

/// <summary>One parent's details, as filled in the registration form.</summary>
public sealed record FormParent(string FirstName, string LastName, string? NationalId, string? Phone, string? Email);

/// <summary>What the parents fill in the registration form: the child and one or two parents (the first is the main contact).</summary>
public sealed record FormDetails(FormChild Child, IReadOnlyList<FormParent> Parents)
{
    public const int MaxPickups = 5;

    /// <summary>The family's address (street, number, town).</summary>
    public string? Address { get; init; }

    /// <summary>People other than the parents who may pick the child up.</summary>
    public IReadOnlyList<FormPickup> Pickups { get; init; } = [];

    /// <summary>
    /// An ID number already in the system is shown to the parents hidden, like "•••••0174".
    /// Sent back unchanged, it means "keep the number in the system".
    /// </summary>
    public static bool IsHidden(string? nationalId) => nationalId?.StartsWith('•') == true;

    /// <summary>
    /// What is wrong in the details, by field ("child.birthDate", "parents[0].phone"), in Hebrew.
    /// Empty = the details are complete.
    /// </summary>
    public IReadOnlyList<(string Field, string Message)> Problems(DateOnly today)
    {
        var problems = new List<(string, string)>();

        void Name(string field, string value, string what)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                problems.Add((field, $"יש למלא {what}."));
            }
            else if (value.Trim().Length > 50)
            {
                problems.Add((field, $"{what} ארוך מדי."));
            }
        }

        void Id(string field, string? value, bool required)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                if (required)
                {
                    problems.Add((field, "יש למלא מספר זהות."));
                }
            }
            else if (!IsHidden(value) && !NationalId.IsValid(value))
            {
                problems.Add((field, "מספר הזהות לא תקין."));
            }
        }

        Name("child.firstName", Child.FirstName, "שם פרטי");
        Name("child.lastName", Child.LastName, "שם משפחה");
        Id("child.nationalId", Child.NationalId, required: false);
        if (Child.BirthDate is not DateOnly birth)
        {
            problems.Add(("child.birthDate", "יש למלא תאריך לידה."));
        }
        else if (birth > today || birth < today.AddYears(-8))
        {
            problems.Add(("child.birthDate", "תאריך הלידה לא נראה נכון."));
        }

        if ((Child.Notes?.Length ?? 0) > 500)
        {
            problems.Add(("child.notes", "ההערות ארוכות מדי (עד 500 תווים)."));
        }

        if ((Child.HealthFund?.Trim().Length ?? 0) > 30)
        {
            problems.Add(("child.healthFund", "שם קופת החולים ארוך מדי."));
        }

        if (Child.PhotoConsent is null)
        {
            problems.Add(("child.photoConsent", "יש לבחור אם מאשרים צילום."));
        }

        if (string.IsNullOrWhiteSpace(Address))
        {
            problems.Add(("address", "יש למלא כתובת."));
        }
        else if (Address.Trim().Length > 200)
        {
            problems.Add(("address", "הכתובת ארוכה מדי."));
        }

        if (Pickups.Count > MaxPickups)
        {
            problems.Add(("pickups", $"אפשר עד {MaxPickups} אנשים מורשים לאיסוף."));
        }

        for (int i = 0; i < Pickups.Count && i < MaxPickups; i++)
        {
            var pickup = Pickups[i];
            string at = $"pickups[{i}]";
            if (string.IsNullOrWhiteSpace(pickup.Name))
            {
                problems.Add(($"{at}.name", "יש למלא שם."));
            }
            else if (pickup.Name.Trim().Length > 100)
            {
                problems.Add(($"{at}.name", "השם ארוך מדי."));
            }

            if ((pickup.Relation?.Trim().Length ?? 0) > 50)
            {
                problems.Add(($"{at}.relation", "הקרבה ארוכה מדי."));
            }

            if (string.IsNullOrWhiteSpace(pickup.Phone))
            {
                problems.Add(($"{at}.phone", "יש למלא טלפון."));
            }
            else if (!IsPhone(pickup.Phone))
            {
                problems.Add(($"{at}.phone", "מספר הטלפון לא תקין."));
            }
        }

        if (Parents.Count is < 1 or > 2)
        {
            problems.Add(("parents", "יש למלא פרטים של הורה אחד או שניים."));
        }

        for (int i = 0; i < Parents.Count && i < 2; i++)
        {
            var p = Parents[i];
            string at = $"parents[{i}]";
            Name($"{at}.firstName", p.FirstName, "שם פרטי");
            Name($"{at}.lastName", p.LastName, "שם משפחה");
            Id($"{at}.nationalId", p.NationalId, required: i == 0);   // needed for insurance claims

            if (i == 0 && string.IsNullOrWhiteSpace(p.Phone))
            {
                problems.Add(($"{at}.phone", "יש למלא טלפון."));
            }
            else if (!string.IsNullOrWhiteSpace(p.Phone) && !IsPhone(p.Phone))
            {
                problems.Add(($"{at}.phone", "מספר הטלפון לא תקין."));
            }

            if (!string.IsNullOrWhiteSpace(p.Email) && !MailAddress.TryCreate(p.Email.Trim(), out _))
            {
                problems.Add(($"{at}.email", "כתובת המייל לא תקינה."));
            }
        }

        return problems;
    }

    /// <summary>An Israeli phone number: 9 or 10 digits starting with 0, with optional dashes and spaces.</summary>
    public static bool IsPhone(string phone)
    {
        string digits = new(phone.Where(char.IsAsciiDigit).ToArray());
        return phone.All(c => char.IsAsciiDigit(c) || c is '-' or ' ' or '+')
               && digits.Length is 9 or 10 && digits[0] == '0';
    }
}
