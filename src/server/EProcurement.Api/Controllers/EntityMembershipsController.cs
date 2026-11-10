using EProcurement.Application.Entities;
using EProcurement.Application.Rbac;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EProcurement.Api.Controllers;

[ApiController]
[Authorize(Policy = PermissionNames.EntityUsersManage)]
[Route("api/entities/{governmentEntityId:guid}/memberships")]
public sealed class EntityMembershipsController(IEntityMembershipService memberships) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<EntityMembershipResponse>>> List(
        Guid governmentEntityId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default) =>
        Ok(await memberships.ListAsync(governmentEntityId, page, pageSize, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<EntityMembershipResponse>> Create(
        Guid governmentEntityId,
        CreateEntityMembershipRequest request,
        CancellationToken cancellationToken)
    {
        var created = await memberships.CreateAsync(governmentEntityId, request, cancellationToken);
        return Created($"/api/entities/{governmentEntityId}/memberships/{created.Id}", created);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid governmentEntityId, Guid id, CancellationToken cancellationToken)
    {
        await memberships.RevokeAsync(governmentEntityId, id, cancellationToken);
        return NoContent();
    }

    [HttpPut("{id:guid}/roles")]
    public async Task<ActionResult<EntityMembershipResponse>> ReplaceRoles(
        Guid governmentEntityId,
        Guid id,
        UpdateEntityMembershipRolesRequest request,
        CancellationToken cancellationToken) =>
        Ok(await memberships.ReplaceRolesAsync(governmentEntityId, id, request, cancellationToken));
}
