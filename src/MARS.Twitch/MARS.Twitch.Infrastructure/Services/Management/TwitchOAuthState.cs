using System;
using System.Security.Cryptography;
using System.Text;
using MARS.Twitch.Domain.Entities;

namespace MARS.Twitch.Infrastructure.Services.Management;

public static class TwitchOAuthState
{
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(10);

    public static string Create(TwitchAccountKind kind, string secret)
    {
        var nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var payload = $"{kind}:{nonce}:{timestamp}";
        var signature = Sign(payload, secret);
        return Convert
            .ToBase64String(Encoding.UTF8.GetBytes($"{payload}:{signature}"))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    public static bool TryValidate(string? state, string secret, out TwitchAccountKind kind)
    {
        kind = TwitchAccountKind.Owner;
        if (string.IsNullOrWhiteSpace(state))
        {
            return false;
        }

        try
        {
            var base64 = state.Replace('-', '+').Replace('_', '/');
            switch (base64.Length % 4)
            {
                case 2:
                    base64 += "==";
                    break;
                case 3:
                    base64 += "=";
                    break;
            }
            var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(base64));
            var parts = decoded.Split(':');
            if (parts.Length != 4)
            {
                return false;
            }
            if (!Enum.TryParse<TwitchAccountKind>(parts[0], true, out kind))
            {
                return false;
            }
            if (!long.TryParse(parts[2], out var ts))
            {
                return false;
            }
            var age = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - ts;
            if (age < 0 || age > Ttl.TotalSeconds)
            {
                return false;
            }
            var payload = $"{parts[0]}:{parts[1]}:{parts[2]}";
            var expected = Sign(payload, secret);
            return CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(expected),
                Encoding.UTF8.GetBytes(parts[3])
            );
        }
        catch
        {
            return false;
        }
    }

    private static string Sign(string payload, string secret)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        return Convert
            .ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(payload)))
            .ToLowerInvariant();
    }
}
