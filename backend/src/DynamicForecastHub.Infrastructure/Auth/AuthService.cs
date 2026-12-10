using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Domain.Entities;
using DynamicForecastHub.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace DynamicForecastHub.Infrastructure.Auth;

public sealed class AuthService(
    AppDbContext db,
    IConfiguration configuration,
    IPasswordHasher<AppUser> passwordHasher,
    IEmailSender emailSender,
    IDataProtectionProvider dataProtection) : IAuthService
{
    private const int MaxFailedLogins = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan ConfirmEmailLifetime = TimeSpan.FromHours(24);
    private static readonly TimeSpan ResetLifetime = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan RefreshLifetime = TimeSpan.FromDays(14);
    private static readonly TimeSpan MfaTicketLifetime = TimeSpan.FromMinutes(5);

    private static readonly HashSet<string> AllowedPlans = new(StringComparer.OrdinalIgnoreCase)
    {
        "starter", "growth", "scale",
    };

    private readonly IDataProtector _mfaProtector = dataProtection.CreateProtector("DynamicForecastHub.MfaSecret.v1");

    public async Task<AuthRegisterResponse> RegisterAsync(
        AuthRegisterRequest request, CancellationToken cancellationToken = default)
    {
        var email = NormalizeEmail(request.Email);
        var phone = NormalizePhone(request.PhoneNumber);
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(request.Password))
            throw new InvalidOperationException("Email and password are required.");
        if (string.IsNullOrWhiteSpace(phone) || phone.Length < 8)
            throw new InvalidOperationException("A valid phone number is required.");
        EnsurePasswordComplexity(request.Password);

        var plan = string.IsNullOrWhiteSpace(request.SubscriptionPlan)
            ? "starter"
            : request.SubscriptionPlan.Trim().ToLowerInvariant();
        if (!AllowedPlans.Contains(plan))
            throw new InvalidOperationException("Choose a valid subscription plan.");

        var emailTaken = await db.Users.IgnoreQueryFilters()
            .AnyAsync(u => u.NormalizedEmail == email, cancellationToken);
        if (emailTaken)
            throw new InvalidOperationException("An account with that email already exists.");

        var phoneTaken = await db.Users.IgnoreQueryFilters()
            .AnyAsync(u => u.NormalizedPhone != null && u.NormalizedPhone == phone, cancellationToken);
        if (phoneTaken)
            throw new InvalidOperationException("An account with that phone number already exists.");

        var rawConfirm = GenerateResetToken();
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
            EmailConfirmed = false,
            EmailConfirmTokenHash = HashToken(rawConfirm),
            EmailConfirmExpiresAt = DateTimeOffset.UtcNow.Add(ConfirmEmailLifetime),
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);

        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken);

        await emailSender.SendAsync(
            user.Email,
            "Confirm your Dynamic Forecast Hub account",
            $"Your confirmation code is: {rawConfirm}\n\nIt expires in 24 hours.",
            cancellationToken);

        return new AuthRegisterResponse(
            "Account created. Check your email for a confirmation code before signing in.",
            RequiresEmailConfirmation: true);
    }

    public async Task<AuthLoginResult> LoginAsync(
        AuthLoginRequest request, CancellationToken cancellationToken = default)
    {
        var email = NormalizeEmail(request.Email);
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(request.Password))
            throw new InvalidOperationException("Invalid email or password.");

        var user = await db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.NormalizedEmail == email, cancellationToken)
            ?? throw new InvalidOperationException("Invalid email or password.");

        if (user.LockoutEndUtc is { } lockout && lockout > DateTimeOffset.UtcNow)
            throw new InvalidOperationException("Account temporarily locked. Try again later.");

        var result = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (result == PasswordVerificationResult.Failed)
        {
            user.FailedLoginCount++;
            if (user.FailedLoginCount >= MaxFailedLogins)
            {
                user.LockoutEndUtc = DateTimeOffset.UtcNow.Add(LockoutDuration);
                user.FailedLoginCount = 0;
            }
            await db.SaveChangesAsync(cancellationToken);
            throw new InvalidOperationException("Invalid email or password.");
        }

        if (!user.EmailConfirmed)
            throw new InvalidOperationException("Confirm your email before signing in.");

        user.FailedLoginCount = 0;
        user.LockoutEndUtc = null;
        await db.SaveChangesAsync(cancellationToken);

        if (user.MfaEnabled)
        {
            var mfaToken = IssueMfaTicket(user);
            return new AuthLoginResult(true, mfaToken, null, null, null);
        }

        return await IssueSessionAsync(user, cancellationToken);
    }

    public async Task<AuthMeDto?> GetMeAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await db.Users.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null) return null;

        return new AuthMeDto(
            user.Id,
            user.Email,
            user.DisplayName,
            user.PhoneNumber,
            user.SubscriptionPlan,
            user.MfaEnabled,
            user.EmailConfirmed);
    }

    public async Task<AuthForgotPasswordResponse> ForgotPasswordAsync(
        AuthForgotPasswordRequest request,
        bool includeTokenInResponse,
        CancellationToken cancellationToken = default)
    {
        var email = NormalizeEmail(request.Email);
        var generic = "If that email is registered, a reset code has been sent.";

        if (string.IsNullOrWhiteSpace(email))
            return new AuthForgotPasswordResponse(generic, null);

        var user = await db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.NormalizedEmail == email, cancellationToken);

        if (user is null)
            return new AuthForgotPasswordResponse(generic, null);

        var rawToken = GenerateResetToken();
        user.PasswordResetTokenHash = HashToken(rawToken);
        user.PasswordResetExpiresAt = DateTimeOffset.UtcNow.Add(ResetLifetime);
        await db.SaveChangesAsync(cancellationToken);

        await emailSender.SendAsync(
            user.Email,
            "Reset your Dynamic Forecast Hub password",
            $"Your password reset code is: {rawToken}\n\nIt expires in 30 minutes.",
            cancellationToken);

        return new AuthForgotPasswordResponse(
            includeTokenInResponse
                ? "Reset code created and emailed (also shown in local/dev)."
                : generic,
            includeTokenInResponse ? rawToken : null);
    }

    public async Task ResetPasswordAsync(
        AuthResetPasswordRequest request, CancellationToken cancellationToken = default)
    {
        var email = NormalizeEmail(request.Email);
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(request.Token))
            throw new InvalidOperationException("Invalid reset request.");
        EnsurePasswordComplexity(request.NewPassword);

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
        user.FailedLoginCount = 0;
        user.LockoutEndUtc = null;
        await db.SaveChangesAsync(cancellationToken);

        await RevokeAllRefreshTokensAsync(user.Id, cancellationToken);
    }

    public async Task ConfirmEmailAsync(
        AuthConfirmEmailRequest request, CancellationToken cancellationToken = default)
    {
        var email = NormalizeEmail(request.Email);
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(request.Token))
            throw new InvalidOperationException("Invalid confirmation request.");

        var user = await db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.NormalizedEmail == email, cancellationToken)
            ?? throw new InvalidOperationException("Invalid or expired confirmation code.");

        if (user.EmailConfirmed)
            return;

        if (string.IsNullOrEmpty(user.EmailConfirmTokenHash)
            || user.EmailConfirmExpiresAt is null
            || user.EmailConfirmExpiresAt < DateTimeOffset.UtcNow)
            throw new InvalidOperationException("Invalid or expired confirmation code.");

        if (!FixedTimeEquals(user.EmailConfirmTokenHash, HashToken(request.Token.Trim())))
            throw new InvalidOperationException("Invalid or expired confirmation code.");

        user.EmailConfirmed = true;
        user.EmailConfirmTokenHash = null;
        user.EmailConfirmExpiresAt = null;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task ResendConfirmationAsync(
        AuthResendConfirmationRequest request, CancellationToken cancellationToken = default)
    {
        var email = NormalizeEmail(request.Email);
        if (string.IsNullOrWhiteSpace(email))
            return;

        var user = await db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.NormalizedEmail == email, cancellationToken);
        if (user is null || user.EmailConfirmed)
            return;

        var raw = GenerateResetToken();
        user.EmailConfirmTokenHash = HashToken(raw);
        user.EmailConfirmExpiresAt = DateTimeOffset.UtcNow.Add(ConfirmEmailLifetime);
        await db.SaveChangesAsync(cancellationToken);

        await emailSender.SendAsync(
            user.Email,
            "Confirm your Dynamic Forecast Hub account",
            $"Your confirmation code is: {raw}\n\nIt expires in 24 hours.",
            cancellationToken);
    }

    public async Task<AuthLoginResult> RefreshAsync(
        string refreshToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
            throw new InvalidOperationException("Refresh token required.");

        var hash = HashToken(refreshToken);
        var existing = await db.RefreshTokens
            .FirstOrDefaultAsync(t => t.TokenHash == hash, cancellationToken)
            ?? throw new InvalidOperationException("Invalid refresh token.");

        if (existing.RevokedAt is not null)
        {
            await RevokeAllRefreshTokensAsync(existing.OwnerUserId, cancellationToken);
            throw new InvalidOperationException("Refresh token reuse detected.");
        }

        if (existing.ExpiresAt < DateTimeOffset.UtcNow)
            throw new InvalidOperationException("Refresh token expired.");

        var user = await db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Id == existing.OwnerUserId, cancellationToken)
            ?? throw new InvalidOperationException("Invalid refresh token.");

        existing.RevokedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        var session = await IssueSessionAsync(user, cancellationToken);
        var newest = await db.RefreshTokens
            .Where(t => t.OwnerUserId == user.Id && t.RevokedAt == null)
            .OrderByDescending(t => t.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (newest is not null)
        {
            existing.ReplacedByTokenId = newest.Id;
            await db.SaveChangesAsync(cancellationToken);
        }
        return session;
    }

    public async Task LogoutAsync(Guid userId, string? refreshToken, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(refreshToken))
        {
            var hash = HashToken(refreshToken);
            var existing = await db.RefreshTokens
                .FirstOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
            if (existing is not null && existing.RevokedAt is null)
            {
                existing.RevokedAt = DateTimeOffset.UtcNow;
                await db.SaveChangesAsync(cancellationToken);
                return;
            }
        }

        if (userId != Guid.Empty)
            await RevokeAllRefreshTokensAsync(userId, cancellationToken);
    }

    public async Task<AuthMfaSetupResponse> MfaSetupAsync(
        Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await RequireUserAsync(userId, cancellationToken);
        var secret = TotpHelper.GenerateSecret();
        user.MfaSecretProtected = _mfaProtector.Protect(secret);
        // Not enabled until verified
        await db.SaveChangesAsync(cancellationToken);
        return new AuthMfaSetupResponse(secret, TotpHelper.BuildOtpAuthUri(user.Email, secret));
    }

    public async Task<AuthMfaEnableResponse> MfaEnableAsync(
        Guid userId, AuthMfaEnableRequest request, CancellationToken cancellationToken = default)
    {
        var user = await RequireUserAsync(userId, cancellationToken);
        if (string.IsNullOrEmpty(user.MfaSecretProtected))
            throw new InvalidOperationException("Call MFA setup first.");

        var secret = _mfaProtector.Unprotect(user.MfaSecretProtected);
        if (!TotpHelper.VerifyCode(secret, request.Code?.Trim() ?? ""))
            throw new InvalidOperationException("Invalid authenticator code.");

        var recovery = Enumerable.Range(0, 8)
            .Select(_ => Convert.ToHexString(RandomNumberGenerator.GetBytes(4)))
            .ToList();
        user.MfaEnabled = true;
        user.MfaRecoveryCodeHashesJson = JsonSerializer.Serialize(recovery.Select(HashToken).ToList());
        await db.SaveChangesAsync(cancellationToken);
        return new AuthMfaEnableResponse(recovery);
    }

    public async Task MfaDisableAsync(
        Guid userId, AuthMfaDisableRequest request, CancellationToken cancellationToken = default)
    {
        var user = await RequireUserAsync(userId, cancellationToken);
        var pwd = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (pwd == PasswordVerificationResult.Failed)
            throw new InvalidOperationException("Invalid password.");

        if (string.IsNullOrEmpty(user.MfaSecretProtected) || !user.MfaEnabled)
            throw new InvalidOperationException("MFA is not enabled.");

        var secret = _mfaProtector.Unprotect(user.MfaSecretProtected);
        var codeOk = TotpHelper.VerifyCode(secret, request.Code?.Trim() ?? "");
        if (!codeOk && !TryConsumeRecoveryCode(user, request.Code?.Trim() ?? ""))
            throw new InvalidOperationException("Invalid authenticator code.");

        user.MfaEnabled = false;
        user.MfaSecretProtected = null;
        user.MfaRecoveryCodeHashesJson = null;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<AuthLoginResult> MfaVerifyAsync(
        AuthMfaVerifyRequest request, CancellationToken cancellationToken = default)
    {
        var userId = ValidateMfaTicket(request.MfaToken);
        var user = await RequireUserAsync(userId, cancellationToken);
        if (!user.MfaEnabled || string.IsNullOrEmpty(user.MfaSecretProtected))
            throw new InvalidOperationException("MFA is not enabled.");

        var secret = _mfaProtector.Unprotect(user.MfaSecretProtected);
        var code = request.Code?.Trim() ?? "";
        if (!TotpHelper.VerifyCode(secret, code) && !TryConsumeRecoveryCode(user, code))
            throw new InvalidOperationException("Invalid authenticator code.");

        await db.SaveChangesAsync(cancellationToken);
        return await IssueSessionAsync(user, cancellationToken);
    }

    private async Task<AuthLoginResult> IssueSessionAsync(AppUser user, CancellationToken cancellationToken)
    {
        var access = IssueAccessToken(user);
        var rawRefresh = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        db.RefreshTokens.Add(new RefreshToken
        {
            OwnerUserId = user.Id,
            TokenHash = HashToken(rawRefresh),
            ExpiresAt = DateTimeOffset.UtcNow.Add(RefreshLifetime),
        });
        await db.SaveChangesAsync(cancellationToken);

        var session = new AuthSessionDto(
            user.Id,
            user.Email,
            user.DisplayName,
            user.PhoneNumber,
            user.SubscriptionPlan,
            user.MfaEnabled,
            user.EmailConfirmed);

        return new AuthLoginResult(false, null, session, access, rawRefresh);
    }

    private string IssueAccessToken(AppUser user)
    {
        var key = configuration["Jwt:Key"]
            ?? throw new InvalidOperationException("Jwt:Key is not configured.");
        var issuer = configuration["Jwt:Issuer"] ?? "DynamicForecastHub";
        var audience = configuration["Jwt:Audience"] ?? "DynamicForecastHub";
        var minutes = int.TryParse(configuration["Jwt:ExpiryMinutes"], out var m) ? m : 15;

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
            expires: DateTime.UtcNow.AddMinutes(minutes),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private string IssueMfaTicket(AppUser user)
    {
        var key = configuration["Jwt:Key"]
            ?? throw new InvalidOperationException("Jwt:Key is not configured.");
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
            SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            claims:
            [
                new Claim("mfa", "1"),
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim("sub", user.Id.ToString()),
            ],
            expires: DateTime.UtcNow.Add(MfaTicketLifetime),
            signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private Guid ValidateMfaTicket(string? ticket)
    {
        if (string.IsNullOrWhiteSpace(ticket))
            throw new InvalidOperationException("MFA session expired. Sign in again.");

        var key = configuration["Jwt:Key"]
            ?? throw new InvalidOperationException("Jwt:Key is not configured.");
        var handler = new JwtSecurityTokenHandler();
        try
        {
            var principal = handler.ValidateToken(ticket, new TokenValidationParameters
            {
                ValidateIssuer = false,
                ValidateAudience = false,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromMinutes(1),
            }, out _);

            if (principal.FindFirst("mfa")?.Value != "1")
                throw new InvalidOperationException("Invalid MFA token.");

            var id = principal.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? principal.FindFirstValue("sub");
            if (!Guid.TryParse(id, out var userId))
                throw new InvalidOperationException("Invalid MFA token.");
            return userId;
        }
        catch (SecurityTokenException)
        {
            throw new InvalidOperationException("MFA session expired. Sign in again.");
        }
    }

    private async Task<AppUser> RequireUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        return await db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new InvalidOperationException("User not found.");
    }

    private async Task RevokeAllRefreshTokensAsync(Guid userId, CancellationToken cancellationToken)
    {
        var tokens = await db.RefreshTokens
            .Where(t => t.OwnerUserId == userId && t.RevokedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var t in tokens)
            t.RevokedAt = DateTimeOffset.UtcNow;
        if (tokens.Count > 0)
            await db.SaveChangesAsync(cancellationToken);
    }

    private static bool TryConsumeRecoveryCode(AppUser user, string code)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrEmpty(user.MfaRecoveryCodeHashesJson))
            return false;
        var hashes = JsonSerializer.Deserialize<List<string>>(user.MfaRecoveryCodeHashesJson) ?? [];
        var target = HashToken(code.Trim());
        var idx = hashes.FindIndex(h => FixedTimeEquals(h, target));
        if (idx < 0) return false;
        hashes.RemoveAt(idx);
        user.MfaRecoveryCodeHashesJson = JsonSerializer.Serialize(hashes);
        return true;
    }

    private static void EnsurePasswordComplexity(string password)
    {
        if (string.IsNullOrWhiteSpace(password)
            || password.Length < 8
            || !Regex.IsMatch(password, @"\d")
            || !Regex.IsMatch(password, @"[$!@%&*#^()_\-+=\[\]{};:'"",.<>/?\\|`~]")
            || password != password.Trim())
        {
            throw new InvalidOperationException(
                "Password must be at least 8 characters, include a number and a special character, and have no leading/trailing spaces.");
        }
    }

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
