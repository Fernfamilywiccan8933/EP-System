using EProcurement.Application.Bids;
using EProcurement.Application.Rbac;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace EProcurement.Api.Controllers;

[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/supplier/organizations/{supplierOrganizationId:guid}/tenders/{tenderId:guid}/bid")]
public sealed class SupplierBidsController(IBidService bids) : ControllerBase
{
    [HttpPost]
    [Authorize(Policy = PermissionNames.SupplierBidsSubmit)]
    public async Task<ActionResult<BidReceipt>> Submit(Guid supplierOrganizationId, Guid tenderId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] SubmitBidRequest? submission, CancellationToken cancellationToken)
    {
        var receipt = await bids.SubmitAsync(supplierOrganizationId, tenderId, submission, cancellationToken);
        return CreatedAtAction(nameof(GetOwn), new { supplierOrganizationId, tenderId }, receipt);
    }

    [HttpGet]
    [Authorize(Policy = PermissionNames.SupplierBidsViewOwn)]
    public async Task<ActionResult<BidReceipt>> GetOwn(Guid supplierOrganizationId, Guid tenderId, CancellationToken cancellationToken) =>
        Ok(await bids.GetOwnAsync(supplierOrganizationId, tenderId, cancellationToken));
}
