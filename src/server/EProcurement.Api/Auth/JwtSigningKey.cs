using System.Security.Cryptography;
using System.Text;

namespace EProcurement.Api.Auth;

public sealed class JwtSigningKey
{
    public const int MinimumKeyBytes = 32;

    public JwtSigningKey(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static string Resolve(IConfiguration configuration, bool allowEphemeralDevelopmentKey)
    {
        var configured = configuration["Auth:SigningKey"];
        if (!string.IsNullOrWhiteSpace(configured))
        {
            if (Encoding.UTF8.GetByteCount(configured) < MinimumKeyBytes)
            {
                throw new InvalidOperationException(
                    $"Auth:SigningKey must be at least {MinimumKeyBytes} bytes in all environments.");
            }

            return configured;
        }

        if (allowEphemeralDevelopmentKey)
        {
            return Convert.ToBase64String(RandomNumberGenerator.GetBytes(MinimumKeyBytes));
        }

        throw new InvalidOperationException("Auth:SigningKey is required when not running in Development.");
    }
}
