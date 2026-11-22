namespace DynamicForecastHub.Application.Abstractions;

public sealed record AuthPaymentMethodRequest(
    string CardNumber,
    string ExpMonth,
    string ExpYear,
    string Cvc,
    string BillingName);

public sealed record AuthRegisterRequest(
    string Email,
    string Password,
    string PhoneNumber,
    string? DisplayName,
    string? SubscriptionPlan,
    AuthPaymentMethodRequest PaymentMethod);

public sealed record AuthLoginRequest(string Email, string Password);

public sealed record AuthForgotPasswordRequest(string Email);
public sealed record AuthForgotPasswordResponse(string Message, string? ResetToken);
public sealed record AuthResetPasswordRequest(string Email, string Token, string NewPassword);

public sealed record AuthTokenDto(
    string Token,
    Guid UserId,
    string Email,
    string DisplayName,
    string? PhoneNumber,
    string SubscriptionPlan);

public sealed record AuthPaymentSummaryDto(
    string? Brand,
    string? Last4,
    int? ExpMonth,
    int? ExpYear,
    string? BillingName);

public sealed record AuthMeDto(
    Guid Id,
    string Email,
    string DisplayName,
    string? PhoneNumber,
    string SubscriptionPlan,
    AuthPaymentSummaryDto? PaymentMethod);

public interface IAuthService
{
    Task<AuthTokenDto> RegisterAsync(AuthRegisterRequest request, CancellationToken cancellationToken = default);
    Task<AuthTokenDto> LoginAsync(AuthLoginRequest request, CancellationToken cancellationToken = default);
    Task<AuthMeDto?> GetMeAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<AuthForgotPasswordResponse> ForgotPasswordAsync(
        AuthForgotPasswordRequest request,
        bool includeTokenInResponse,
        CancellationToken cancellationToken = default);
    Task ResetPasswordAsync(AuthResetPasswordRequest request, CancellationToken cancellationToken = default);
}
