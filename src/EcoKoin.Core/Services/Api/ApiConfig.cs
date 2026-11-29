namespace EcoKoin.Services
{
    /// <summary>
    /// Decides how the app reaches its data. Order:
    /// 1. an explicit API address: environment variable <c>ECOKOIN_API_URL</c>, else <c>ApiBaseUrl</c> in <c>ecokoin.local.json</c>;
    /// 2. otherwise, if a database connection is configured (developer machine), talk to the database directly;
    /// 3. otherwise the built-in <see cref="DefaultBaseUrl"/>, so a normal user needs no configuration at all.
    /// The API address is not a secret (it is just where the app calls), so it is fine to ship it in the app.
    /// </summary>
    public static class ApiConfig
    {
        public const string BaseUrlVariable = "ECOKOIN_API_URL";

        /// <summary>Address of the deployed EcoKoin API. Override with <see cref="BaseUrlVariable"/> or ApiBaseUrl if it moves.</summary>
        public const string DefaultBaseUrl = "https://ecokoin-api-production.up.railway.app";

        /// <summary>True when an API address was set explicitly (environment variable or settings file).</summary>
        public static bool IsExplicit(LocalSettings? local = null)
            => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(BaseUrlVariable))
               || (local ?? LocalSettings.Current).ApiBaseUrl is not null;

        /// <summary>True when the app should use the API (explicit address, or no database connection to use directly).</summary>
        public static bool IsApiMode(LocalSettings? local = null)
            => IsExplicit(local) || DatabaseConfig.GetConnectionString(local) is null;

        /// <summary>
        /// The validated API address (always ending in "/"), or null when the app should use the database directly.
        /// Throws <see cref="InvalidOperationException"/> for an address that would send passwords in clear text:
        /// only https is accepted, plus http for this computer (localhost) during development.
        /// </summary>
        public static Uri? GetBaseUri(LocalSettings? local = null)
        {
            if (!IsApiMode(local))
                return null;

            string? raw = Environment.GetEnvironmentVariable(BaseUrlVariable)?.Trim();
            if (string.IsNullOrEmpty(raw))
                raw = (local ?? LocalSettings.Current).ApiBaseUrl;
            return Parse(string.IsNullOrEmpty(raw) ? DefaultBaseUrl : raw);
        }

        public static Uri Parse(string raw)
        {
            if (!Uri.TryCreate(raw.Trim(), UriKind.Absolute, out var uri))
                throw new InvalidOperationException($"{BaseUrlVariable} is not a valid address.");

            bool secure = uri.Scheme == Uri.UriSchemeHttps;
            bool localDev = uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback;
            if (!secure && !localDev)
                throw new InvalidOperationException($"{BaseUrlVariable} must start with https:// (http:// is only allowed for localhost).");

            string text = uri.AbsoluteUri;
            return text.EndsWith('/') ? uri : new Uri(text + "/");
        }

        /// <summary>Creates the shared connection for <paramref name="baseUri"/> with a sensible timeout.</summary>
        public static ApiConnection CreateConnection(Uri baseUri, HttpMessageHandler? handler = null)
        {
            var http = handler is null ? new HttpClient() : new HttpClient(handler);
            http.BaseAddress = baseUri;
            http.Timeout = TimeSpan.FromSeconds(20);
            return new ApiConnection(http);
        }
    }
}
