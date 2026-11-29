using System.Collections.Concurrent;
using EcoKoin.Models;
using EcoKoin.Services;

namespace EcoKoin.Api.Security;

/// <summary>
/// Server side of the weather proxy. Holds the OpenWeatherMap key (never sent to clients) and caches each city for
/// <see cref="WeatherOptions.CacheMinutes"/>, so many users cost about one upstream call per city per interval.
/// </summary>
public sealed class WeatherGateway
{
    private const int MaxCities = 200;

    private readonly IWeatherProvider _provider;
    private readonly IClock _clock;
    private readonly int _cacheMinutes;
    private readonly ConcurrentDictionary<string, WeatherService> _services = new(StringComparer.OrdinalIgnoreCase);

    public WeatherGateway(IWeatherProvider provider, IClock clock, int cacheMinutes = 10)
    {
        _provider = provider;
        _clock = clock;
        _cacheMinutes = cacheMinutes;
    }

    /// <summary>Throws <see cref="WeatherUnavailableException"/> when the data cannot be fetched or too many cities are cached.</summary>
    public Task<WeatherData> GetAsync(string city, CancellationToken ct)
    {
        if (!_services.TryGetValue(city, out var service))
        {
            if (_services.Count >= MaxCities)
                throw new WeatherUnavailableException("Too many distinct cities requested.");
            service = _services.GetOrAdd(city, c =>
                new WeatherService(_provider, new WeatherOptions { City = c, CacheMinutes = _cacheMinutes }, _clock));
        }

        return service.FetchCurrentWeatherAsync(ct);
    }
}
