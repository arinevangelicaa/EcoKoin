using System.Net;
using EcoKoin.Models;
using EcoKoin.Services;

namespace EcoKoin.Core.Tests.Services;

public class WeatherProviderSeamTests
{
    private static readonly DateTime T0 = new(2026, 11, 20, 9, 0, 0);

    private sealed class FakeProvider : IWeatherProvider
    {
        public int Calls { get; private set; }
        public string? LastCity { get; private set; }
        public Func<WeatherData> Next { get; set; } = () => new WeatherData(30, 70, "Clear", 10, T0);

        public Task<WeatherData> GetCurrentAsync(string city, DateTime timestamp, CancellationToken ct = default)
        {
            Calls++;
            LastCity = city;
            return Task.FromResult(Next() with { Timestamp = timestamp });
        }
    }

    private sealed class FailingProvider : IWeatherProvider
    {
        public Task<WeatherData> GetCurrentAsync(string city, DateTime timestamp, CancellationToken ct = default)
            => throw new WeatherUnavailableException("down");
    }

    [Fact]
    public async Task Service_UsesInjectedProvider_AndPassesCityAndClockTime()
    {
        var provider = new FakeProvider();
        var svc = new WeatherService(provider, new WeatherOptions { City = "Bandung" }, new FakeClock(T0));

        var data = await svc.FetchCurrentWeatherAsync();

        Assert.Equal("Bandung", provider.LastCity);
        Assert.Equal(T0, data.Timestamp);
        Assert.Equal(10, data.Cloudiness);
    }

    [Fact]
    public async Task Service_CachesProviderResult_WithinCacheWindow()
    {
        var provider = new FakeProvider();
        var clock = new FakeClock(T0);
        var svc = new WeatherService(provider, new WeatherOptions { CacheMinutes = 10 }, clock);

        await svc.FetchCurrentWeatherAsync();
        clock.Now = T0.AddMinutes(9);
        await svc.FetchCurrentWeatherAsync();
        Assert.Equal(1, provider.Calls);

        clock.Now = T0.AddMinutes(10);
        await svc.FetchCurrentWeatherAsync();
        Assert.Equal(2, provider.Calls);
    }

    [Fact]
    public async Task Service_ProviderFailure_NoCache_Throws()
    {
        var svc = new WeatherService(new FailingProvider(), new WeatherOptions(), new FakeClock(T0));

        await Assert.ThrowsAsync<WeatherUnavailableException>(() => svc.FetchCurrentWeatherAsync());
    }

    [Fact]
    public async Task Service_ProviderFailure_AfterSuccess_ReturnsLastCache()
    {
        var provider = new SwitchableProvider();
        var clock = new FakeClock(T0);
        var svc = new WeatherService(provider, new WeatherOptions { CacheMinutes = 10 }, clock);

        var first = await svc.FetchCurrentWeatherAsync();
        provider.Fail = true;
        clock.Now = T0.AddMinutes(30);

        Assert.Equal(first, await svc.FetchCurrentWeatherAsync());
    }

    private sealed class SwitchableProvider : IWeatherProvider
    {
        public bool Fail { get; set; }

        public Task<WeatherData> GetCurrentAsync(string city, DateTime timestamp, CancellationToken ct = default)
            => Fail
                ? throw new WeatherUnavailableException("down")
                : Task.FromResult(new WeatherData(30, 70, "Clear", 10, timestamp));
    }

    [Fact]
    public async Task OpenWeatherMapProvider_MapsJson_AndStampsGivenTime()
    {
        var handler = new StubHttpHandler
        {
            Respond = _ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"weather":[{"main":"Rain"}],"main":{"temp":24.5,"humidity":90},"clouds":{"all":88}}""")
            }
        };
        IWeatherProvider provider = new OpenWeatherMapProvider(new HttpClient(handler), new WeatherOptions { ApiKey = "KEY" });

        var data = await provider.GetCurrentAsync("Medan", T0);

        Assert.Equal(new WeatherData(24.5, 90, "Rain", 88, T0), data);
        Assert.Contains("q=Medan", handler.Requests[0].AbsoluteUri);
    }

    [Fact]
    public async Task OpenWeatherMapProvider_MissingKey_ThrowsWithoutHttpCall()
    {
        var handler = new StubHttpHandler();
        var provider = new OpenWeatherMapProvider(new HttpClient(handler), new WeatherOptions { ApiKey = " " });

        await Assert.ThrowsAsync<WeatherUnavailableException>(() => provider.GetCurrentAsync("Medan", T0));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task OpenWeatherMapProvider_BadStatus_ThrowsWeatherUnavailable()
    {
        var handler = new StubHttpHandler { Respond = _ => new HttpResponseMessage(HttpStatusCode.Unauthorized) };
        var provider = new OpenWeatherMapProvider(new HttpClient(handler), new WeatherOptions { ApiKey = "KEY" });

        await Assert.ThrowsAsync<WeatherUnavailableException>(() => provider.GetCurrentAsync("Medan", T0));
    }
}
