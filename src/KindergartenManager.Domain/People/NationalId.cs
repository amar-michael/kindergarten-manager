namespace KindergartenManager.Domain.People;

/// <summary>Validation of Israeli ID numbers (teudat zehut).</summary>
public static class NationalId
{
    /// <summary>
    /// True when the number has up to 9 digits and a correct check digit.
    /// Shorter numbers are padded with leading zeros, as on the ID card.
    /// </summary>
    public static bool IsValid(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return false;
        }

        id = id.Trim();
        if (id.Length > 9 || !id.All(char.IsAsciiDigit))
        {
            return false;
        }

        id = id.PadLeft(9, '0');
        int sum = 0;
        for (int i = 0; i < 9; i++)
        {
            // Digits are multiplied by 1, 2, 1, 2, ...; two-digit results are summed (12 -> 1 + 2).
            int product = (id[i] - '0') * (i % 2 == 0 ? 1 : 2);
            sum += product > 9 ? product - 9 : product;
        }

        return sum % 10 == 0;
    }

    /// <summary>The 9-digit form stored in the database, e.g. "18" -> "000000018".</summary>
    public static string Normalize(string id) =>
        IsValid(id) ? id.Trim().PadLeft(9, '0') : throw new ArgumentException("Invalid ID number.", nameof(id));
}
