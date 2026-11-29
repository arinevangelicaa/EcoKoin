using EcoKoin.Models;

namespace EcoKoin.Services
{
    /// <summary>
    /// Spec: docs/03-domain-model.md (WeatherService). Caches the latest <see cref="WeatherData"/> for CacheMinutes and
    /// computes the brightness recommendation. Where the data comes from is decided by the <see cref="IWeatherProvider"/>.
    /// </summary>
    public class WeatherService
    {
        private readonly IWeatherProvider _provider;
        private readonly WeatherOptions _options;
        private readonly IClock _clock;

        private WeatherData? _cache;
        private DateTime _cachedAt;

        public WeatherService(IWeatherProvider provider, WeatherOptions options, IClock clock)
        {
            _provider = provider;
            _options = options;
            _clock = clock;
        }

        /// <summary>Convenience constructor that calls OpenWeatherMap directly with <c>options.ApiKey</c>.</summary>
        public WeatherService(HttpClient http, WeatherOptions options, IClock clock)
            : this(new OpenWeatherMapProvider(http, options), options, clock)
        {
        }

        /// <summary>Cache lifetime in minutes (data older than this is considered stale).</summary>
        public int CacheMinutes => _options.CacheMinutes;

        /// <summary>Synchronous wrapper over <see cref="FetchCurrentWeatherAsync"/>.</summary>
        public WeatherData FetchCurrentWeather()
        {
            return FetchCurrentWeatherAsync().GetAwaiter().GetResult();
        }

        /// <summary>
        /// Within CacheMinutes returns the cache. Otherwise asks the provider. On failure returns the last cache if any,
        /// else throws <see cref="WeatherUnavailableException"/>.
        /// </summary>
        public async Task<WeatherData> FetchCurrentWeatherAsync(CancellationToken ct = default)
        {
            var now = _clock.Now;
            if (_cache is not null && now - _cachedAt < TimeSpan.FromMinutes(_options.CacheMinutes))
                return _cache;

            try
            {
                var data = await _provider.GetCurrentAsync(_options.City, now, ct).ConfigureAwait(false);
                _cache = data;
                _cachedAt = now;
                return data;
            }
            catch (WeatherUnavailableException)
            {
                if (_cache is not null)
                    return _cache;
                throw;
            }
        }

        /// <summary>Cloudiness &gt;= 60: "Turunkan kecerahan ke 40%"; 30..59: "Turunkan kecerahan ke 60%"; &lt; 30: "Kecerahan sudah optimal".</summary>
        public string GetBrightnessRecommendation(WeatherData data)
        {
            ArgumentNullException.ThrowIfNull(data);
            if (data.Cloudiness >= 60) return "Turunkan kecerahan ke 40%";
            if (data.Cloudiness >= 30) return "Turunkan kecerahan ke 60%";
            return "Kecerahan sudah optimal";
        }
    }
}
