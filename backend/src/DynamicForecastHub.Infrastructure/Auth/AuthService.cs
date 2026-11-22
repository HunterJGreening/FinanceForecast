using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Domain.Entities;
using DynamicForecastHub.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace DynamicForecastHub.Infrastructure.Auth;

public sealed class AuthService(
    AppDbContext db,
    IConfiguration configuration,
    IPasswordHasher<AppUser> passwordHasher) : IAuthService
{
    private static readonly HashSet<string> AllowedPlans = new(StringComparer.OrdinalIgnoreCase)
    {
        "starter", "growth", "scale",
    };

    public async Task<AuthTokenDto> RegisterAsync(
        AuthRegisterRequest request, CancellationToken cancellationToken = default)
    {
        var email = NormalizeEmail(request.Email);
        var phone = NormalizePhone(request.PhoneNumber);
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(request.Password))
            throw new InvalidOperationException("Email and password are required.");
        if (string.IsNullOrWhiteSpace(phone) || phone.Length < 8)
            throw new InvalidOperationException("A valid phone number is required.");
        if (request.Password.Length < 8
            || !Regex.IsMatch(request.Password, @"\d")
            || !Regex.IsMatch(request.Password, @"[$!@%&*#^()_\-+=\[\]{};:'"",.<>/?\\|`~]")
            || request.Password != request.Password.Trim())
            throw new InvalidOperationException(
                "Password must be at least 8 characters, include a number and a special character, and have no leading/trailing spaces.");

        var plan = string.IsNullOrWhiteSpace(request.SubscriptionPlan)
            ? "starter"
            : request.SubscriptionPlan.Trim().ToLowerInvariant();
        if (!AllowedPlans.Contains(plan))
            throw new InvalidOperationException("Choose a valid subscription plan.");

        var payment = ValidateAndSummarizePayment(request.PaymentMethod);

        var emailTaken = await db.Users.IgnoreQueryFilters()
            .AnyAsync(u => u.NormalizedEmail == email, cancellationToken);
        if (emailTaken)
            throw new InvalidOperationException("An account with that email already exists.");

        var phoneTaken = await db.Users.IgnoreQueryFilters()
            .AnyAsync(u => u.NormalizedPhone != null && u.NormalizedPhone == phone, cancellationToken);
        if (phoneTaken)
            throw new InvalidOperationException("An account with that phone number already exists.");

        var user = new AppUser
        {
            Email = request.Email.Trim(),
            NormalizedEmail = email,
            PhoneNumber = FormatPhoneDisplay(request.PhoneNumber),
            NormalizedPhone = phone,
            DisplayName = string.IsNullOrWhiteSpace(request.DisplayName)
                ? request.Email.Trim()
                : request.DisplayName.Trim(),
            SubscriptionPlan = plan,
            CardBrand = payment.Brand,
            CardLast4 = payment.Last4,
            CardExpMonth = payment.ExpMonth,
            CardExpYear = payment.ExpYear,
            BillingName = payment.BillingName,
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);

        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken);

        return IssueToken(user);
    }

    public async Task<AuthTokenDto> LoginAsync(
        AuthLoginRequest request, CancellationToken cancellationToken = default)
    {
        var email = NormalizeEmail(request.Email);
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(request.Password))
            throw new InvalidOperationException("Invalid email or password.");

        var user = await db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.NormalizedEmail == email, cancellationToken)
            ?? throw new InvalidOperationException("Invalid email or password.");

        var result = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (result == PasswordVerificationResult.Failed)
            throw new InvalidOperationException("Invalid email or password.");

        return IssueToken(user);
    }

    public async Task<AuthMeDto?> GetMeAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await db.Users.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null) return null;

        AuthPaymentSummaryDto? payment = null;
        if (!string.IsNullOrEmpty(user.CardLast4))
        {
            payment = new AuthPaymentSummaryDto(
                user.CardBrand,
                user.CardLast4,
                user.CardExpMonth,
                user.CardExpYear,
                user.BillingName);
        }

        return new AuthMeDto(
            user.Id,
            user.Email,
            user.DisplayName,
            user.PhoneNumber,
            user.SubscriptionPlan,
            payment);
    }

    public async Task<AuthForgotPasswordResponse> ForgotPasswordAsync(
        AuthForgotPasswordRequest request,
        bool includeTokenInResponse,
        CancellationToken cancellationToken = default)
    {
        var email = NormalizeEmail(request.Email);
        var generic = "If that email is registered, a reset code is ready. Enter it below with your new password.";

        if (string.IsNullOrWhiteSpace(email))
            return new AuthForgotPasswordResponse(generic, null);

        var user = await db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.NormalizedEmail == email, cancellationToken);

        if (user is null)
            return new AuthForgotPasswordResponse(generic, null);

        var rawToken = GenerateResetToken();
        user.PasswordResetTokenHash = HashToken(rawToken);
        user.PasswordResetExpiresAt = DateTimeOffset.UtcNow.AddMinutes(30);
        await db.SaveChangesAsync(cancellationToken);

        return new AuthForgotPasswordResponse(
            includeTokenInResponse
                ? "Reset code created. Use the code below (shown in local/dev — wire email for production)."
                : generic,
            includeTokenInResponse ? rawToken : null);
    }

    public async Task ResetPasswordAsync(
        AuthResetPasswordRequest request, CancellationToken cancellationToken = default)
    {
        var email = NormalizeEmail(request.Email);
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(request.Token))
            throw new InvalidOperationException("Invalid reset request.");
        if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 8)
            throw new InvalidOperationException("Password must be at least 8 characters.");

        var user = await db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.NormalizedEmail == email, cancellationToken)
            ?? throw new InvalidOperationException("Invalid or expired reset code.");

        if (string.IsNullOrEmpty(user.PasswordResetTokenHash)
            || user.PasswordResetExpiresAt is null
            || user.PasswordResetExpiresAt < DateTimeOffset.UtcNow)
            throw new InvalidOperationException("Invalid or expired reset code.");

        if (!FixedTimeEquals(user.PasswordResetTokenHash, HashToken(request.Token.Trim())))
            throw new InvalidOperationException("Invalid or expired reset code.");

        user.PasswordHash = passwordHasher.HashPassword(user, request.NewPassword);
        user.PasswordResetTokenHash = null;
        user.PasswordResetExpiresAt = null;
        await db.SaveChangesAsync(cancellationToken);
    }

    private AuthTokenDto IssueToken(AppUser user)
    {
        var key = configuration["Jwt:Key"]
            ?? "dev-only-change-me-dynamic-forecast-hub-32chars!";
        var issuer = configuration["Jwt:Issuer"] ?? "DynamicForecastHub";
        var audience = configuration["Jwt:Audience"] ?? "DynamicForecastHub";
        var hours = int.TryParse(configuration["Jwt:ExpiryHours"], out var h) ? h : 168;

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Name, user.DisplayName),
            new("sub", user.Id.ToString()),
            new("phone", user.PhoneNumber ?? ""),
            new("plan", user.SubscriptionPlan),
        };

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(hours),
            signingCredentials: credentials);

        var encoded = new JwtSecurityTokenHandler().WriteToken(token);
        return new AuthTokenDto(
            encoded,
            user.Id,
            user.Email,
            user.DisplayName,
            user.PhoneNumber,
            user.SubscriptionPlan);
    }

    private static (string Brand, string Last4, int ExpMonth, int ExpYear, string BillingName)
        ValidateAndSummarizePayment(AuthPaymentMethodRequest? payment)
    {
        if (payment is null)
            throw new InvalidOperationException("A payment method is required.");

        var digits = Regex.Replace(payment.CardNumber ?? "", @"\D", "");
        if (digits.Length is < 13 or > 19)
            throw new InvalidOperationException("Enter a valid card number.");

        if (!int.TryParse(payment.ExpMonth, out var month) || month is < 1 or > 12)
            throw new InvalidOperationException("Enter a valid expiry month.");
        if (!int.TryParse(payment.ExpYear, out var year))
            throw new InvalidOperationException("Enter a valid expiry year.");
        if (year < 100) year += 2000;
        var exp = new DateOnly(year, month, DateTime.DaysInMonth(year, month));
        if (exp < DateOnly.FromDateTime(DateTime.UtcNow.Date))
            throw new InvalidOperationException("Card has expired.");

        var cvc = Regex.Replace(payment.Cvc ?? "", @"\D", "");
        if (cvc.Length is < 3 or > 4)
            throw new InvalidOperationException("Enter a valid security code.");

        var billingName = (payment.BillingName ?? "").Trim();
        if (billingName.Length < 2)
            throw new InvalidOperationException("Billing name is required.");

        return (DetectBrand(digits), digits[^4..], month, year, billingName);
    }

    private static string DetectBrand(string digits) =>
        digits.StartsWith('4') ? "Visa"
        : Regex.IsMatch(digits, @"^5[1-5]") || Regex.IsMatch(digits, @"^2(2[2-9]|[3-6]|7[01]|720)")
            ? "Mastercard"
        : digits.StartsWith("34") || digits.StartsWith("37") ? "Amex"
        : digits.StartsWith("6011") || digits.StartsWith('6') ? "Discover"
        : "Card";

    private static string NormalizeEmail(string email) =>
        email.Trim().ToUpperInvariant();

    private static string NormalizePhone(string phone) =>
        Regex.Replace(phone ?? "", @"\D", "");

    private static string FormatPhoneDisplay(string phone)
    {
        var digits = NormalizePhone(phone);
        return string.IsNullOrEmpty(digits) ? phone.Trim() : digits;
    }

    private static string GenerateResetToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(4);
        var value = BitConverter.ToUInt32(bytes, 0) % 100_000_000;
        return value.ToString("D8");
    }

    private static string HashToken(string token)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(hash);
    }

    private static bool FixedTimeEquals(string a, string b)
    {
        var ba = Encoding.UTF8.GetBytes(a);
        var bb = Encoding.UTF8.GetBytes(b);
        return ba.Length == bb.Length && CryptographicOperations.FixedTimeEquals(ba, bb);
    }
}
