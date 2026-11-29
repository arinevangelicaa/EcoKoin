using System.Net;
using System.Threading.RateLimiting;
using EcoKoin.Api.Endpoints;
using EcoKoin.Api.Security;
using EcoKoin.Contracts;
using EcoKoin.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection.Extensions;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// Request bodies here are tiny; refuse anything big before it is read.
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 64 * 1024);

// ---- Secrets and settings come only from environment variables (or the test host). Nothing is in the repository. ----
var tokens = new TokenService(
    config["ECOKOIN_JWT_SECRET"] ?? "",
    TimeSpan.FromDays(int.TryParse(config["ECOKOIN_TOKEN_DAYS"], out int days) && days is > 0 and <= 30 ? days : 7));
builder.Services.AddSingleton(tokens);
builder.Services.AddSingleton<LoginThrottle>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IClock, SystemClock>();

// Tests replace this registration; in production it is PostgresRepository from ECOKOIN_DB_CONNECTION.
builder.Services.TryAddSingleton<IAppRepository>(_ => DatabaseConfig.CreateFromEnvironment());

builder.Services.AddSingleton<IWeatherProvider>(sp =>
    new OpenWeatherMapProvider(new HttpClient { Timeout = TimeSpan.FromSeconds(10) },
        new WeatherOptions { ApiKey = config["ECOKOIN_WEATHER_API_KEY"] ?? "" }));
builder.Services.AddSingleton<WeatherGateway>(sp =>
    new WeatherGateway(sp.GetRequiredService<IWeatherProvider>(), sp.GetRequiredService<IClock>()));

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.MapInboundClaims = false; // keep "sub" and "email" as written in the token
    o.TokenValidationParameters = tokens.ValidationParameters;
});
builder.Services.AddAuthorization();

int AuthPerMinute() => int.TryParse(config["ECOKOIN_RATE_AUTH_PER_MIN"], out int v) && v > 0 ? v : 10;
int ApiPerMinute() => int.TryParse(config["ECOKOIN_RATE_API_PER_MIN"], out int v) && v > 0 ? v : 240;
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("auth", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = AuthPerMinute(), Window = TimeSpan.FromMinutes(1) }));
    o.AddPolicy("api", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.User.FindFirst("sub")?.Value ?? ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = ApiPerMinute(), Window = TimeSpan.FromMinutes(1) }));
});

// Behind the hosting provider's proxy the real client address is in X-Forwarded-For.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

var app = builder.Build();

app.UseForwardedHeaders();

// Never leak exception details or stack traces to callers.
app.UseExceptionHandler(handler => handler.Run(async context =>
{
    var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("EcoKoin.Api");
    var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
    logger.LogError("Unhandled {ExceptionType} on {Path}", exception?.GetType().Name, context.Request.Path);

    context.Response.StatusCode = exception is ArgumentException or InvalidOperationException
        ? StatusCodes.Status400BadRequest
        : StatusCodes.Status500InternalServerError;
    await context.Response.WriteAsJsonAsync(new ApiError(context.Response.StatusCode == 400
        ? "Permintaan tidak valid." : "Terjadi kesalahan pada server."));
}));

app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapAuth();
app.MapUserApi();

// Create the tables on first start (idempotent). A failure here stops the server with a clear log line.
await app.Services.GetRequiredService<IAppRepository>().InitializeDatabaseAsync();

app.Run();

public partial class Program { }
