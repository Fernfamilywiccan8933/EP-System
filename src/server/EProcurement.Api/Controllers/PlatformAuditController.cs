using EProcurement.Application.Platform;
using EProcurement.Application.Rbac;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EProcurement.Api.Controllers;

[ApiController]
[Authorize(Policy = PermissionNames.PlatformAuditRead)]
[Route("api/platform/audit-logs")]
public sealed class PlatformAuditController(IPlatformAuditService audit) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PlatformAuditLogPageResponse>> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default) =>
        Ok(await audit.ListPlatformSliceAsync(page, pageSize, cancellationToken));
}
