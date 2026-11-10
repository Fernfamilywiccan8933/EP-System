using System.Threading.RateLimiting;
using EProcurement.Infrastructure.Configuration;
using Microsoft.Extensions.Options;

namespace EProcurement.Api.Auth;

public sealed class LoginAccountLimiter : IDisposable
{
    private readonly PartitionedRateLimiter<string> _limiter;

    public LoginAccountLimiter(IOptions<AuthOptions> options)
    {
        var permit = Math.Max(1, options.Value.LoginPermitLimit);
        var window = TimeSpan.FromSeconds(Math.Max(1, options.Value.LoginWindowSeconds));
        _limiter = PartitionedRateLimiter.Create<string, string>(key =>
            RateLimitPartition.GetFixedWindowLimiter(
                key,
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permit,
                    Window = window,
                    QueueLimit = 0,
                    AutoReplenishment = true,
                }));
    }

    public async ValueTask<bool> TryAcquireAsync(string? email, CancellationToken cancellationToken)
    {
        var key = string.IsNullOrWhiteSpace(email) ? "unknown" : email.Trim().ToUpperInvariant();
        using var lease = await _limiter.AcquireAsync(key, 1, cancellationToken);
        return lease.IsAcquired;
    }

    public void Dispose() => _limiter.Dispose();
}
