using EProcurement.Application.Rbac;
using EProcurement.Application.Suppliers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EProcurement.Api.Controllers;

[ApiController]
[Authorize(Policy = PermissionNames.SupplierUsersManage)]
[Route("api/supplier/organizations/{supplierOrganizationId:guid}/memberships")]
public sealed class SupplierMembershipsController(ISupplierMembershipService memberships) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SupplierMembershipResponse>>> List(
        Guid supplierOrganizationId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default) =>
        Ok(await memberships.ListAsync(supplierOrganizationId, page, pageSize, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<SupplierMembershipResponse>> Create(
        Guid supplierOrganizationId,
        CreateSupplierMembershipRequest request,
        CancellationToken cancellationToken)
    {
        var created = await memberships.CreateAsync(supplierOrganizationId, request, cancellationToken);
        return Created($"/api/supplier/organizations/{supplierOrganizationId}/memberships/{created.Id}", created);
    }

    [HttpDelete("{membershipId:guid}")]
    public async Task<IActionResult> Revoke(
        Guid supplierOrganizationId, Guid membershipId, CancellationToken cancellationToken)
    {
        await memberships.RevokeAsync(supplierOrganizationId, membershipId, cancellationToken);
        return NoContent();
    }
}
