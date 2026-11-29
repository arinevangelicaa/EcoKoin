using System.Collections.Concurrent;

namespace EcoKoin.Api.Security;

/// <summary>
/// Slows down password guessing: after <see cref="MaxFailures"/> wrong passwords for one account the account is
/// locked for <see cref="LockDuration"/>. In memory only, so it resets when the server restarts.
/// </summary>
public sealed class LoginThrottle
{
    public const int MaxFailures = 5;
    public static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(10);
    private const int MaxTrackedAccounts = 10_000;

    private readonly Func<DateTime> _utcNow;
    private readonly ConcurrentDictionary<string, Entry> _entries = new();

    public LoginThrottle(Func<DateTime>? utcNow = null) => _utcNow = utcNow ?? (() => DateTime.UtcNow);

    public bool IsLocked(string account)
        => _entries.TryGetValue(account, out var entry) && entry.LockedUntil > _utcNow();

    public void RecordFailure(string account)
    {
        DateTime now = _utcNow();
        if (_entries.Count >= MaxTrackedAccounts)
            Prune(now);

        _entries.AddOrUpdate(
            account,
            _ => new Entry(1, now.Add(FailureWindow), DateTime.MinValue),
            (_, old) =>
            {
                int failures = old.WindowEnds <= now ? 1 : old.Failures + 1;
                DateTime windowEnds = old.WindowEnds <= now ? now.Add(FailureWindow) : old.WindowEnds;
                return failures >= MaxFailures
                    ? new Entry(0, now, now.Add(LockDuration))
                    : new Entry(failures, windowEnds, DateTime.MinValue);
            });
    }

    public void RecordSuccess(string account) => _entries.TryRemove(account, out _);

    private static readonly TimeSpan FailureWindow = TimeSpan.FromMinutes(10);

    private void Prune(DateTime now)
    {
        foreach (var pair in _entries)
        {
            if (pair.Value.LockedUntil <= now && pair.Value.WindowEnds <= now)
                _entries.TryRemove(pair.Key, out _);
        }
    }

    private sealed record Entry(int Failures, DateTime WindowEnds, DateTime LockedUntil);
}
