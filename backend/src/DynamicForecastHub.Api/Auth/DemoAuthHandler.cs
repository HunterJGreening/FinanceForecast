using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace DynamicForecastHub.Api.Auth;

public static class DemoAuthDefaults
{
    public const string Scheme = "DemoAuth";
    public const string HeaderName = "X-Demo-User";
    public const string DefaultUser = "finance.analyst@demo.local";
}

public sealed class DemoAuthOptions : AuthenticationSchemeOptions
{
}

public sealed class DemoAuthHandler(
    IOptionsMonitor<DemoAuthOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<DemoAuthOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var user = Request.Headers[DemoAuthDefaults.HeaderName].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(user))
            user = DemoAuthDefaults.DefaultUser;

        var roles = ResolveRoles(user);
        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, user),
            new(ClaimTypes.NameIdentifier, user),
            new("upn", user)
        };
        claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));

        var identity = new ClaimsIdentity(claims, DemoAuthDefaults.Scheme);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, DemoAuthDefaults.Scheme);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }

    private static IEnumerable<string> ResolveRoles(string user)
    {
        if (user.Contains("executive", StringComparison.OrdinalIgnoreCase))
            return ["Executive", "Analyst"];
        if (user.Contains("analyst", StringComparison.OrdinalIgnoreCase))
            return ["Analyst", "Executive"];
        return ["Analyst"];
    }
}

public static class DemoAuthExtensions
{
    public static AuthenticationBuilder AddDemoAuth(this AuthenticationBuilder builder) =>
        builder.AddScheme<DemoAuthOptions, DemoAuthHandler>(DemoAuthDefaults.Scheme, _ => { });
}
