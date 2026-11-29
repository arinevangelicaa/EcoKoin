using EcoKoin.Models;

namespace EcoKoin.Services
{
    /// <summary>
    /// Source of current weather. Implementations hide where the data comes from, so the client can
    /// call OpenWeatherMap directly during development and a backend proxy (which holds the API key)
    /// in production without touching <see cref="WeatherService"/>.
    /// </summary>
    public interface IWeatherProvider
    {
        /// <summary>
        /// Returns the current weather for <paramref name="city"/>, stamped with <paramref name="timestamp"/>.
        /// Every failure (network, bad status, malformed payload, missing configuration) is reported as
        /// <see cref="WeatherUnavailableException"/>. Cancellation is reported as <see cref="OperationCanceledException"/>.
        /// </summary>
        Task<WeatherData> GetCurrentAsync(string city, DateTime timestamp, CancellationToken ct = default);
    }
}
