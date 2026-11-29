using EcoKoin.Contracts;
using EcoKoin.Models;

namespace EcoKoin.Services
{
    /// <summary>
    /// <see cref="IAppRepository"/> backed by the EcoKoin API instead of a database. The desktop app never holds a
    /// database password: the server owns it, checks who is calling, and applies the rules.
    /// <para>
    /// The <c>userId</c> arguments are accepted for interface compatibility but ignored: the server always uses the
    /// identity in the access token. Three operations are intentionally unavailable because they would let a client
    /// write balances or quest state directly: <see cref="SaveUserAsync"/>, <see cref="UpdateUserProfileAsync"/> and
    /// <see cref="SaveQuestProgressAsync"/> throw <see cref="NotSupportedException"/>. Use register/login
    /// (<see cref="ApiAuthClient"/>) and the quest operations instead.
    /// </para>
    /// </summary>
    public sealed class ApiRepository : IAppRepository
    {
        private const string NotSupported =
            "Operasi ini tidak tersedia lewat API. Server yang menentukan saldo dan progres quest.";

        private readonly ApiConnection _api;

        public ApiRepository(ApiConnection connection)
        {
            ArgumentNullException.ThrowIfNull(connection);
            _api = connection;
        }

        /// <summary>The server creates the schema when it starts, so there is nothing to do on the client.</summary>
        public Task InitializeDatabaseAsync(CancellationToken ct = default) => Task.CompletedTask;

        public Task SaveUserAsync(User user, CancellationToken ct = default) => throw new NotSupportedException(NotSupported);

        public Task UpdateUserProfileAsync(User user, CancellationToken ct = default) => throw new NotSupportedException(NotSupported);

        public Task SaveQuestProgressAsync(DailyQuest quest, CancellationToken ct = default) => throw new NotSupportedException(NotSupported);

        /// <summary>Only the signed-in user can be loaded: returns null for any other username. Quests and pet are not included.</summary>
        public async Task<User?> GetUserByUsernameAsync(string username, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(username);
            UserInfo me;
            try
            {
                me = await _api.GetAsync<UserInfo>("me", ct).ConfigureAwait(false);
            }
            catch (ApiUnauthorizedException)
            {
                return null;
            }

            if (!string.Equals(me.Email, username.Trim(), StringComparison.OrdinalIgnoreCase))
                return null;

            // The password hash never leaves the server, so the returned user cannot be used to log in locally.
            var user = new User(me.UserId, me.Email, "", me.TotalEcoKoin, DateTime.UtcNow, me.DisplayName);
            return user;
        }

        public Task SavePowerSessionAsync(PowerSession session, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(session);
            return _api.PostAsync("sessions", ToDto(session), ct);
        }

        public async Task<IReadOnlyList<PowerSession>> GetWeeklyReportDataAsync(string userId, DateTime now, CancellationToken ct = default)
        {
            var list = await _api.GetAsync<List<SessionDto>>($"sessions/weekly?now={ApiConnection.Time(now)}", ct).ConfigureAwait(false);
            return list.Select(s => ToSession(userId, s)).ToList();
        }

        public async Task<IReadOnlyList<PowerScheme>> GetPowerSchemesAsync(CancellationToken ct = default)
        {
            var list = await _api.GetAsync<List<SchemeDto>>("schemes", ct).ConfigureAwait(false);
            return list.Select(s => new PowerScheme(s.SchemeId, s.SchemeName, s.CpuMaxPerformance)).ToList();
        }

        public async Task<IReadOnlyList<DailyQuest>> EnsureDailyQuestsAsync(string userId, DateOnly date, CancellationToken ct = default)
        {
            var list = await _api.GetAsync<List<QuestDto>>($"quests?date={ApiConnection.Date(date)}", ct).ConfigureAwait(false);
            return list.Select(q => DailyQuest.Create(q.Type, q.QuestId, userId, q.Description, q.TargetValue, q.RewardCoin,
                q.QuestDate, q.CurrentProgress, q.IsClaimed)).ToList();
        }

        public Task RecordPowerSaverMinuteAsync(string userId, string questId, DateOnly date, long sampleMinute, CancellationToken ct = default)
            => _api.PostAsync("quests/powersaver/minute", new PowerSaverMinuteRequest(questId, date, sampleMinute), ct);

        public Task<long> GetPowerSaverMinutesAsync(string userId, DateOnly startDate, DateOnly endDate, CancellationToken ct = default)
            => _api.GetAsync<long>($"powersaver/minutes?start={ApiConnection.Date(startDate)}&end={ApiConnection.Date(endDate)}", ct);

        public async Task<bool> TryClaimPowerSaverQuestAsync(string userId, string questId, DateOnly date, CancellationToken ct = default)
            => (await _api.PostAsync<ClaimResponse>($"quests/powersaver/{Uri.EscapeDataString(questId)}/claim?date={ApiConnection.Date(date)}", null, ct).ConfigureAwait(false)).Claimed;

        public async Task<bool> TryApplyWeatherQuestAsync(string userId, DateOnly date, CancellationToken ct = default)
            => (await _api.PostAsync<ClaimResponse>($"quests/weather/apply?date={ApiConnection.Date(date)}", null, ct).ConfigureAwait(false)).Claimed;

        public async Task<bool> TryClaimWeatherQuestAsync(string userId, DateOnly date, CancellationToken ct = default)
            => (await _api.PostAsync<ClaimResponse>($"quests/weather/claim?date={ApiConnection.Date(date)}", null, ct).ConfigureAwait(false)).Claimed;

        public Task<int> GetCoinsEarnedTodayAsync(string userId, DateOnly date, CancellationToken ct = default)
            => _api.GetAsync<int>($"koin/today?date={ApiConnection.Date(date)}", ct);

        public async Task<IReadOnlyDictionary<DateOnly, long>> GetDailyPowerSaverMinutesAsync(string userId, DateOnly startDate, DateOnly endDate, CancellationToken ct = default)
        {
            var raw = await _api.GetAsync<Dictionary<string, long>>(
                $"powersaver/daily?start={ApiConnection.Date(startDate)}&end={ApiConnection.Date(endDate)}", ct).ConfigureAwait(false);
            return raw.ToDictionary(p => DateOnly.ParseExact(p.Key, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), p => p.Value);
        }

        public async Task<IReadOnlyList<PowerSession>> GetPowerSessionsAsync(string userId, DateTime fromInclusive, DateTime toExclusive, CancellationToken ct = default)
        {
            var list = await _api.GetAsync<List<SessionDto>>(
                $"sessions?from={ApiConnection.Time(fromInclusive)}&to={ApiConnection.Time(toExclusive)}", ct).ConfigureAwait(false);
            return list.Select(s => ToSession(userId, s)).ToList();
        }

        public Task<int> GetTotalEcoKoinAsync(string userId, CancellationToken ct = default)
            => _api.GetAsync<int>("koin/total", ct);

        public Task<int> GetKoinEarnedOnAsync(string userId, DateOnly date, CancellationToken ct = default)
            => _api.GetAsync<int>($"koin/on?date={ApiConnection.Date(date)}", ct);

        public async Task<IReadOnlyList<(DateOnly Date, int Koin)>> GetKoinEarnedPerDayAsync(string userId, DateOnly fromInclusive, DateOnly toInclusive, CancellationToken ct = default)
        {
            if (toInclusive < fromInclusive)
                return Array.Empty<(DateOnly, int)>();

            var list = await _api.GetAsync<List<KoinDayDto>>(
                $"koin/per-day?from={ApiConnection.Date(fromInclusive)}&to={ApiConnection.Date(toInclusive)}", ct).ConfigureAwait(false);
            return list.Select(d => (d.Date, d.Koin)).ToList();
        }

        public async Task<bool> TryClaimQuestAsync(string userId, string questId, DateOnly date, CancellationToken ct = default)
            => (await _api.PostAsync<ClaimResponse>($"quests/{Uri.EscapeDataString(questId)}/claim?date={ApiConnection.Date(date)}", null, ct).ConfigureAwait(false)).Claimed;

        public async Task<int> AddQuestProgressAsync(string userId, QuestType type, DateOnly date, int amount, CancellationToken ct = default)
        {
            if (type == QuestType.PowerSaver)
                throw new ArgumentException("PowerSaver progress is recorded with RecordPowerSaverMinuteAsync.", nameof(type));
            if (amount <= 0)
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "Amount must be positive.");

            return (await _api.PostAsync<ProgressResponse>("quests/progress", new AddProgressRequest(type, date, amount), ct).ConfigureAwait(false)).Progress;
        }

        public async Task<EcoPet> GetOrCreatePetAsync(string userId, DateOnly today, CancellationToken ct = default)
        {
            var pet = await _api.GetAsync<PetDto>($"pet?today={ApiConnection.Date(today)}", ct).ConfigureAwait(false);
            return new EcoPet(pet.PetId, userId, pet.HappinessLevel, pet.State);
        }

        private static SessionDto ToDto(PowerSession s) => new(s.SessionId, s.SchemeId,
            DateTime.SpecifyKind(s.StartTime, DateTimeKind.Unspecified),
            s.EndTime is { } end ? DateTime.SpecifyKind(end, DateTimeKind.Unspecified) : null, s.WattSaved);

        private static PowerSession ToSession(string userId, SessionDto s) =>
            new(s.SessionId, userId, s.SchemeId, s.StartTime, s.EndTime, s.WattSaved);
    }
}
