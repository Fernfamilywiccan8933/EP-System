using EProcurement.Api.Auth;
using EProcurement.Api.Errors;
using EProcurement.Application.Auth;
using EProcurement.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace EProcurement.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    IAuthService auth,
    IDiscoveryService discovery,
    LoginAccountLimiter accountLimiter) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<ActionResult<AccessTokenResponse>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        if (!await accountLimiter.TryAcquireAsync(request.Email, cancellationToken))
        {
            return TooManyRequests();
        }

        var session = await auth.LoginAsync(request, cancellationToken);
        AuthCookies.Append(Response, Request.IsHttps, session);
        return Ok(new AccessTokenResponse(session.AccessToken, session.ExpiresAtUtc, session.CsrfToken));
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting("refresh")]
    public async Task<ActionResult<AccessTokenResponse>> Refresh(CancellationToken cancellationToken)
    {
        if (!AuthCookies.CsrfHeaderMatchesCookie(Request))
        {
            return CsrfFailed();
        }

        if (!Request.Cookies.TryGetValue(AuthCookies.Refresh, out var refresh) || string.IsNullOrWhiteSpace(refresh))
        {
            return Unauthorized();
        }

        var session = await auth.RefreshAsync(refresh, Request.Headers[AuthCookies.CsrfHeader].ToString(), cancellationToken);
        AuthCookies.Append(Response, Request.IsHttps, session);
        return Ok(new AccessTokenResponse(session.AccessToken, session.ExpiresAtUtc, session.CsrfToken));
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    [EnableRateLimiting("refresh")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        if (!AuthCookies.CsrfHeaderMatchesCookie(Request))
        {
            return CsrfFailed();
        }

        Request.Cookies.TryGetValue(AuthCookies.Refresh, out var refresh);
        await auth.LogoutAsync(refresh, Request.Headers[AuthCookies.CsrfHeader].ToString(), cancellationToken);
        AuthCookies.Clear(Response, Request.IsHttps);
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<CurrentUserResponse>> Me(CancellationToken cancellationToken) =>
        Ok(await auth.GetMeAsync(cancellationToken));

    [HttpGet("me/entity-memberships")]
    [Authorize]
    public async Task<ActionResult<IReadOnlyList<EntityMembershipSummaryResponse>>> EntityMemberships(CancellationToken cancellationToken) =>
        Ok(await discovery.ListOwnEntityMembershipsAsync(cancellationToken));

    [HttpGet("me/supplier-memberships")]
    [Authorize]
    public async Task<ActionResult<IReadOnlyList<SupplierMembershipSummaryResponse>>> SupplierMemberships(CancellationToken cancellationToken) =>
        Ok(await discovery.ListOwnSupplierMembershipsAsync(cancellationToken));

    [HttpPost("context/entity")]
    [Authorize]
    public async Task<ActionResult<ContextTokenResult>> SwitchEntity(SelectEntityContextRequest request, CancellationToken cancellationToken)
    {
        Request.Cookies.TryGetValue(AuthCookies.Refresh, out var refresh);
        return Ok(await discovery.SwitchEntityAsync(request, refresh, cancellationToken));
    }

    [HttpPost("context/supplier")]
    [Authorize]
    public async Task<ActionResult<ContextTokenResult>> SwitchSupplier(SelectSupplierContextRequest request, CancellationToken cancellationToken)
    {
        Request.Cookies.TryGetValue(AuthCookies.Refresh, out var refresh);
        return Ok(await discovery.SwitchSupplierAsync(request, refresh, cancellationToken));
    }

    private ObjectResult TooManyRequests()
    {
        var detail = ErrorLocalizer.Localize(Request.Headers.AcceptLanguage.ToString(), ErrorCodes.TooManyRequests, null);
        return Problem(title: detail, statusCode: StatusCodes.Status429TooManyRequests);
    }

    private ObjectResult CsrfFailed()
    {
        var detail = ErrorLocalizer.Localize(Request.Headers.AcceptLanguage.ToString(), ErrorCodes.Csrf, null);
        return Problem(title: detail, statusCode: StatusCodes.Status403Forbidden);
    }
}

public sealed record AccessTokenResponse(string AccessToken, DateTimeOffset ExpiresAtUtc, string CsrfToken);
