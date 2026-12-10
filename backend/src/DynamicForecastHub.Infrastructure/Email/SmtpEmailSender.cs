using System.Net;
using System.Net.Mail;
using DynamicForecastHub.Application.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace DynamicForecastHub.Infrastructure.Email;

public sealed class SmtpEmailSender(IConfiguration configuration, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(string toEmail, string subject, string plainBody, CancellationToken cancellationToken = default)
    {
        var host = configuration["Smtp:Host"]
            ?? throw new InvalidOperationException("Smtp:Host is required when using SMTP email.");
        var port = int.TryParse(configuration["Smtp:Port"], out var p) ? p : 587;
        var user = configuration["Smtp:Username"];
        var pass = configuration["Smtp:Password"];
        var from = configuration["Smtp:From"] ?? user ?? "noreply@localhost";
        var enableSsl = !string.Equals(configuration["Smtp:EnableSsl"], "false", StringComparison.OrdinalIgnoreCase);

        using var message = new MailMessage(from, toEmail, subject, plainBody);
        using var client = new SmtpClient(host, port)
        {
            EnableSsl = enableSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
        };
        if (!string.IsNullOrWhiteSpace(user))
            client.Credentials = new NetworkCredential(user, pass);

        logger.LogInformation("Sending SMTP email to {To} subject {Subject}", toEmail, subject);
        await client.SendMailAsync(message, cancellationToken);
    }
}
