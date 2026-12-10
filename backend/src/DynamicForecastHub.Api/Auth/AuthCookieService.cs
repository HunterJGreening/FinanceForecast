namespace DynamicForecastHub.Api.Auth;

public sealed class AuthCookieService(IHostEnvironment env, IHttpContextAccessor http)
{
    public void SetSessionCookies(string accessToken, string refreshToken)
    {
        var ctx = http.HttpContext ?? throw new InvalidOperationException("No HTTP context.");
        var secure = ctx.Request.IsHttps || !env.IsDevelopment();
        var accessOpts = BuildOptions(TimeSpan.FromMinutes(20), secure);
        var refreshOpts = BuildOptions(TimeSpan.FromDays(14), secure);
        ctx.Response.Cookies.Append(AuthCookieNames.Access, accessToken, accessOpts);
        ctx.Response.Cookies.Append(AuthCookieNames.Refresh, refreshToken, refreshOpts);
    }

    public void ClearSessionCookies()
    {
        var ctx = http.HttpContext;
        if (ctx is null) return;
        var secure = ctx.Request.IsHttps || !env.IsDevelopment();
        var opts = BuildOptions(TimeSpan.FromDays(-1), secure);
        ctx.Response.Cookies.Append(AuthCookieNames.Access, string.Empty, opts);
        ctx.Response.Cookies.Append(AuthCookieNames.Refresh, string.Empty, opts);
    }

    public string? GetRefreshToken() =>
        http.HttpContext?.Request.Cookies[AuthCookieNames.Refresh];

    private static CookieOptions BuildOptions(TimeSpan maxAge, bool secure) => new()
    {
        HttpOnly = true,
        Secure = secure,
        SameSite = SameSiteMode.Lax,
        Path = "/",
        MaxAge = maxAge,
        IsEssential = true,
    };
}
