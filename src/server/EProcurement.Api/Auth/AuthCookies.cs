using System.Security.Cryptography;
using System.Text;
using EProcurement.Application.Auth;

namespace EProcurement.Api.Auth;

public static class AuthCookies
{
    public const string Refresh = "eprocurement.refresh";
    public const string Csrf = "eprocurement.csrf";
    public const string CsrfHeader = "X-CSRF-Token";

    public static void Append(HttpResponse response, bool https, AccessTokenResult session)
    {
        response.Cookies.Append(Refresh, session.RefreshToken, RefreshOptions(https, session.RefreshExpiresAtUtc));
        response.Cookies.Append(Csrf, session.CsrfToken, CsrfOptions(https, session.RefreshExpiresAtUtc));
    }

    public static void Clear(HttpResponse response, bool https)
    {
        response.Cookies.Delete(Refresh, RefreshOptions(https, DateTimeOffset.UnixEpoch));
        response.Cookies.Delete(Csrf, CsrfOptions(https, DateTimeOffset.UnixEpoch));
    }

    public static bool CsrfHeaderMatchesCookie(HttpRequest request)
    {
        var header = request.Headers[CsrfHeader].ToString();
        if (!request.Cookies.TryGetValue(Csrf, out var cookie))
        {
            return false;
        }

        var headerBytes = Encoding.UTF8.GetBytes(header);
        var cookieBytes = Encoding.UTF8.GetBytes(cookie);
        return headerBytes.Length > 0
            && headerBytes.Length == cookieBytes.Length
            && CryptographicOperations.FixedTimeEquals(headerBytes, cookieBytes);
    }

    private static CookieOptions RefreshOptions(bool https, DateTimeOffset expires) => new()
    {
        HttpOnly = true,
        Secure = https,
        SameSite = SameSiteMode.Lax,
        Path = "/api/auth",
        Expires = expires,
        IsEssential = true,
    };

    private static CookieOptions CsrfOptions(bool https, DateTimeOffset expires) => new()
    {
        HttpOnly = false,
        Secure = https,
        SameSite = SameSiteMode.Lax,
        Path = "/",
        Expires = expires,
        IsEssential = true,
    };
}
