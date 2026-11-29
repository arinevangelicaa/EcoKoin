using System.Text.Json;

namespace EcoKoin.Services
{
    /// <summary>
    /// Optional per-machine settings read from <c>ecokoin.local.json</c> next to the executable, so the app can be
    /// started by double-clicking it without setting environment variables first. The file holds secrets, so it is
    /// git-ignored; <c>ecokoin.local.json.example</c> in the repository shows its shape. Environment variables always
    /// take priority over this file.
    /// </summary>
    public sealed class LocalSettings
    {
        public const string FileName = "ecokoin.local.json";

        /// <summary>No settings at all (file missing or unreadable).</summary>
        public static LocalSettings Empty { get; } = new(null, null);

        public LocalSettings(string? databaseConnection, string? weatherApiKey, string? apiBaseUrl = null)
        {
            DatabaseConnection = Clean(databaseConnection);
            WeatherApiKey = Clean(weatherApiKey);
            ApiBaseUrl = Clean(apiBaseUrl);
        }

        /// <summary>Npgsql connection string (key=value format), or null when not set.</summary>
        public string? DatabaseConnection { get; }

        /// <summary>OpenWeatherMap API key, or null when not set.</summary>
        public string? WeatherApiKey { get; }

        /// <summary>Address of the EcoKoin API (not a secret), or null when the app should talk to the database directly.</summary>
        public string? ApiBaseUrl { get; }

        private static readonly Lazy<LocalSettings> Default = new(() => LoadFrom(AppContext.BaseDirectory));

        /// <summary>Settings from the file next to the running executable (loaded once).</summary>
        public static LocalSettings Current => Default.Value;

        /// <summary>
        /// Reads <c>ecokoin.local.json</c> from <paramref name="directory"/>. A missing or malformed file yields
        /// <see cref="Empty"/>; the file contents are never included in exceptions or messages.
        /// </summary>
        public static LocalSettings LoadFrom(string directory)
        {
            try
            {
                string path = Path.Combine(directory, FileName);
                if (!File.Exists(path))
                    return Empty;

                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                if (doc.RootElement.ValueKind != JsonValueKind.Object)
                    return Empty;

                return new LocalSettings(
                    ReadString(doc.RootElement, "DatabaseConnection"),
                    ReadString(doc.RootElement, "WeatherApiKey"),
                    ReadString(doc.RootElement, "ApiBaseUrl"));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                return Empty;
            }
        }

        private static string? ReadString(JsonElement root, string name)
            => root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

        private static string? Clean(string? value)
        {
            string? trimmed = value?.Trim();
            return string.IsNullOrEmpty(trimmed) ? null : trimmed;
        }
    }
}
