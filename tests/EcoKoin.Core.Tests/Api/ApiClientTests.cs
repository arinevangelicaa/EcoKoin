using EcoKoin.Contracts;
using EcoKoin.Models;
using EcoKoin.Services;

namespace EcoKoin.Core.Tests.Api;

/// <summary>The real client classes talking to the real API, both running in memory.</summary>
public sealed class ApiClientTests : IDisposable
{
    private readonly ApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    private static DateOnly Today => ApiFactory.Today;

    private ApiConnection NewConnection() => new(_factory.CreateClient());

    private async Task<(ApiConnection Connection, ApiRepository Repo, string UserId, string Email)> SignedInAsync()
    {
        var connection = NewConnection();
        var auth = new ApiAuthClient(connection);
        string email = $"c-{Guid.NewGuid():N}@example.com";
        Assert.True(await auth.RegisterAsync(email, "long-enough-pw", "Client Test"));
        var login = await auth.LoginAsync(email, "long-enough-pw");
        return (connection, new ApiRepository(connection), login!.User.UserId, email);
    }

    [Fact]
    public async Task Auth_RegisterLoginAndRestore()
    {
        var connection = NewConnection();
        var auth = new ApiAuthClient(connection);

        Assert.True(await auth.RegisterAsync("restore@example.com", "long-enough-pw", "R"));
        Assert.False(await auth.RegisterAsync("restore@example.com", "long-enough-pw", "R")); // duplicate
        Assert.Null(await auth.LoginAsync("restore@example.com", "wrong-password"));
        Assert.False(connection.IsSignedIn);

        var login = await auth.LoginAsync("restore@example.com", "long-enough-pw");
        Assert.True(connection.IsSignedIn);

        var other = new ApiAuthClient(NewConnection());
        var restored = await other.RestoreAsync(login!.Token);
        Assert.Equal("restore@example.com", restored!.Email);
        Assert.Null(await new ApiAuthClient(NewConnection()).RestoreAsync("not-a-real-token"));
    }

    [Fact]
    public async Task Auth_ServerValidationMessage_SurfacesAsApiException()
    {
        var auth = new ApiAuthClient(NewConnection());

        var ex = await Assert.ThrowsAsync<ApiException>(() => auth.RegisterAsync("bad", "long-enough-pw", null));

        Assert.Contains("email", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Repository_WithoutSignIn_ThrowsApiUnauthorized()
    {
        var repo = new ApiRepository(NewConnection());

        await Assert.ThrowsAsync<ApiUnauthorizedException>(() => repo.GetTotalEcoKoinAsync("x"));
        Assert.Null(await repo.GetUserByUsernameAsync("someone@example.com"));
    }

    [Fact]
    public async Task Repository_QuestFlow_MatchesTheLocalRepositoryBehaviour()
    {
        var (_, repo, userId, _) = await SignedInAsync();

        var quests = await repo.EnsureDailyQuestsAsync(userId, Today);
        Assert.IsType<SleepQuest>(quests[0]);
        Assert.IsType<PowerSaverQuest>(quests[1]);
        Assert.IsType<WeatherAdaptiveQuest>(quests[2]);
        Assert.Equal(userId, quests[0].UserId);

        Assert.Equal(1, await repo.AddQuestProgressAsync(userId, QuestType.Sleep, Today, 1));
        Assert.True(await repo.TryClaimQuestAsync(userId, quests[0].QuestId, Today));
        Assert.False(await repo.TryClaimQuestAsync(userId, quests[0].QuestId, Today));

        Assert.Equal(quests[0].RewardCoin, await repo.GetTotalEcoKoinAsync(userId));
        Assert.Equal(quests[0].RewardCoin, await repo.GetKoinEarnedOnAsync(userId, Today));
        Assert.Equal(quests[0].RewardCoin, await repo.GetCoinsEarnedTodayAsync(userId, Today));

        var perDay = await repo.GetKoinEarnedPerDayAsync(userId, Today.AddDays(-2), Today);
        Assert.Equal(3, perDay.Count);
        Assert.Equal(quests[0].RewardCoin, perDay[^1].Koin);
        Assert.Empty(await repo.GetKoinEarnedPerDayAsync(userId, Today, Today.AddDays(-1)));

        var pet = await repo.GetOrCreatePetAsync(userId, Today);
        Assert.Equal(userId, pet.UserId);
    }

    [Fact]
    public async Task Repository_PowerSaverMinutes_AreRecordedAndSummed()
    {
        var (_, repo, userId, _) = await SignedInAsync();
        var quest = (await repo.EnsureDailyQuestsAsync(userId, Today)).OfType<PowerSaverQuest>().Single();
        long minute = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60;

        await repo.RecordPowerSaverMinuteAsync(userId, quest.QuestId, Today, minute);
        await repo.RecordPowerSaverMinuteAsync(userId, quest.QuestId, Today, minute + 1);

        Assert.Equal(2, await repo.GetPowerSaverMinutesAsync(userId, Today, Today));
        Assert.Equal(2, (await repo.GetDailyPowerSaverMinutesAsync(userId, Today, Today))[Today]);
        Assert.Equal(2, (await repo.EnsureDailyQuestsAsync(userId, Today)).OfType<PowerSaverQuest>().Single().CurrentProgress);
    }

    [Fact]
    public async Task Repository_Sessions_RoundTripWithTheSameTimes()
    {
        var (_, repo, userId, _) = await SignedInAsync();
        var schemes = await repo.GetPowerSchemesAsync();
        var start = DateTime.Now.AddHours(-3); // local time, as the desktop app records it
        start = new DateTime(start.Year, start.Month, start.Day, start.Hour, start.Minute, start.Second);
        var session = new PowerSession("sess-1", userId, schemes[0].SchemeId, start, start.AddHours(2), 55.5);

        await repo.SavePowerSessionAsync(session);

        var back = Assert.Single(await repo.GetPowerSessionsAsync(userId, start.AddHours(-1), start.AddHours(1)));
        Assert.Equal(start, back.StartTime);
        Assert.Equal(start.AddHours(2), back.EndTime);
        Assert.Equal(55.5, back.WattSaved);
        Assert.Single(await repo.GetWeeklyReportDataAsync(userId, DateTime.Now));
    }

    [Fact]
    public async Task Repository_GetUser_OnlyReturnsTheSignedInUser_WithoutAPasswordHash()
    {
        var (_, repo, userId, email) = await SignedInAsync();

        var me = await repo.GetUserByUsernameAsync(email);

        Assert.Equal(userId, me!.UserId);
        Assert.Equal("", me.PasswordHash);
        Assert.Null(await repo.GetUserByUsernameAsync("somebody-else@example.com"));
    }

    [Fact]
    public async Task Repository_DangerousWrites_AreNotSupported()
    {
        var (_, repo, userId, _) = await SignedInAsync();
        var user = User.Register("x@example.com", "pw-pw-pw-pw");
        var quest = (await repo.EnsureDailyQuestsAsync(userId, Today))[0];

        await Assert.ThrowsAsync<NotSupportedException>(() => repo.SaveUserAsync(user));
        await Assert.ThrowsAsync<NotSupportedException>(() => repo.UpdateUserProfileAsync(user));
        await Assert.ThrowsAsync<NotSupportedException>(() => repo.SaveQuestProgressAsync(quest));
    }

    [Fact]
    public async Task Repository_Rejections_BecomeApiExceptionWithServerMessage()
    {
        var (_, repo, userId, _) = await SignedInAsync();

        var ex = await Assert.ThrowsAsync<ApiException>(() => repo.EnsureDailyQuestsAsync(userId, Today.AddDays(-30)));

        Assert.Equal(System.Net.HttpStatusCode.BadRequest, ex.StatusCode);
    }

    [Fact]
    public async Task ProxyWeatherProvider_FeedsWeatherService_WithoutAnyApiKeyOnTheClient()
    {
        var (connection, _, _, _) = await SignedInAsync();
        var service = new WeatherService(new ProxyWeatherProvider(connection), new WeatherOptions { City = "Bandung" }, new SystemClock());

        var weather = await service.FetchCurrentWeatherAsync();

        Assert.Equal(70, weather.Cloudiness);
        Assert.Equal("Turunkan kecerahan ke 40%", service.GetBrightnessRecommendation(weather));
        Assert.Equal(1, _factory.Weather.Calls);
    }

    [Fact]
    public async Task ProxyWeatherProvider_WhenServerRejects_ThrowsWeatherUnavailable()
    {
        var provider = new ProxyWeatherProvider(NewConnection()); // not signed in -> 401

        await Assert.ThrowsAsync<WeatherUnavailableException>(() => provider.GetCurrentAsync("Bandung", DateTime.Now));
    }
}
