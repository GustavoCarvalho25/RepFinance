using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using RepFinance.Application.Common;

namespace RepFinance.Infrastructure.Email;

/// <summary>"Email" section of the configuration (appsettings or environment variables Email__Host, Email__Password…).</summary>
public sealed class EmailOptions
{
    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public string? User { get; set; }
    public string? Password { get; set; }
    public string From { get; set; } = "RepFin <nao-responda@repfin.app>";
    public bool EnableSsl { get; set; } = true;
}

/// <summary>Plain SMTP (any provider: Gmail with an app password, Resend, Brevo…), no extra package.</summary>
internal sealed class SmtpEmailSender(EmailOptions options) : IEmailSender
{
    public async Task SendAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken = default)
    {
        using var client = new SmtpClient(options.Host, options.Port)
        {
            EnableSsl = options.EnableSsl,
            Credentials = options.User is null ? null : new NetworkCredential(options.User, options.Password)
        };
        using var message = new MailMessage { From = new MailAddress(options.From), Subject = subject, Body = htmlBody, IsBodyHtml = true };
        message.To.Add(to);
        await client.SendMailAsync(message, cancellationToken);
    }
}

/// <summary>No SMTP configured (local development): the e-mail, with its link, shows up in the API's log.</summary>
internal sealed class LogEmailSender(ILogger<LogEmailSender> logger) : IEmailSender
{
    public Task SendAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken = default)
    {
        logger.LogWarning("E-mail not sent (no SMTP configured). To: {To} | {Subject}\n{Body}", to, subject, htmlBody);
        return Task.CompletedTask;
    }
}
