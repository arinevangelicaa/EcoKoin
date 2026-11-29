using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using EcoKoin.Contracts;

namespace EcoKoin.Services
{
    /// <summary>Raised when the API rejects a request. The message is safe to show to the user.</summary>
    public class ApiException : Exception
    {
        public ApiException(HttpStatusCode statusCode, string message) : base(message) => StatusCode = statusCode;

        public HttpStatusCode StatusCode { get; }
    }

    /// <summary>Raised when the access token is missing, expired or rejected. The user has to sign in again.</summary>
    public sealed class ApiUnauthorizedException : ApiException
    {
        public ApiUnauthorizedException(string message) : base(HttpStatusCode.Unauthorized, message) { }
    }

    /// <summary>
    /// One HTTP connection to the EcoKoin API plus the current access token. <see cref="ApiRepository"/>,
    /// <see cref="ApiAuthClient"/> and <see cref="ProxyWeatherProvider"/> share it so they all sign requests the same way.
    /// </summary>
    public sealed class ApiConnection
    {
        internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

        private readonly HttpClient _http;

        public ApiConnection(HttpClient http)
        {
            ArgumentNullException.ThrowIfNull(http);
            _http = http;
        }

        /// <summary>Bearer token sent with every request; null until the user signs in.</summary>
        public string? Token { get; set; }

        public bool IsSignedIn => !string.IsNullOrEmpty(Token);

        internal Task<T> GetAsync<T>(string url, CancellationToken ct) => SendAsync<T>(HttpMethod.Get, url, null, ct);

        internal Task<T> PostAsync<T>(string url, object? body, CancellationToken ct) => SendAsync<T>(HttpMethod.Post, url, body, ct);

        internal async Task PostAsync(string url, object? body, CancellationToken ct)
        {
            using var response = await SendRawAsync(HttpMethod.Post, url, body, ct).ConfigureAwait(false);
            await EnsureSuccessAsync(response, ct).ConfigureAwait(false);
        }

        private async Task<T> SendAsync<T>(HttpMethod method, string url, object? body, CancellationToken ct)
        {
            using var response = await SendRawAsync(method, url, body, ct).ConfigureAwait(false);
            await EnsureSuccessAsync(response, ct).ConfigureAwait(false);
            var result = await response.Content.ReadFromJsonAsync<T>(Json, ct).ConfigureAwait(false);
            return result ?? throw new ApiException(response.StatusCode, "Respons server kosong.");
        }

        internal Task<HttpResponseMessage> SendRawAsync(HttpMethod method, string url, object? body, CancellationToken ct)
        {
            var request = new HttpRequestMessage(method, url);
            if (IsSignedIn)
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
            if (body is not null)
                request.Content = JsonContent.Create(body, options: Json);
            return _http.SendAsync(request, ct);
        }

        internal static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken ct)
        {
            if (response.IsSuccessStatusCode)
                return;

            string message = await ReadErrorAsync(response, ct).ConfigureAwait(false);
            throw response.StatusCode == HttpStatusCode.Unauthorized && string.IsNullOrEmpty(message)
                ? new ApiUnauthorizedException("Sesi berakhir. Silakan masuk lagi.")
                : new ApiException(response.StatusCode, message);
        }

        private static async Task<string> ReadErrorAsync(HttpResponseMessage response, CancellationToken ct)
        {
            try
            {
                var error = await response.Content.ReadFromJsonAsync<ApiError>(Json, ct).ConfigureAwait(false);
                if (!string.IsNullOrWhiteSpace(error?.Message))
                    return error.Message;
            }
            catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException)
            {
                // Not an ApiError body (for example an empty 401); fall through to the generic message.
            }

            return response.StatusCode == HttpStatusCode.Unauthorized ? "" : $"Server menolak permintaan ({(int)response.StatusCode}).";
        }

        internal static string Date(DateOnly date) => date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        internal static string Time(DateTime time) =>
            Uri.EscapeDataString(DateTime.SpecifyKind(time, DateTimeKind.Unspecified).ToString("s", System.Globalization.CultureInfo.InvariantCulture));
    }
}
