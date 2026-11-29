using System.Net;
using System.Net.Http.Json;
using EcoKoin.Contracts;
using EcoKoin.Models;

namespace EcoKoin.Core.Tests.Api;

public sealed class ApiEndpointTests : IDisposable
{
    private readonly ApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    private static string Q(DateOnly d) => d.ToString("yyyy-MM-dd");

    private static async Task<List<QuestDto>> QuestsAsync(HttpClient client)
        => (await client.GetFromJsonAsync<List<QuestDto>>($"/quests?date={Q(ApiFactory.Today)}"))!;

    private static async Task<ClaimResponse> ClaimAsync(HttpClient client, string questId)
        => (await (await client.PostAsync($"/quests/{questId}/claim?date={Q(ApiFactory.Today)}", null))
            .Content.ReadFromJsonAsync<ClaimResponse>())!;

    // ---- quests and coins ----

    [Fact]
    public async Task Quests_AreCreatedForToday_WithThreeTypes()
    {
        var (client, _) = await _factory.SignUpAsync();

        var quests = await QuestsAsync(client);

        Assert.Equal(3, quests.Count);
        Assert.Equal(new[] { QuestType.Sleep, QuestType.PowerSaver, QuestType.WeatherAdaptive }, quests.Select(q => q.Type));
        Assert.All(quests, q => Assert.False(q.IsClaimed));
    }

    [Fact]
    public async Task Quest_ProgressThenClaim_PaysTheRewardExactlyOnce()
    {
        var (client, _) = await _factory.SignUpAsync();
        var sleep = (await QuestsAsync(client)).Single(q => q.Type == QuestType.Sleep);

        Assert.False((await ClaimAsync(client, sleep.QuestId)).Claimed); // not complete yet

        var progress = await client.PostAsJsonAsync("/quests/progress", new AddProgressRequest(QuestType.Sleep, ApiFactory.Today, 1));
        Assert.Equal(1, (await progress.Content.ReadFromJsonAsync<ProgressResponse>())!.Progress);

        Assert.True((await ClaimAsync(client, sleep.QuestId)).Claimed);
        Assert.False((await ClaimAsync(client, sleep.QuestId)).Claimed); // second claim pays nothing
        Assert.Equal(sleep.RewardCoin, await client.GetFromJsonAsync<int>("/koin/total"));
    }

    [Fact]
    public async Task Quest_OfAnotherUser_CannotBeClaimed_AndNothingChanges()
    {
        var (alice, _) = await _factory.SignUpAsync();
        var (mallory, _) = await _factory.SignUpAsync();
        var aliceSleep = (await QuestsAsync(alice)).Single(q => q.Type == QuestType.Sleep);
        await alice.PostAsJsonAsync("/quests/progress", new AddProgressRequest(QuestType.Sleep, ApiFactory.Today, 1));
        await QuestsAsync(mallory);

        bool claimedByMallory = (await ClaimAsync(mallory, aliceSleep.QuestId)).Claimed;

        Assert.False(claimedByMallory);
        Assert.Equal(0, await mallory.GetFromJsonAsync<int>("/koin/total"));
        Assert.Equal(0, await alice.GetFromJsonAsync<int>("/koin/total"));
        Assert.False((await QuestsAsync(alice)).Single(q => q.Type == QuestType.Sleep).IsClaimed);
    }

    [Fact]
    public async Task Users_OnlySeeTheirOwnQuests()
    {
        var (alice, _) = await _factory.SignUpAsync();
        var (bob, _) = await _factory.SignUpAsync();

        var a = await QuestsAsync(alice);
        var b = await QuestsAsync(bob);

        Assert.Empty(a.Select(q => q.QuestId).Intersect(b.Select(q => q.QuestId)));
    }

    [Theory]
    [InlineData(-5)]
    [InlineData(5)]
    public async Task Quests_ForDatesFarFromToday_AreRejected(int offsetDays)
    {
        var (client, _) = await _factory.SignUpAsync();

        var response = await client.GetAsync($"/quests?date={Q(ApiFactory.Today.AddDays(offsetDays))}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(QuestType.PowerSaver, 1)]
    [InlineData(QuestType.Sleep, 0)]
    [InlineData(QuestType.Sleep, 1000)]
    public async Task Progress_InvalidRequests_AreRejected(QuestType type, int amount)
    {
        var (client, _) = await _factory.SignUpAsync();

        var response = await client.PostAsJsonAsync("/quests/progress", new AddProgressRequest(type, ApiFactory.Today, amount));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PowerSaverMinute_FarFromTheRealTime_IsRejected_AndNearIsAccepted()
    {
        var (client, _) = await _factory.SignUpAsync();
        var quest = (await QuestsAsync(client)).Single(q => q.Type == QuestType.PowerSaver);
        long nowMinute = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60;

        var faked = await client.PostAsJsonAsync("/quests/powersaver/minute", new PowerSaverMinuteRequest(quest.QuestId, ApiFactory.Today, nowMinute + 500));
        var real = await client.PostAsJsonAsync("/quests/powersaver/minute", new PowerSaverMinuteRequest(quest.QuestId, ApiFactory.Today, nowMinute));

        Assert.Equal(HttpStatusCode.BadRequest, faked.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, real.StatusCode);
        Assert.Equal(1, (await QuestsAsync(client)).Single(q => q.Type == QuestType.PowerSaver).CurrentProgress);
    }

    [Fact]
    public async Task Pet_IsCreatedForTheCaller()
    {
        var (client, _) = await _factory.SignUpAsync();

        var pet = await client.GetFromJsonAsync<PetDto>($"/pet?today={Q(ApiFactory.Today)}");

        Assert.Equal(PetState.Lemas, pet!.State);
    }

    // ---- power sessions ----

    private static SessionDto Session(string id, string scheme = "scheme-power-saver", double watt = 40, int hours = 2)
    {
        var start = DateTime.UtcNow.AddHours(-hours);
        return new SessionDto(id, scheme, DateTime.SpecifyKind(start, DateTimeKind.Unspecified),
            DateTime.SpecifyKind(start.AddHours(hours), DateTimeKind.Unspecified), watt);
    }

    private static async Task<List<SessionDto>> SessionsAsync(HttpClient client)
    {
        string from = DateTime.UtcNow.AddDays(-1).ToString("s"), to = DateTime.UtcNow.AddDays(1).ToString("s");
        return (await client.GetFromJsonAsync<List<SessionDto>>($"/sessions?from={from}&to={to}"))!;
    }

    [Fact]
    public async Task Session_SaveAndList_RoundTrips()
    {
        var (client, _) = await _factory.SignUpAsync();

        var save = await client.PostAsJsonAsync("/sessions", Session("s-1", watt: 12.5));

        Assert.Equal(HttpStatusCode.NoContent, save.StatusCode);
        var listed = Assert.Single(await SessionsAsync(client));
        Assert.Equal(12.5, listed.WattSaved);
        Assert.Equal("scheme-power-saver", listed.SchemeId);
    }

    [Fact]
    public async Task Session_WithTheSameIdFromAnotherUser_CannotOverwriteOrStealIt()
    {
        var (alice, _) = await _factory.SignUpAsync();
        var (mallory, _) = await _factory.SignUpAsync();
        await alice.PostAsJsonAsync("/sessions", Session("shared-id", watt: 10));

        var attack = await mallory.PostAsJsonAsync("/sessions", Session("shared-id", watt: 9999));

        Assert.Equal(HttpStatusCode.NoContent, attack.StatusCode);
        Assert.Equal(10, Assert.Single(await SessionsAsync(alice)).WattSaved); // Alice's row is untouched
        Assert.Equal(9999, Assert.Single(await SessionsAsync(mallory)).WattSaved); // Mallory only created her own row
    }

    [Theory]
    [InlineData("scheme-does-not-exist", 40, 2)]
    [InlineData("scheme-power-saver", -1, 2)]
    [InlineData("scheme-power-saver", 1e9, 2)]
    [InlineData("scheme-power-saver", 40, 30)]
    public async Task Session_Implausible_IsRejected(string scheme, double watt, int hours)
    {
        var (client, _) = await _factory.SignUpAsync();

        var response = await client.PostAsJsonAsync("/sessions", Session("s-bad", scheme, watt, hours));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await SessionsAsync(client));
    }

    [Fact]
    public async Task Session_WithInvalidId_IsRejected()
    {
        var (client, _) = await _factory.SignUpAsync();

        var response = await client.PostAsJsonAsync("/sessions", Session("bad id; drop table"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Schemes_AreListed()
    {
        var (client, _) = await _factory.SignUpAsync();

        var schemes = await client.GetFromJsonAsync<List<SchemeDto>>("/schemes");

        Assert.Contains(schemes!, s => s.SchemeId == "scheme-power-saver" && s.CpuMaxPerformance == 50);
    }

    // ---- weather proxy ----

    [Fact]
    public async Task Weather_IsServedFromTheServer_AndCachedPerCity()
    {
        var (client, _) = await _factory.SignUpAsync();

        var first = await client.GetFromJsonAsync<WeatherDto>("/weather?city=Yogyakarta");
        await client.GetFromJsonAsync<WeatherDto>("/weather?city=yogyakarta");

        Assert.Equal(70, first!.Cloudiness);
        Assert.Equal(1, _factory.Weather.Calls);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Jakarta&appid=steal")]
    [InlineData("<script>")]
    public async Task Weather_InvalidCity_IsRejected(string city)
    {
        var (client, _) = await _factory.SignUpAsync();

        var response = await client.GetAsync($"/weather?city={Uri.EscapeDataString(city)}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, _factory.Weather.Calls);
    }
}
