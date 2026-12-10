namespace DynamicForecastHub.Domain.Entities;

public class AppUser
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Email { get; set; } = string.Empty;
    public string NormalizedEmail { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? NormalizedPhone { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>starter | growth | scale</summary>
    public string SubscriptionPlan { get; set; } = "starter";

    /// <summary>Stored payment metadata only — never full PAN or CVV. Reserved for future Stripe.</summary>
    public string? CardBrand { get; set; }
    public string? CardLast4 { get; set; }
    public int? CardExpMonth { get; set; }
    public int? CardExpYear { get; set; }
    public string? BillingName { get; set; }

    public string? PasswordResetTokenHash { get; set; }
    public DateTimeOffset? PasswordResetExpiresAt { get; set; }

    public bool EmailConfirmed { get; set; }
    public string? EmailConfirmTokenHash { get; set; }
    public DateTimeOffset? EmailConfirmExpiresAt { get; set; }

    public int FailedLoginCount { get; set; }
    public DateTimeOffset? LockoutEndUtc { get; set; }

    public bool MfaEnabled { get; set; }
    public string? MfaSecretProtected { get; set; }
    public string? MfaRecoveryCodeHashesJson { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
