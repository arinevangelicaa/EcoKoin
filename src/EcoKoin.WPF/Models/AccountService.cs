using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using EcoKoin.Models;
using EcoKoin.Services;

namespace EcoKoin.WPF.Models
{
    /// <summary>
    /// Akun pengguna. Dua mode: lewat EcoKoin API (<see cref="AccountService(ApiConnection, string?)"/>, mode produksi:
    /// aplikasi tidak memegang password database) atau langsung ke <see cref="IAppRepository"/> (mode pengembangan).
    /// File sesi "Ingat saya" tidak pernah menyimpan kata sandi atau hash. Pada mode API file itu berisi token akses
    /// yang dienkripsi dengan Windows DPAPI (hanya bisa dibuka oleh akun Windows yang sama) dan waktu kedaluwarsa.
    /// </summary>
    internal sealed class AccountService
    {
        private const string SessionFileName = "session.json";
        private static readonly TimeSpan SessionLifetime = TimeSpan.FromDays(7);

        private readonly IAppRepository _repository;
        private readonly ApiAuthClient? _auth;
        private readonly string _sessionDirectory;
        private readonly SemaphoreSlim _initializationLock = new(1, 1);
        private bool _initialized;

        public AccountService(IAppRepository repository, string? sessionDirectory = null)
        {
            ArgumentNullException.ThrowIfNull(repository);
            _repository = repository;
            _sessionDirectory = sessionDirectory ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EcoKoin");
        }

        /// <summary>Mode API: semua data lewat server; aplikasi hanya membawa token akses.</summary>
        public AccountService(ApiConnection connection, string? sessionDirectory = null)
            : this(new ApiRepository(connection), sessionDirectory)
        {
            _auth = new ApiAuthClient(connection);
        }

        /// <summary>
        /// Repository yang sudah diinisialisasi (skema dibuat saat startup lewat <see cref="InitializeAsync"/>).
        /// Dipakai oleh halaman Dashboard, Misi, Analisis, dan perekam sesi daya.
        /// </summary>
        internal IAppRepository GetRepository() => _repository;

        /// <summary>
        /// Membuat skema database (idempoten) satu kali. Dipanggil lazily oleh Register/Login
        /// dan secara eksplisit saat startup agar kesalahan koneksi terdeteksi lebih awal.
        /// </summary>
        public async Task InitializeAsync(CancellationToken ct = default)
        {
            if (_initialized)
                return;

            await _initializationLock.WaitAsync(ct);
            try
            {
                if (_initialized)
                    return;

                if (_auth is not null)
                    await _auth.PingAsync(ct); // server creates the schema itself; here we only check it is reachable
                else
                    await _repository.InitializeDatabaseAsync(ct);
                _initialized = true;
            }
            finally
            {
                _initializationLock.Release();
            }
        }

        public async Task<bool> RegisterAsync(string name, string email, string password)
        {
            await InitializeAsync();

            if (_auth is not null)
                return await _auth.RegisterAsync(NormalizeEmail(email), password, name);

            var user = User.Register(NormalizeEmail(email), password, displayName: name);
            try
            {
                await _repository.SaveUserAsync(user);
                return true;
            }
            catch (DuplicateUsernameException)
            {
                return false;
            }
        }

        public async Task<AuthUser?> LoginAsync(string email, string password, bool rememberMe)
        {
            await InitializeAsync();

            string username = NormalizeEmail(email);
            if (_auth is not null)
            {
                var login = await _auth.LoginAsync(username, password);
                if (login is null)
                    return null;

                DeleteSavedSession();
                if (rememberMe)
                    SaveSession(username, login.Token, login.ExpiresAtUtc);
                return ToAuthUser(login.User);
            }

            var user = await _repository.GetUserByUsernameAsync(username);
            if (user is null || !user.Login(username, password))
                return null;

            // A fresh login always replaces any earlier remembered session.
            DeleteSavedSession();
            if (rememberMe)
                SaveSession(username);

            return ToAuthUser(user);
        }

        /// <summary>Signs in again from the session saved by "Ingat saya"; null when none is valid.</summary>
        public async Task<AuthUser?> RestoreSessionAsync()
        {
            var session = ReadSession();
            if (session is null || string.IsNullOrWhiteSpace(session.Email) || session.ExpiresAtUtc <= DateTime.UtcNow)
            {
                DeleteSavedSession();
                return null;
            }

            await InitializeAsync();

            if (_auth is not null)
            {
                string? token = UnprotectToken(session.ProtectedToken);
                var info = token is null ? null : await _auth.RestoreAsync(token);
                if (info is null)
                {
                    DeleteSavedSession();
                    return null;
                }

                return ToAuthUser(info);
            }

            var user = await _repository.GetUserByUsernameAsync(NormalizeEmail(session.Email));
            if (user is null)
            {
                DeleteSavedSession();
                return null;
            }

            return ToAuthUser(user);
        }

        /// <summary>Forgets the remembered session so the next launch asks for a login.</summary>
        public Task<bool> LogoutAsync()
        {
            _auth?.SignOut();
            DeleteSavedSession();
            return Task.FromResult(!File.Exists(SessionPath));
        }

        private string SessionPath => Path.Combine(_sessionDirectory, SessionFileName);

        private void SaveSession(string email, string? token = null, DateTime? tokenExpiresUtc = null)
        {
            try
            {
                Directory.CreateDirectory(_sessionDirectory);
                DateTime expires = DateTime.UtcNow.Add(SessionLifetime);
                if (tokenExpiresUtc is { } tokenExpiry && tokenExpiry < expires)
                    expires = tokenExpiry; // never claim to remember someone longer than the token is valid
                var data = new SavedSession { Email = email, ExpiresAtUtc = expires, ProtectedToken = ProtectToken(token) };
                File.WriteAllText(SessionPath, JsonSerializer.Serialize(data));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
            {
                // The login itself succeeded; it is just not remembered for the next launch.
            }
        }

        // Windows DPAPI: the token can only be decrypted by the same Windows user on the same PC.
        private static string? ProtectToken(string? token)
            => token is null ? null
                : Convert.ToBase64String(ProtectedData.Protect(System.Text.Encoding.UTF8.GetBytes(token), null, DataProtectionScope.CurrentUser));

        private static string? UnprotectToken(string? protectedToken)
        {
            if (string.IsNullOrEmpty(protectedToken))
                return null;
            try
            {
                return System.Text.Encoding.UTF8.GetString(
                    ProtectedData.Unprotect(Convert.FromBase64String(protectedToken), null, DataProtectionScope.CurrentUser));
            }
            catch (Exception ex) when (ex is CryptographicException or FormatException)
            {
                return null;
            }
        }

        private SavedSession? ReadSession()
        {
            try
            {
                return File.Exists(SessionPath)
                    ? JsonSerializer.Deserialize<SavedSession>(File.ReadAllText(SessionPath))
                    : null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                return null;
            }
        }

        private void DeleteSavedSession()
        {
            try
            {
                if (File.Exists(SessionPath))
                    File.Delete(SessionPath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Reported through LogoutAsync, which checks that the file is really gone.
            }
        }

        private static AuthUser ToAuthUser(EcoKoin.Contracts.UserInfo user) => new()
        {
            UserId = user.UserId,
            Email = user.Email,
            Username = user.DisplayName,
            TotalEcoKoin = user.TotalEcoKoin
        };

        private static AuthUser ToAuthUser(User user) => new()
        {
            UserId = user.UserId,
            Email = user.Username,
            Username = user.DisplayName,
            TotalEcoKoin = user.TotalEcoKoin
        };

        private sealed class SavedSession
        {
            public string Email { get; set; } = "";
            public DateTime ExpiresAtUtc { get; set; }
            public string? ProtectedToken { get; set; }
        }

        private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
    }
}
