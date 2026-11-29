using EcoKoin.Models;

namespace EcoKoin.Contracts
{
    // Request and response shapes shared by EcoKoin.Api (server) and ApiRepository (client).
    // Nothing here carries a user id: the server always takes the caller's identity from the access token.

    public sealed record RegisterRequest(string Email, string Password, string? DisplayName);

    public sealed record LoginRequest(string Email, string Password);

    public sealed record UserInfo(string UserId, string Email, string? DisplayName, int TotalEcoKoin);

    public sealed record AuthResponse(string Token, DateTime ExpiresAtUtc, UserInfo User);

    public sealed record QuestDto(
        string QuestId, QuestType Type, string Description, int TargetValue, int RewardCoin,
        DateOnly QuestDate, int CurrentProgress, bool IsClaimed);

    public sealed record PetDto(string PetId, int HappinessLevel, PetState State);

    public sealed record SchemeDto(string SchemeId, string SchemeName, int CpuMaxPerformance);

    /// <summary>Date-times are sent without a time zone (kind Unspecified) exactly as the database stores them.</summary>
    public sealed record SessionDto(string SessionId, string SchemeId, DateTime StartTime, DateTime? EndTime, double WattSaved);

    public sealed record WeatherDto(double Temperature, int Humidity, string Condition, int Cloudiness, DateTime Timestamp);

    public sealed record AddProgressRequest(QuestType Type, DateOnly Date, int Amount);

    public sealed record PowerSaverMinuteRequest(string QuestId, DateOnly Date, long SampleMinute);

    public sealed record ClaimResponse(bool Claimed);

    public sealed record ProgressResponse(int Progress);

    public sealed record KoinDayDto(DateOnly Date, int Koin);

    /// <summary>Error body returned for every rejected request. Never contains internal details.</summary>
    public sealed record ApiError(string Message);
}
