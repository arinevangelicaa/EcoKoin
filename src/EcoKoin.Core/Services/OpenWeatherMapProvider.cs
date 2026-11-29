using System.Text.Json;
using EcoKoin.Models;

namespace EcoKoin.Services
{
    /// <summary>
    /// Calls OpenWeatherMap directly with an API key held by the caller. Fine for development and tests;
    /// a shipped client should use a provider that talks to a backend which owns the key instead.
    /// </summary>
    public class OpenWeatherMapProvider : IWeatherProvider
    {
        private readonly HttpClient _http;
        private readonly WeatherOptions _options;

        public OpenWeatherMapProvider(HttpClient http, WeatherOptions options)
        {
            _http = http;
            _options = options;
        }

        /// <summary>GET {BaseUrl}?q={city}&amp;units=metric&amp;appid={ApiKey}; maps main.temp, main.humidity, weather[0].main, clouds.all.</summary>
        public async Task<WeatherData> GetCurrentAsync(string city, DateTime timestamp, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(_options.ApiKey))
                throw new WeatherUnavailableException("Weather API key is not configured (ECOKOIN_WEATHER_API_KEY).");

            try
            {
                var url = $"{_options.BaseUrl}?q={Uri.EscapeDataString(city)}&units=metric&appid={Uri.EscapeDataString(_options.ApiKey)}";
                using var response = await _http.GetAsync(url, ct).ConfigureAwait(false);
                response.EnsureSuccessStatusCode();

                var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                return Parse(json, timestamp);
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException or KeyNotFoundException
                                        or InvalidOperationException or FormatException or IndexOutOfRangeException
                                        or TaskCanceledException or OperationCanceledException)
            {
                if (ct.IsCancellationRequested)
                    throw;
                throw new WeatherUnavailableException("Weather data is unavailable.", ex);
            }
        }

        private static WeatherData Parse(string json, DateTime timestamp)
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            double temp = root.GetProperty("main").GetProperty("temp").GetDouble();
            int humidity = root.GetProperty("main").GetProperty("humidity").GetInt32();
            string condition = root.GetProperty("weather")[0].GetProperty("main").GetString() ?? "";
            int clouds = root.GetProperty("clouds").GetProperty("all").GetInt32();

            return new WeatherData(temp, humidity, condition, clouds, timestamp);
        }
    }
}
