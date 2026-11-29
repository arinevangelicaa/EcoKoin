using System.Net.Http;
using EcoKoin.Contracts;
using EcoKoin.Models;

namespace EcoKoin.Services
{
    /// <summary>
    /// Gets weather from the EcoKoin API, which holds the OpenWeatherMap key and caches per city.
    /// The desktop app never needs (or sees) the weather API key when it uses this provider.
    /// </summary>
    public sealed class ProxyWeatherProvider : IWeatherProvider
    {
        private readonly ApiConnection _connection;

        public ProxyWeatherProvider(ApiConnection connection) => _connection = connection;

        public async Task<WeatherData> GetCurrentAsync(string city, DateTime timestamp, CancellationToken ct = default)
        {
            try
            {
                var dto = await _connection.GetAsync<WeatherDto>($"weather?city={Uri.EscapeDataString(city)}", ct).ConfigureAwait(false);
                return new WeatherData(dto.Temperature, dto.Humidity, dto.Condition, dto.Cloudiness, timestamp);
            }
            catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException or OperationCanceledException)
            {
                if (ct.IsCancellationRequested)
                    throw;
                throw new WeatherUnavailableException("Weather data is unavailable.", ex);
            }
        }
    }
}
