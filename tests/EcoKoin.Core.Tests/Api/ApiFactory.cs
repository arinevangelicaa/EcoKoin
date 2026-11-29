using System.Net.Http.Headers;
using System.Net.Http.Json;
using EcoKoin.Contracts;
using EcoKoin.Core.Tests.Support;
using EcoKoin.Models;
using EcoKoin.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace EcoKoin.Core.Tests.Api;

internal sealed class FakeWeatherProvider : IWeatherProvider
{
    public int Calls;

    public Task<WeatherData> GetCurrentAsync(string city, DateTime timestamp, CancellationToken ct = default)
    {
        Interlocked.Increment(ref Calls);
        return Task.FromResult(new WeatherData(27.5, 80, "Clouds", 70, timestamp));
    }
}

/// <summary>Runs the real API in memory against a throw-away SQLite file instead of the remote PostgreSQL.</summary>
internal sealed class ApiFactory : WebApplicationFactory<Program>
{
    public const string Secret = "test-secret-test-secret-test-secret-0123456789";

    private readonly TempDb _db = new();
    private readonly int _authPerMinute;

    public ApiFactory(int authPerMinute = 10_000) => _authPerMinute = authPerMinute;

    public FakeWeatherProvider Weather { get; } = new();

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        builder.UseSetting("ECOKOIN_JWT_SECRET", Secret);
        builder.UseSetting("ECOKOIN_RATE_AUTH_PER_MIN", _authPerMinute.ToString());
        builder.UseSetting("ECOKOIN_RATE_API_PER_MIN", "100000");
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IAppRepository>(_db.Repository);
            services.AddSingleton<IWeatherProvider>(Weather);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _db.Dispose();
    }

    public static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    /// <summary>Registers a new user and returns a client that is already signed in as that user.</summary>
    public async Task<(HttpClient Client, AuthResponse Auth)> SignUpAsync(string? email = null, string password = "correct-horse-1")
    {
        email ??= $"user-{Guid.NewGuid():N}@example.com";
        var anonymous = CreateClient();
        var reg = await anonymous.PostAsJsonAsync("/auth/register", new RegisterRequest(email, password, "Tester"));
        reg.EnsureSuccessStatusCode();
        var login = await anonymous.PostAsJsonAsync("/auth/login", new LoginRequest(email, password));
        login.EnsureSuccessStatusCode();
        var auth = (await login.Content.ReadFromJsonAsync<AuthResponse>())!;

        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return (client, auth);
    }
}
