namespace DynamicForecastHub.Application.Abstractions;

/// <summary>
/// Production swap point for Microsoft Entra ID token validation.
/// Demo mode uses DemoAuth and does not call this interface.
/// Implement with JwtBearer / OpenIdConnect against your Entra tenant when going live.
/// </summary>
public interface IEntraTokenValidator
{
    /// <summary>
    /// Validates an Entra access token and returns principal claims when valid.
    /// </summary>
    Task<EntraValidationResult> ValidateAsync(string accessToken, CancellationToken cancellationToken = default);
}

public sealed record EntraValidationResult(
    bool IsValid,
    string? UserPrincipalName = null,
    IReadOnlyList<string>? Roles = null,
    string? Error = null);
