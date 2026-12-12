using System.Globalization;
using System.Security.Cryptography;
using System.Text;

internal static class LangAuth
{
    internal const string EnvVarName = "KX_LANG_AUTH";
    internal const int TokenValidSeconds = 120;

    internal static string CreateLaunchToken()
    {
        var unix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var payload = unix.ToString(CultureInfo.InvariantCulture);
        var signature = ComputeSignature(payload);
        return payload + "." + signature;
    }

    internal static bool ValidateLaunchToken(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        var dot = token.LastIndexOf('.');
        if (dot <= 0 || dot >= token.Length - 1)
        {
            return false;
        }

        var payload = token[..dot];
        var signature = token[(dot + 1)..];
        if (!long.TryParse(payload, NumberStyles.Integer, CultureInfo.InvariantCulture, out var unix))
        {
            return false;
        }

        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (Math.Abs(now - unix) > TokenValidSeconds)
        {
            return false;
        }

        var expected = ComputeSignature(payload);
        return FixedTimeEquals(expected, signature);
    }

    private static string ComputeSignature(string payload)
    {
        using var hmac = new HMACSHA256(LangSecrets.MasterKey);
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
        return Convert.ToBase64String(hash);
    }

    private static bool FixedTimeEquals(string left, string right)
    {
        var leftBytes = Encoding.UTF8.GetBytes(left);
        var rightBytes = Encoding.UTF8.GetBytes(right);
        return leftBytes.Length == rightBytes.Length &&
               CryptographicOperations.FixedTimeEquals(leftBytes, rightBytes);
    }
}
