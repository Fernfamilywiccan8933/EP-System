using EProcurement.Application.Bids;
using EProcurement.Application.Rbac;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EProcurement.Api.Controllers;

[ApiController]
[Route("api/supplier/organizations/{supplierOrganizationId:guid}/tenders/{tenderId:guid}/bid")]
public sealed class SupplierBidsController(IBidService bids) : ControllerBase
{
    [HttpPost]
    [Authorize(Policy = PermissionNames.SupplierBidsSubmit)]
    public async Task<ActionResult<BidReceipt>> Submit(Guid supplierOrganizationId, Guid tenderId, CancellationToken cancellationToken)
    {
        var receipt = await bids.SubmitAsync(supplierOrganizationId, tenderId, cancellationToken);
        return CreatedAtAction(nameof(GetOwn), new { supplierOrganizationId, tenderId }, receipt);
    }

    [HttpGet]
    [Authorize(Policy = PermissionNames.SupplierBidsViewOwn)]
    public async Task<ActionResult<BidReceipt>> GetOwn(Guid supplierOrganizationId, Guid tenderId, CancellationToken cancellationToken) =>
        Ok(await bids.GetOwnAsync(supplierOrganizationId, tenderId, cancellationToken));
}
