using System.Security.Claims;
using DynamicForecastHub.Api.Auth;
using DynamicForecastHub.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace DynamicForecastHub.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    IAuthService auth,
    IHostEnvironment env,
    AuthCookieService cookies) : ControllerBase
{
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] AuthRegisterRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await auth.RegisterAsync(request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] AuthLoginRequest request, CancellationToken ct)
    {
        try
        {
            var result = await auth.LoginAsync(request, ct);
            return Ok(ApplySession(result));
        }
        catch (InvalidOperationException ex)
        {
            return Unauthorized(new { message = ex.Message });
        }
    }

    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(
        [FromBody] AuthForgotPasswordRequest request, CancellationToken ct)
    {
        var result = await auth.ForgotPasswordAsync(request, env.IsDevelopment(), ct);
        return Ok(result);
    }

    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(
        [FromBody] AuthResetPasswordRequest request, CancellationToken ct)
    {
        try
        {
            await auth.ResetPasswordAsync(request, ct);
            return Ok(new { message = "Password updated. You can log in now." });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("confirm-email")]
    public async Task<IActionResult> ConfirmEmail(
        [FromBody] AuthConfirmEmailRequest request, CancellationToken ct)
    {
        try
        {
            await auth.ConfirmEmailAsync(request, ct);
            return Ok(new { message = "Email confirmed. You can log in now." });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    [HttpPost("resend-confirmation")]
    public async Task<IActionResult> ResendConfirmation(
        [FromBody] AuthResendConfirmationRequest request, CancellationToken ct)
    {
        await auth.ResendConfirmationAsync(request, ct);
        return Ok(new { message = "If that email needs confirmation, a new code was sent." });
    }

    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh(CancellationToken ct)
    {
        try
        {
            var refresh = cookies.GetRefreshToken();
            var result = await auth.RefreshAsync(refresh ?? "", ct);
            return Ok(ApplySession(result));
        }
        catch (InvalidOperationException ex)
        {
            cookies.ClearSessionCookies();
            return Unauthorized(new { message = ex.Message });
        }
    }

    [AllowAnonymous]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        var idValue = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        Guid.TryParse(idValue, out var userId);
        await auth.LogoutAsync(userId, cookies.GetRefreshToken(), ct);
        cookies.ClearSessionCookies();
        return Ok(new { message = "Signed out." });
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> Me(CancellationToken ct)
    {
        var idValue = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        if (!Guid.TryParse(idValue, out var userId))
            return Unauthorized();

        var me = await auth.GetMeAsync(userId, ct);
        return me is null ? NotFound() : Ok(me);
    }

    [Authorize]
    [EnableRateLimiting("auth")]
    [HttpPost("mfa/setup")]
    public async Task<IActionResult> MfaSetup(CancellationToken ct)
    {
        try
        {
            var userId = RequireUserId();
            return Ok(await auth.MfaSetupAsync(userId, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [Authorize]
    [EnableRateLimiting("auth")]
    [HttpPost("mfa/enable")]
    public async Task<IActionResult> MfaEnable([FromBody] AuthMfaEnableRequest request, CancellationToken ct)
    {
        try
        {
            var userId = RequireUserId();
            return Ok(await auth.MfaEnableAsync(userId, request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [Authorize]
    [EnableRateLimiting("auth")]
    [HttpPost("mfa/disable")]
    public async Task<IActionResult> MfaDisable([FromBody] AuthMfaDisableRequest request, CancellationToken ct)
    {
        try
        {
            var userId = RequireUserId();
            await auth.MfaDisableAsync(userId, request, ct);
            return Ok(new { message = "MFA disabled." });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    [HttpPost("mfa/verify")]
    public async Task<IActionResult> MfaVerify([FromBody] AuthMfaVerifyRequest request, CancellationToken ct)
    {
        try
        {
            var result = await auth.MfaVerifyAsync(request, ct);
            return Ok(ApplySession(result));
        }
        catch (InvalidOperationException ex)
        {
            return Unauthorized(new { message = ex.Message });
        }
    }

    private object ApplySession(AuthLoginResult result)
    {
        if (!result.MfaRequired
            && !string.IsNullOrEmpty(result.AccessToken)
            && !string.IsNullOrEmpty(result.RefreshToken))
        {
            cookies.SetSessionCookies(result.AccessToken, result.RefreshToken);
        }

        return new
        {
            mfaRequired = result.MfaRequired,
            mfaToken = result.MfaToken,
            session = result.Session is null
                ? null
                : new
                {
                    userId = result.Session.UserId,
                    email = result.Session.Email,
                    displayName = result.Session.DisplayName,
                    phoneNumber = result.Session.PhoneNumber,
                    subscriptionPlan = result.Session.SubscriptionPlan,
                    mfaEnabled = result.Session.MfaEnabled,
                    emailConfirmed = result.Session.EmailConfirmed,
                },
        };
    }

    private Guid RequireUserId()
    {
        var idValue = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        if (!Guid.TryParse(idValue, out var userId))
            throw new InvalidOperationException("Not authenticated.");
        return userId;
    }
}
