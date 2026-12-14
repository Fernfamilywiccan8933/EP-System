using EProcurement.Api.Authorization;
using EProcurement.Application.Platform;
using EProcurement.Application.Rbac;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EProcurement.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/platform/entities")]
public sealed class PlatformEntitiesController(IPlatformEntityService entities) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = AuthorizationPolicies.PlatformEntitiesRead)]
    public async Task<ActionResult<IReadOnlyList<GovernmentEntityResponse>>> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] string? search = null,
        CancellationToken cancellationToken = default) =>
        Ok((await entities.ListAsync(page, pageSize, search, cancellationToken)).Items);

    [HttpGet("page")]
    [Authorize(Policy = AuthorizationPolicies.PlatformEntitiesRead)]
    public async Task<ActionResult<GovernmentEntityPage>> Page(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] string? search = null,
        CancellationToken cancellationToken = default) =>
        Ok(await entities.ListAsync(page, pageSize, search, cancellationToken));

    [HttpPost]
    [Authorize(Policy = PermissionNames.PlatformEntitiesCreate)]
    public async Task<ActionResult<GovernmentEntityResponse>> Create(
        CreateGovernmentEntityRequest request,
        CancellationToken cancellationToken)
    {
        var created = await entities.CreateAsync(request, cancellationToken);
        return Created($"/api/platform/entities/{created.Id}", created);
    }

    [HttpPatch("{id:guid}")]
    [Authorize(Policy = AuthorizationPolicies.PlatformEntitiesRead)]
    public async Task<ActionResult<GovernmentEntityResponse>> Update(
        Guid id,
        UpdateGovernmentEntityRequest request,
        CancellationToken cancellationToken) =>
        Ok(await entities.UpdateAsync(id, request, cancellationToken));
}
