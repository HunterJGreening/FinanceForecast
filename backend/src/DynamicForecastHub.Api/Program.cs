using DynamicForecastHub.Api.Auth;
using DynamicForecastHub.Application;
using DynamicForecastHub.Infrastructure;
using DynamicForecastHub.Infrastructure.Persistence;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.UseUrls("http://0.0.0.0:5289");

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddAuthentication(DemoAuthDefaults.Scheme)
    .AddDemoAuth();
builder.Services.AddAuthorization();

builder.Services.AddControllers()
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Dynamic Forecast Hub API",
        Version = "v1",
        Description = "Demo mode uses X-Demo-User header (default finance.analyst@demo.local). IEntraTokenValidator is stubbed for production swap."
    });
    c.AddSecurityDefinition("DemoAuth", new OpenApiSecurityScheme
    {
        Description = "Demo user email",
        Name = DemoAuthDefaults.HeaderName,
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey
    });
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
        policy.SetIsOriginAllowed(origin =>
            {
                if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri)) return false;
                if (uri.Scheme != "http" && uri.Scheme != "https") return false;
                // Dev: allow localhost and private LAN hosts (phone on same Wi‑Fi).
                if (uri.Host is "localhost" or "127.0.0.1" or "::1") return true;
                if (System.Net.IPAddress.TryParse(uri.Host, out var ip))
                {
                    var bytes = ip.GetAddressBytes();
                    if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                    {
                        return bytes[0] == 10
                            || (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
                            || (bytes[0] == 192 && bytes[1] == 168);
                    }
                }
                return false;
            })
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithExposedHeaders("X-Rows-Updated", "Content-Disposition"));
});

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok", mode = "demo" }));

try
{
    await DbSeeder.SeedAsync(app.Services);
}
catch (Exception ex)
{
    app.Logger.LogError(ex, "Database seed failed. Ensure Postgres is running on port 5433 (docker compose up -d).");
}

app.Run();

public partial class Program;
