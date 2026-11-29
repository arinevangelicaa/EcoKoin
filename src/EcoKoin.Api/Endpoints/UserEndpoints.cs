using System.Security.Claims;
using EcoKoin.Api.Security;
using EcoKoin.Contracts;
using EcoKoin.Models;
using EcoKoin.Services;

namespace EcoKoin.Api.Endpoints;

/// <summary>
/// Everything a signed-in user can do. The user id is ALWAYS read from the access token, never from the request,
/// so a caller can only ever touch their own data. Dangerous repository calls (saving a whole user, writing quest
/// progress or balances directly) are deliberately not exposed.
/// </summary>
internal static class UserEndpoints
{
    private static string UserId(ClaimsPrincipal user) => user.FindFirstValue("sub")!;

    private static IResult Bad(string message) => Results.BadRequest(new ApiError(message));

    private static QuestDto ToDto(DailyQuest q) => new(q.QuestId, q.Type, q.Description, q.TargetValue, q.RewardCoin,
        q.QuestDate, q.CurrentProgress, q.IsClaimed);

    private static SessionDto ToDto(PowerSession s) => new(s.SessionId, s.SchemeId, s.StartTime, s.EndTime, s.WattSaved);

    public static void MapUserApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("").RequireAuthorization().RequireRateLimiting("api");

        api.MapGet("/me", async (ClaimsPrincipal principal, IAppRepository repo, CancellationToken ct) =>
        {
            string? email = principal.FindFirstValue("email");
            var user = email is null ? null : await repo.GetUserByUsernameAsync(email, ct);
            return user is null || user.UserId != UserId(principal)
                ? Results.Unauthorized()
                : Results.Ok(new UserInfo(user.UserId, user.Username, user.DisplayName, user.TotalEcoKoin));
        });

        api.MapGet("/schemes", async (IAppRepository repo, CancellationToken ct) =>
            Results.Ok((await repo.GetPowerSchemesAsync(ct)).Select(s => new SchemeDto(s.SchemeId, s.SchemeName, s.CpuMaxPerformance))));

        api.MapGet("/weather", async (string? city, WeatherGateway weather, CancellationToken ct) =>
        {
            string? name = InputRules.NormalizeCity(city);
            if (name is null)
                return Bad("Nama kota tidak valid.");
            try
            {
                var w = await weather.GetAsync(name, ct);
                return Results.Ok(new WeatherDto(w.Temperature, w.Humidity, w.Condition, w.Cloudiness, w.Timestamp));
            }
            catch (WeatherUnavailableException)
            {
                return Results.Json(new ApiError("Cuaca tidak tersedia."), statusCode: StatusCodes.Status503ServiceUnavailable);
            }
        });

        MapSessions(api);
        MapQuests(api);
        MapKoin(api);
    }

    private static void MapSessions(RouteGroupBuilder api)
    {
        api.MapPost("/sessions", async (SessionDto dto, ClaimsPrincipal principal, IAppRepository repo,
            TimeProvider time, CancellationToken ct) =>
        {
            string? error = InputRules.ValidateSession(
                new(dto.SessionId, dto.SchemeId, dto.StartTime, dto.EndTime, dto.WattSaved), time.GetUtcNow().UtcDateTime);
            if (error is not null)
                return Bad(error);
            if (!(await repo.GetPowerSchemesAsync(ct)).Any(s => s.SchemeId == dto.SchemeId))
                return Bad("Skema tidak dikenal.");

            string userId = UserId(principal);
            var session = new PowerSession(InputRules.StoredSessionId(userId, dto.SessionId), userId, dto.SchemeId,
                dto.StartTime, dto.EndTime, dto.WattSaved);
            await repo.SavePowerSessionAsync(session, ct);
            return Results.NoContent();
        });

        api.MapGet("/sessions", async (DateTime from, DateTime to, ClaimsPrincipal principal, IAppRepository repo, CancellationToken ct) =>
            to - from > TimeSpan.FromDays(400)
                ? Bad("Rentang waktu terlalu panjang.")
                : Results.Ok((await repo.GetPowerSessionsAsync(UserId(principal), from, to, ct)).Select(ToDto)));

        api.MapGet("/sessions/weekly", async (DateTime now, ClaimsPrincipal principal, IAppRepository repo, CancellationToken ct) =>
            Results.Ok((await repo.GetWeeklyReportDataAsync(UserId(principal), now, ct)).Select(ToDto)));
    }

    private static void MapQuests(RouteGroupBuilder api)
    {
        api.MapGet("/quests", async (DateOnly date, ClaimsPrincipal principal, IAppRepository repo, TimeProvider time, CancellationToken ct) =>
            !InputRules.IsPlausibleDate(date, time.GetUtcNow().UtcDateTime)
                ? Bad("Tanggal tidak valid.")
                : Results.Ok((await repo.EnsureDailyQuestsAsync(UserId(principal), date, ct)).Select(ToDto)));

        api.MapPost("/quests/{questId}/claim", async (string questId, DateOnly date, ClaimsPrincipal principal,
            IAppRepository repo, TimeProvider time, CancellationToken ct) =>
            !InputRules.IsPlausibleDate(date, time.GetUtcNow().UtcDateTime)
                ? Bad("Tanggal tidak valid.")
                : Results.Ok(new ClaimResponse(await repo.TryClaimQuestAsync(UserId(principal), questId, date, ct))));

        api.MapPost("/quests/powersaver/{questId}/claim", async (string questId, DateOnly date, ClaimsPrincipal principal,
            IAppRepository repo, TimeProvider time, CancellationToken ct) =>
            !InputRules.IsPlausibleDate(date, time.GetUtcNow().UtcDateTime)
                ? Bad("Tanggal tidak valid.")
                : Results.Ok(new ClaimResponse(await repo.TryClaimPowerSaverQuestAsync(UserId(principal), questId, date, ct))));

        api.MapPost("/quests/powersaver/minute", async (PowerSaverMinuteRequest request, ClaimsPrincipal principal,
            IAppRepository repo, TimeProvider time, CancellationToken ct) =>
        {
            DateTime now = time.GetUtcNow().UtcDateTime;
            if (!InputRules.IsPlausibleDate(request.Date, now) || !InputRules.IsPlausibleSampleMinute(request.SampleMinute, now) ||
                string.IsNullOrEmpty(request.QuestId))
                return Bad("Data sampel tidak valid.");

            await repo.RecordPowerSaverMinuteAsync(UserId(principal), request.QuestId, request.Date, request.SampleMinute, ct);
            return Results.NoContent();
        });

        api.MapPost("/quests/progress", async (AddProgressRequest request, ClaimsPrincipal principal,
            IAppRepository repo, TimeProvider time, CancellationToken ct) =>
        {
            if (!InputRules.IsPlausibleDate(request.Date, time.GetUtcNow().UtcDateTime) ||
                request.Type == QuestType.PowerSaver || request.Amount is < 1 or > 100)
                return Bad("Data progres tidak valid.");

            return Results.Ok(new ProgressResponse(
                await repo.AddQuestProgressAsync(UserId(principal), request.Type, request.Date, request.Amount, ct)));
        });

        api.MapPost("/quests/weather/apply", async (DateOnly date, ClaimsPrincipal principal, IAppRepository repo,
            TimeProvider time, CancellationToken ct) =>
            !InputRules.IsPlausibleDate(date, time.GetUtcNow().UtcDateTime)
                ? Bad("Tanggal tidak valid.")
                : Results.Ok(new ClaimResponse(await repo.TryApplyWeatherQuestAsync(UserId(principal), date, ct))));

        api.MapPost("/quests/weather/claim", async (DateOnly date, ClaimsPrincipal principal, IAppRepository repo,
            TimeProvider time, CancellationToken ct) =>
            !InputRules.IsPlausibleDate(date, time.GetUtcNow().UtcDateTime)
                ? Bad("Tanggal tidak valid.")
                : Results.Ok(new ClaimResponse(await repo.TryClaimWeatherQuestAsync(UserId(principal), date, ct))));

        api.MapGet("/powersaver/minutes", async (DateOnly start, DateOnly end, ClaimsPrincipal principal, IAppRepository repo, CancellationToken ct) =>
            end.DayNumber - start.DayNumber > 400 ? Bad("Rentang waktu terlalu panjang.")
                : Results.Ok(await repo.GetPowerSaverMinutesAsync(UserId(principal), start, end, ct)));

        api.MapGet("/powersaver/daily", async (DateOnly start, DateOnly end, ClaimsPrincipal principal, IAppRepository repo, CancellationToken ct) =>
            end.DayNumber - start.DayNumber > 400 ? Bad("Rentang waktu terlalu panjang.")
                : Results.Ok((await repo.GetDailyPowerSaverMinutesAsync(UserId(principal), start, end, ct))
                    .Select(p => new KeyValuePair<string, long>(p.Key.ToString("yyyy-MM-dd"), p.Value))
                    .ToDictionary(p => p.Key, p => p.Value)));
    }

    private static void MapKoin(RouteGroupBuilder api)
    {
        api.MapGet("/koin/total", async (ClaimsPrincipal principal, IAppRepository repo, CancellationToken ct) =>
            Results.Ok(await repo.GetTotalEcoKoinAsync(UserId(principal), ct)));

        api.MapGet("/koin/today", async (DateOnly date, ClaimsPrincipal principal, IAppRepository repo, CancellationToken ct) =>
            Results.Ok(await repo.GetCoinsEarnedTodayAsync(UserId(principal), date, ct)));

        api.MapGet("/koin/on", async (DateOnly date, ClaimsPrincipal principal, IAppRepository repo, CancellationToken ct) =>
            Results.Ok(await repo.GetKoinEarnedOnAsync(UserId(principal), date, ct)));

        api.MapGet("/koin/per-day", async (DateOnly from, DateOnly to, ClaimsPrincipal principal, IAppRepository repo, CancellationToken ct) =>
            to.DayNumber - from.DayNumber > 400 ? Bad("Rentang waktu terlalu panjang.")
                : Results.Ok((await repo.GetKoinEarnedPerDayAsync(UserId(principal), from, to, ct))
                    .Select(d => new KoinDayDto(d.Date, d.Koin))));

        api.MapGet("/pet", async (DateOnly today, ClaimsPrincipal principal, IAppRepository repo, TimeProvider time, CancellationToken ct) =>
        {
            if (!InputRules.IsPlausibleDate(today, time.GetUtcNow().UtcDateTime))
                return Bad("Tanggal tidak valid.");
            var pet = await repo.GetOrCreatePetAsync(UserId(principal), today, ct);
            return Results.Ok(new PetDto(pet.PetId, pet.HappinessLevel, pet.CurrentState));
        });
    }
}
