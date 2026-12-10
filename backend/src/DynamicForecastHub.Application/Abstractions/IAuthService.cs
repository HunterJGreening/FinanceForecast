namespace DynamicForecastHub.Application.Abstractions;

public sealed record AuthRegisterRequest(
    string Email,
    string Password,
    string PhoneNumber,
    string? DisplayName,
    string? SubscriptionPlan);

public sealed record AuthRegisterResponse(string Message, bool RequiresEmailConfirmation);

public sealed record AuthLoginRequest(string Email, string Password);

public sealed record AuthForgotPasswordRequest(string Email);
public sealed record AuthForgotPasswordResponse(string Message, string? ResetToken);
public sealed record AuthResetPasswordRequest(string Email, string Token, string NewPassword);

public sealed record AuthConfirmEmailRequest(string Email, string Token);
public sealed record AuthResendConfirmationRequest(string Email);

public sealed record AuthSessionDto(
    Guid UserId,
    string Email,
    string DisplayName,
    string? PhoneNumber,
    string SubscriptionPlan,
    bool MfaEnabled,
    bool EmailConfirmed);

public sealed record AuthLoginResult(
    bool MfaRequired,
    string? MfaToken,
    AuthSessionDto? Session,
    string? AccessToken,
    string? RefreshToken);

public sealed record AuthMeDto(
    Guid Id,
    string Email,
    string DisplayName,
    string? PhoneNumber,
    string SubscriptionPlan,
    bool MfaEnabled,
    bool EmailConfirmed);

public sealed record AuthMfaSetupResponse(string SharedKey, string AuthenticatorUri);
public sealed record AuthMfaEnableRequest(string Code);
public sealed record AuthMfaEnableResponse(IReadOnlyList<string> RecoveryCodes);
public sealed record AuthMfaDisableRequest(string Password, string Code);
public sealed record AuthMfaVerifyRequest(string MfaToken, string Code);

public interface IAuthService
{
    Task<AuthRegisterResponse> RegisterAsync(AuthRegisterRequest request, CancellationToken cancellationToken = default);
    Task<AuthLoginResult> LoginAsync(AuthLoginRequest request, CancellationToken cancellationToken = default);
    Task<AuthMeDto?> GetMeAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<AuthForgotPasswordResponse> ForgotPasswordAsync(
        AuthForgotPasswordRequest request,
        bool includeTokenInResponse,
        CancellationToken cancellationToken = default);
    Task ResetPasswordAsync(AuthResetPasswordRequest request, CancellationToken cancellationToken = default);
    Task ConfirmEmailAsync(AuthConfirmEmailRequest request, CancellationToken cancellationToken = default);
    Task ResendConfirmationAsync(AuthResendConfirmationRequest request, CancellationToken cancellationToken = default);
    Task<AuthLoginResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default);
    Task LogoutAsync(Guid userId, string? refreshToken, CancellationToken cancellationToken = default);
    Task<AuthMfaSetupResponse> MfaSetupAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<AuthMfaEnableResponse> MfaEnableAsync(Guid userId, AuthMfaEnableRequest request, CancellationToken cancellationToken = default);
    Task MfaDisableAsync(Guid userId, AuthMfaDisableRequest request, CancellationToken cancellationToken = default);
    Task<AuthLoginResult> MfaVerifyAsync(AuthMfaVerifyRequest request, CancellationToken cancellationToken = default);
}
