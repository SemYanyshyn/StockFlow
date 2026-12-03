namespace StockFlow.BusinessLogic.Users;

// AuthService serializes access to this counter with the login and session update.
internal sealed class LoginAttemptLimiter(TimeProvider clock)
{
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(5);
    private const int FailureLimit = 5;
    private readonly Dictionary<string, Attempts> _attempts = new(StringComparer.Ordinal);
    private long _lastCleanup = clock.GetTimestamp();

    public bool IsBlocked(string username)
    {
        var now = clock.GetTimestamp();
        if (clock.GetElapsedTime(_lastCleanup, now) >= Window)
        {
            foreach (var name in _attempts.Where(pair =>
                         clock.GetElapsedTime(pair.Value.Failures.Last(), now) >= Window).Select(pair => pair.Key).ToArray())
                _attempts.Remove(name);
            _lastCleanup = now;
        }

        if (!_attempts.TryGetValue(username, out var attempts) || attempts.BlockedAt is not long blockedAt)
            return false;
        if (clock.GetElapsedTime(blockedAt, now) < Window)
            return true;

        _attempts.Remove(username);
        return false;
    }

    public bool RecordFailure(string username)
    {
        if (!_attempts.TryGetValue(username, out var attempts))
            _attempts.Add(username, attempts = new Attempts());

        var now = clock.GetTimestamp();
        while (attempts.Failures.TryPeek(out var time) && clock.GetElapsedTime(time, now) >= Window)
            attempts.Failures.Dequeue();
        attempts.Failures.Enqueue(now);

        if (attempts.Failures.Count < FailureLimit)
            return false;

        attempts.BlockedAt = now;
        return true;
    }

    public void Reset(string username) => _attempts.Remove(username);

    private sealed class Attempts
    {
        public Queue<long> Failures { get; } = new();
        public long? BlockedAt { get; set; }
    }
}
