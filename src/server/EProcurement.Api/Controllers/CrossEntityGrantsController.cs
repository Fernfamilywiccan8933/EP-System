using EProcurement.Application.Platform;
using EProcurement.Application.Rbac;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EProcurement.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/platform/cross-entity-grants")]
public sealed class CrossEntityGrantsController(ICrossEntityGrantService grants) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = PermissionNames.PlatformCrossEntityGrantManage)]
    public async Task<ActionResult<IReadOnlyList<CrossEntityGrantResponse>>> List(CancellationToken cancellationToken) =>
        Ok(await grants.ListAsync(cancellationToken));

    [HttpPost]
    [Authorize(Policy = PermissionNames.PlatformCrossEntityGrantManage)]
    public async Task<ActionResult<CrossEntityGrantResponse>> Create(
        CreateCrossEntityGrantRequest request,
        CancellationToken cancellationToken)
    {
        var created = await grants.CreateAsync(request, cancellationToken);
        return Created($"/api/platform/cross-entity-grants/{created.Id}", created);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = PermissionNames.PlatformCrossEntityGrantManage)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await grants.RevokeAsync(id, cancellationToken);
        return NoContent();
    }
}
