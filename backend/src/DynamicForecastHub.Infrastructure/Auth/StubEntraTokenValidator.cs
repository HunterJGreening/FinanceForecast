using DynamicForecastHub.Application.Abstractions;

namespace DynamicForecastHub.Infrastructure.Auth;

/// <summary>
/// Placeholder for production Entra ID validation. Demo auth never calls this.
/// Replace registration with a real JwtBearer-backed implementation when connecting to Entra.
/// </summary>
public sealed class StubEntraTokenValidator : IEntraTokenValidator
{
    public Task<EntraValidationResult> ValidateAsync(string accessToken, CancellationToken cancellationToken = default) =>
        Task.FromResult(new EntraValidationResult(
            false,
            Error: "Entra validation is not configured in demo mode. Use DemoAuth (X-Demo-User) locally."));
}
