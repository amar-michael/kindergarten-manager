using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace KindergartenManager.Api.Services;

/// <summary>
/// Sends emails. Two modes, chosen in the settings (Email:Mode):
/// - Folder (the default, for development): every email is saved as an .eml file
///   in a folder and nothing leaves the computer. Open the file to see the email.
/// - Smtp: sent through the kindergarten's mail account. The password is read from a
///   file outside the repository (Email:PasswordFile), never from the settings.
/// </summary>
public class EmailSender(IConfiguration config, ILogger<EmailSender> log)
{
    public string Mode => config["Email:Mode"] ?? "Folder";

    /// <summary>Where emails are saved in Folder mode.</summary>
    public string FolderPath => config["Email:FolderPath"]
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "kindergarten-manager", "outbox");

    /// <summary>A file attached to an email.</summary>
    public record Attachment(string FileName, byte[] Data, string ContentType = "application/pdf");

    public async Task SendAsync(string toAddress, string toName, string subject, string html, IReadOnlyList<Attachment>? attachments = null)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(config["Email:FromName"] ?? "ניהול גני ילדים", config["Email:FromAddress"] ?? "gan@example.com"));
        message.To.Add(new MailboxAddress(toName, toAddress));
        message.Subject = subject;
        var body = new BodyBuilder { HtmlBody = html };
        foreach (var a in attachments ?? [])
        {
            body.Attachments.Add(a.FileName, a.Data, ContentType.Parse(a.ContentType));
        }

        message.Body = body.ToMessageBody();

        if (Mode == "Smtp")
        {
            string password = (await File.ReadAllTextAsync(config["Email:PasswordFile"]
                ?? throw new InvalidOperationException("Email:PasswordFile is not set."))).Trim();
            using var smtp = new SmtpClient();
            await smtp.ConnectAsync(Required("Email:Host"), int.Parse(config["Email:Port"] ?? "587"), SecureSocketOptions.StartTls);
            await smtp.AuthenticateAsync(Required("Email:UserName"), password);
            await smtp.SendAsync(new SendRequest(message));
            await smtp.DisconnectAsync(true);
            return;
        }

        Directory.CreateDirectory(FolderPath);
        string file = Path.Combine(FolderPath, $"{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.eml");
        await message.WriteToAsync(file);
        log.LogInformation("Email saved (not sent): {File}", file);
    }

    private string Required(string key) => config[key] ?? throw new InvalidOperationException($"{key} is not set.");
}
