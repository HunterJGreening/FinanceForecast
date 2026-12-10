using DynamicForecastHub.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace DynamicForecastHub.Infrastructure.Email;

public sealed class ConsoleEmailSender(ILogger<ConsoleEmailSender> logger) : IEmailSender
{
    public Task SendAsync(string toEmail, string subject, string plainBody, CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "EMAIL to={To} subject={Subject}\n{Body}",
            toEmail,
            subject,
            plainBody);
        Console.WriteLine($"==== EMAIL to={toEmail} subject={subject} ====\n{plainBody}\n==== END EMAIL ====");
        return Task.CompletedTask;
    }
}
