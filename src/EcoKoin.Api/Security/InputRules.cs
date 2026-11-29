using System.Text.RegularExpressions;
using EcoKoin.Models;

namespace EcoKoin.Api.Security;

/// <summary>Server-side checks on everything a client sends. The client is never trusted.</summary>
public static partial class InputRules
{
    public const int MinPasswordLength = 8;
    public const int MaxPasswordLength = 128;
    public const int MaxEmailLength = 254;
    public const int MaxDisplayNameLength = 50;
    public const int MaxClientSessionIdLength = 64;
    public const int MaxCityLength = 60;

    /// <summary>Same normalisation the desktop app uses, so one account has one spelling.</summary>
    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    public static string? ValidateEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return "Email wajib diisi.";
        string normalized = NormalizeEmail(email);
        if (normalized.Length > MaxEmailLength || !EmailPattern().IsMatch(normalized)) return "Format email tidak valid.";
        return null;
    }

    public static string? ValidatePassword(string? password)
    {
        if (string.IsNullOrEmpty(password)) return "Kata sandi wajib diisi.";
        if (password.Length < MinPasswordLength) return $"Kata sandi minimal {MinPasswordLength} karakter.";
        if (password.Length > MaxPasswordLength) return $"Kata sandi maksimal {MaxPasswordLength} karakter.";
        return null;
    }

    public static string? ValidateDisplayName(string? name)
        => name is not null && name.Trim().Length > MaxDisplayNameLength ? $"Nama maksimal {MaxDisplayNameLength} karakter." : null;

    /// <summary>A date is plausible when it is within one day of the server's UTC date (covers every time zone).</summary>
    public static bool IsPlausibleDate(DateOnly date, DateTime utcNow)
    {
        DateOnly today = DateOnly.FromDateTime(utcNow);
        return date >= today.AddDays(-1) && date <= today.AddDays(1);
    }

    /// <summary>Power Saver samples must be near the real current minute, so progress cannot run faster than real time.</summary>
    public static bool IsPlausibleSampleMinute(long sampleMinute, DateTime utcNow)
    {
        long nowMinute = new DateTimeOffset(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc)).ToUnixTimeSeconds() / 60;
        return Math.Abs(sampleMinute - nowMinute) <= 3;
    }

    public static bool IsValidClientSessionId(string? id)
        => !string.IsNullOrEmpty(id) && id.Length <= MaxClientSessionIdLength && SessionIdPattern().IsMatch(id);

    /// <summary>Ids are stored as "userId.clientId" so one user can never overwrite another user's session.</summary>
    public static string StoredSessionId(string userId, string clientSessionId) => $"{userId}.{clientSessionId}";

    public static string? ValidateSession(SessionDtoView s, DateTime utcNow)
    {
        if (!IsValidClientSessionId(s.SessionId)) return "Id sesi tidak valid.";
        if (string.IsNullOrWhiteSpace(s.SchemeId) || s.SchemeId.Length > 64) return "Skema tidak valid.";
        if (s.StartTime < utcNow.AddDays(-9) || s.StartTime > utcNow.AddDays(1.5)) return "Waktu mulai di luar rentang yang wajar.";
        if (s.EndTime is { } end)
        {
            if (end < s.StartTime) return "Waktu selesai lebih awal dari waktu mulai.";
            if (end - s.StartTime > TimeSpan.FromHours(24)) return "Sesi lebih dari 24 jam.";
        }
        if (double.IsNaN(s.WattSaved) || double.IsInfinity(s.WattSaved) || s.WattSaved < 0 || s.WattSaved > 100_000)
            return "Nilai watt tidak wajar.";
        return null;
    }

    public static string? NormalizeCity(string? city)
    {
        string? trimmed = city?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > MaxCityLength || !CityPattern().IsMatch(trimmed)) return null;
        return trimmed;
    }

    public readonly record struct SessionDtoView(string SessionId, string SchemeId, DateTime StartTime, DateTime? EndTime, double WattSaved);

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex EmailPattern();

    [GeneratedRegex(@"^[A-Za-z0-9_-]+$")]
    private static partial Regex SessionIdPattern();

    [GeneratedRegex(@"^[\p{L}\p{M} .,'-]+$")]
    private static partial Regex CityPattern();
}
