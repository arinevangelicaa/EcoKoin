using System.Net;
using System.Net.Http.Json;
using EcoKoin.Contracts;

namespace EcoKoin.Services
{
    /// <summary>Register and sign in through the API. A successful sign-in stores the token on the shared connection.</summary>
    public sealed class ApiAuthClient
    {
        private readonly ApiConnection _connection;

        public ApiAuthClient(ApiConnection connection) => _connection = connection;

        /// <summary>True when the account was created; false when the email is already registered.</summary>
        public async Task<bool> RegisterAsync(string email, string password, string? displayName, CancellationToken ct = default)
        {
            using var response = await _connection.SendRawAsync(HttpMethod.Post, "auth/register",
                new RegisterRequest(email, password, displayName), ct).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.Conflict)
                return false;

            await ApiConnection.EnsureSuccessAsync(response, ct).ConfigureAwait(false);
            return true;
        }

        /// <summary>Returns the signed-in user, or null when the email or password is wrong.</summary>
        public async Task<AuthResponse?> LoginAsync(string email, string password, CancellationToken ct = default)
        {
            using var response = await _connection.SendRawAsync(HttpMethod.Post, "auth/login",
                new LoginRequest(email, password), ct).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.Unauthorized)
                return null;

            await ApiConnection.EnsureSuccessAsync(response, ct).ConfigureAwait(false);
            var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(ApiConnection.Json, ct).ConfigureAwait(false);
            if (auth is null)
                throw new ApiException(response.StatusCode, "Respons server kosong.");

            _connection.Token = auth.Token;
            return auth;
        }

        /// <summary>Uses a token saved by "Ingat saya". Returns the user, or null when the token is no longer valid.</summary>
        public async Task<UserInfo?> RestoreAsync(string token, CancellationToken ct = default)
        {
            _connection.Token = token;
            try
            {
                return await _connection.GetAsync<UserInfo>("me", ct).ConfigureAwait(false);
            }
            catch (ApiUnauthorizedException)
            {
                _connection.Token = null;
                return null;
            }
        }

        /// <summary>Checks that the server is reachable (no sign-in needed). Throws when it is not.</summary>
        public async Task PingAsync(CancellationToken ct = default)
        {
            using var response = await _connection.SendRawAsync(HttpMethod.Get, "health", null, ct).ConfigureAwait(false);
            await ApiConnection.EnsureSuccessAsync(response, ct).ConfigureAwait(false);
        }

        public void SignOut() => _connection.Token = null;
    }
}
