namespace KindergartenManager.Api.Services;

/// <summary>
/// WhatsApp links (free): the link opens WhatsApp with the message ready, and the manager
/// presses send. Nothing is sent by the system, and no phone number leaves the computer.
/// </summary>
public static class WhatsApp
{
    /// <summary>An Israeli number (050-1234567 or +972...) as WhatsApp wants it: 972501234567. Null if not a number.</summary>
    public static string? Number(string? phone)
    {
        string digits = new((phone ?? "").Where(char.IsAsciiDigit).ToArray());
        if (digits.StartsWith("972"))
        {
            digits = digits[3..];
        }

        digits = digits.TrimStart('0');
        return digits.Length is 8 or 9 ? "972" + digits : null;
    }

    public static string? Link(string? phone, string text) =>
        Number(phone) is string n ? $"https://wa.me/{n}?text={Uri.EscapeDataString(text)}" : null;
}
