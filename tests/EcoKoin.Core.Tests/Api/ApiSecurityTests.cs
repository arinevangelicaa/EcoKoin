using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using EcoKoin.Api.Security;
using EcoKoin.Contracts;
using EcoKoin.Models;

namespace EcoKoin.Core.Tests.Api;

public sealed class ApiSecurityTests : IDisposable
{
    private readonly ApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Health_IsAnonymous()
    {
        var response = await _factory.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("/me")]
    [InlineData("/quests?date=2026-11-24")]
    [InlineData("/schemes")]
    [InlineData("/koin/total")]
    [InlineData("/weather?city=Jakarta")]
    public async Task ProtectedEndpoints_WithoutToken_Return401(string url)
    {
        var response = await _factory.CreateClient().GetAsync(url);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Token_Tampered_Returns401()
    {
        var (_, auth) = await _factory.SignUpAsync();
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token[..^3] + "abc");

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/me")).StatusCode);
    }

    [Fact]
    public async Task Token_SignedWithOtherSecret_Returns401()
    {
        var forged = new TokenService(new string('x', 40), TimeSpan.FromDays(1)).Create("any-user", "a@b.co").Token;
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", forged);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/me")).StatusCode);
    }

    [Fact]
    public async Task Token_Expired_Returns401()
    {
        var longAgo = DateTime.UtcNow.AddDays(-2);
        var expired = new TokenService(ApiFactory.Secret, TimeSpan.FromHours(1), () => longAgo).Create("any-user", "a@b.co").Token;
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", expired);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/me")).StatusCode);
    }

    [Fact]
    public async Task RegisterThenLogin_MeReturnsUser_AndNeverExposesPassword()
    {
        var (client, auth) = await _factory.SignUpAsync("Alice@Example.com", "s3cret-pass");

        var raw = await client.GetStringAsync("/me");
        var me = await client.GetFromJsonAsync<UserInfo>("/me");

        Assert.Equal("alice@example.com", me!.Email);
        Assert.Equal(auth.User.UserId, me.UserId);
        Assert.Equal(0, me.TotalEcoKoin);
        Assert.DoesNotContain("s3cret", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("hash", raw, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("not-an-email", "long-enough-pw")]
    [InlineData("a@b.co", "short")]
    [InlineData("", "long-enough-pw")]
    public async Task Register_InvalidInput_Returns400(string email, string password)
    {
        var response = await _factory.CreateClient().PostAsJsonAsync("/auth/register", new RegisterRequest(email, password, null));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Register_DuplicateEmail_Returns409()
    {
        var client = _factory.CreateClient();
        await client.PostAsJsonAsync("/auth/register", new RegisterRequest("dup@example.com", "long-enough-pw", null));

        var again = await client.PostAsJsonAsync("/auth/register", new RegisterRequest("DUP@example.com", "long-enough-pw", null));

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Login_WrongPasswordAndUnknownEmail_GiveTheSameAnswer()
    {
        await _factory.SignUpAsync("known@example.com", "long-enough-pw");
        var client = _factory.CreateClient();

        var wrong = await client.PostAsJsonAsync("/auth/login", new LoginRequest("known@example.com", "not-the-password"));
        var unknown = await client.PostAsJsonAsync("/auth/login", new LoginRequest("nobody@example.com", "not-the-password"));

        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        Assert.Equal(await wrong.Content.ReadAsStringAsync(), await unknown.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Login_TooManyWrongPasswords_LocksTheAccountEvenForTheRightPassword()
    {
        await _factory.SignUpAsync("locked@example.com", "long-enough-pw");
        var client = _factory.CreateClient();

        for (int i = 0; i < LoginThrottle.MaxFailures; i++)
            await client.PostAsJsonAsync("/auth/login", new LoginRequest("locked@example.com", "wrong-wrong"));
        var rightPassword = await client.PostAsJsonAsync("/auth/login", new LoginRequest("locked@example.com", "long-enough-pw"));

        Assert.Equal(HttpStatusCode.TooManyRequests, rightPassword.StatusCode);
    }

    [Fact]
    public async Task AuthEndpoints_AreRateLimitedPerClient()
    {
        using var limited = new ApiFactory(authPerMinute: 3);
        var client = limited.CreateClient();
        HttpStatusCode last = default;

        for (int i = 0; i < 5; i++)
            last = (await client.PostAsJsonAsync("/auth/login", new LoginRequest($"u{i}@example.com", "whatever-pw"))).StatusCode;

        Assert.Equal(HttpStatusCode.TooManyRequests, last);
    }

    [Fact]
    public async Task OversizedBody_IsRejected()
    {
        var client = _factory.CreateClient();
        var huge = new StringContent(new string('a', 200_000), System.Text.Encoding.UTF8, "application/json");

        var response = await client.PostAsync("/auth/register", huge);

        Assert.True((int)response.StatusCode >= 400);
    }

    [Fact]
    public void TokenService_RejectsShortSecret()
    {
        Assert.Throws<InvalidOperationException>(() => new TokenService("too-short", TimeSpan.FromDays(1)));
    }

    [Fact]
    public void LoginThrottle_LocksAfterMaxFailures_AndUnlocksAfterTheLockDuration()
    {
        var now = new DateTime(2026, 11, 25, 12, 0, 0, DateTimeKind.Utc);
        var throttle = new LoginThrottle(() => now);

        for (int i = 0; i < LoginThrottle.MaxFailures - 1; i++) throttle.RecordFailure("a");
        Assert.False(throttle.IsLocked("a"));
        throttle.RecordFailure("a");
        Assert.True(throttle.IsLocked("a"));
        Assert.False(throttle.IsLocked("someone-else"));

        now = now.Add(LoginThrottle.LockDuration).AddSeconds(1);
        Assert.False(throttle.IsLocked("a"));
    }

    [Fact]
    public void LoginThrottle_SuccessResetsTheCounter()
    {
        var throttle = new LoginThrottle(() => DateTime.UtcNow);
        for (int i = 0; i < LoginThrottle.MaxFailures - 1; i++) throttle.RecordFailure("a");

        throttle.RecordSuccess("a");
        throttle.RecordFailure("a");

        Assert.False(throttle.IsLocked("a"));
    }
}
