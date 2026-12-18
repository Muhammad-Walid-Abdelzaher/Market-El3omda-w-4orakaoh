using System.Net;
using System.Net.Mail;

namespace RetailManagementSystem.Services;

public class SmtpOptions
{
    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public bool EnableSsl { get; set; } = true;
    public string? UserName { get; set; }
    public string? Password { get; set; }
    public string? FromAddress { get; set; }
    public string FromName { get; set; } = "Market Control";
    public bool IsConfigured => !string.IsNullOrWhiteSpace(Host) && !string.IsNullOrWhiteSpace(FromAddress);
}

/// <summary>
/// Sends email through the SMTP server in "Email:Smtp" (appsettings / user-secrets).
/// When SMTP is not configured (local development) the message is written to the application log instead,
/// so the OTP can still be read from the Visual Studio output window.
/// </summary>
public class EmailSender(Microsoft.Extensions.Options.IOptions<SmtpOptions> options, ILogger<EmailSender> logger)
{
    public bool IsConfigured => options.Value.IsConfigured;

    public async Task SendAsync(string to, string subject, string htmlBody, string textForLog, CancellationToken ct = default)
    {
        var o = options.Value;
        if (!o.IsConfigured)
        {
            logger.LogWarning("SMTP is not configured (Email:Smtp). Email to {To} NOT sent. Subject: {Subject}. Content: {Text}", to, subject, textForLog);
            return;
        }

        using var message = new MailMessage
        {
            From = new MailAddress(o.FromAddress!, o.FromName),
            Subject = subject,
            Body = htmlBody,
            IsBodyHtml = true
        };
        message.To.Add(to);
        using var client = new SmtpClient(o.Host!, o.Port) { EnableSsl = o.EnableSsl, DeliveryMethod = SmtpDeliveryMethod.Network };
        if (!string.IsNullOrWhiteSpace(o.UserName)) client.Credentials = new NetworkCredential(o.UserName, o.Password);
        await client.SendMailAsync(message, ct);
    }
}
