using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace AgendaBarbearia.Web.Features.Agenda;

public sealed class BookingAbuseGuard
{
    private static readonly Regex BrazilianPhone = new(
        @"\A(?:\+?55|0)?([1-9][0-9](?:[2-5][0-9]{7}|9[0-9]{8}))\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    private readonly byte[] _key = RandomNumberGenerator.GetBytes(32);
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, AttemptWindow> _attempts = new();
    private readonly object _attemptGate = new();

    public bool TryRecordPhoneAttempt(string phone, DateTimeOffset now)
    {
        var key = GetPhoneKey(phone);
        lock (_attemptGate)
        {
            foreach (var expired in _attempts.Where(pair => now - pair.Value.StartedAt >= TimeSpan.FromMinutes(10)).Select(pair => pair.Key).ToArray())
            {
                _attempts.TryRemove(expired, out _);
            }

            if (!_attempts.ContainsKey(key) && _attempts.Count >= 10_000)
            {
                return false;
            }

            var window = _attempts.AddOrUpdate(key, _ => new AttemptWindow(now, 1), (_, old) => new AttemptWindow(old.StartedAt, old.Count + 1));
            return window.Count <= 5;
        }
    }

    private string GetPhoneKey(string phone) => Convert.ToHexString(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(phone)));

    public static string? NormalizeWhatsApp(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 64)
        {
            return null;
        }

        var compact = new string(value.Where(character => !char.IsWhiteSpace(character) &&
            character is not ('(' or ')' or '-' or '.')).ToArray());
        var match = BrazilianPhone.Match(compact);
        return match.Success ? "55" + match.Groups[1].Value : null;
    }

    private sealed record AttemptWindow(DateTimeOffset StartedAt, int Count);
}
