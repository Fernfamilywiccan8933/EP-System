using System.Security.Cryptography;
using System.Text.Json;
using EProcurement.Application.Auth;
using EProcurement.Application.Common;
using EProcurement.Application.Rbac;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace EProcurement.Api.Controllers;

[ApiController]
public sealed class AccountEnrollmentController(IAccountEnrollment enrollment, IDataProtectionProvider protection) : ControllerBase
{
    private readonly ITimeLimitedDataProtector _invitations = protection
        .CreateProtector("EProcurement.AccountEnrollment.v1").ToTimeLimitedDataProtector();

    [HttpGet("api/platform/user-enrollment")]
    [Authorize(Policy = PermissionNames.PlatformUsersInvite)]
    public async Task<ActionResult<EnrollmentOptions>> Options(CancellationToken cancellationToken) =>
        Ok(await enrollment.GetOptionsAsync(cancellationToken));

    [HttpPost("api/platform/user-enrollment/suppliers")]
    [Authorize(Policy = PermissionNames.PlatformUsersInvite)]
    public async Task<ActionResult<EnrollmentOrganization>> CreateSupplier(
        CreateSupplierOrganizationRequest request, CancellationToken cancellationToken) =>
        Ok(await enrollment.CreateSupplierAsync(request, cancellationToken));

    [HttpPost("api/platform/user-enrollment/invitations")]
    [Authorize(Policy = PermissionNames.PlatformUsersInvite)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Invite(InviteAccountRequest request, CancellationToken cancellationToken)
    {
        var invitation = await enrollment.IssueAsync(request, cancellationToken);
        var token = _invitations.Protect(JsonSerializer.Serialize(invitation), TimeSpan.FromHours(24));
        return Ok(new { token });
    }

    [HttpPost("api/auth/signup")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> SignUp(AcceptInvitationRequest request, CancellationToken cancellationToken)
    {
        AccountInvitation? invitation;
        try
        {
            invitation = JsonSerializer.Deserialize<AccountInvitation>(_invitations.Unprotect(request.Token));
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException or JsonException)
        {
            throw InvalidInvitation();
        }

        if (invitation is null) throw InvalidInvitation();
        await enrollment.EnrollAsync(invitation, request.Password, cancellationToken);
        return NoContent();
    }

    private static AppException InvalidInvitation() =>
        new(400, ErrorCodes.InvitationInvalid, "This invitation is invalid or expired.");
}
