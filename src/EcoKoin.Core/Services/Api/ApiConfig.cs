namespace EcoKoin.Services
{
    /// <summary>
    /// Decides whether the app talks to the EcoKoin API. The address comes from the environment variable
    /// <c>ECOKOIN_API_URL</c>, else <c>ApiBaseUrl</c> in <c>ecokoin.local.json</c>. When neither is set the app falls
    /// back to the direct database mode used during development.
    /// </summary>
    public static class ApiConfig
    {
        public const string BaseUrlVariable = "ECOKOIN_API_URL";

        /// <summary>
        /// The validated API address (always ending in "/"), or null when no API is configured.
        /// Throws <see cref="InvalidOperationException"/> for an address that would send passwords in clear text:
        /// only https is accepted, plus http for this computer (localhost) during development.
        /// </summary>
        public static Uri? GetBaseUri(LocalSettings? local = null)
        {
            string? raw = Environment.GetEnvironmentVariable(BaseUrlVariable)?.Trim();
            if (string.IsNullOrEmpty(raw))
                raw = (local ?? LocalSettings.Current).ApiBaseUrl;
            return string.IsNullOrEmpty(raw) ? null : Parse(raw);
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
