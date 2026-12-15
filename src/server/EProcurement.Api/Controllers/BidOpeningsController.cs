using EProcurement.Application.Bids;
using EProcurement.Application.Rbac;
using EProcurement.Application.Tenders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EProcurement.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/entities/{governmentEntityId:guid}/tenders/{tenderId:guid}")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class BidOpeningsController(IBidOpeningService openings) : ControllerBase
{
    [HttpGet("committee")]
    [Authorize(Policy = PermissionNames.EntityTendersManageCommittee)]
    public async Task<ActionResult<IReadOnlyList<TenderCommitteeMemberResponse>>> ListCommittee(
        Guid governmentEntityId, Guid tenderId, CancellationToken cancellationToken) =>
        Ok(await openings.ListCommitteeAsync(governmentEntityId, tenderId, cancellationToken));

    [HttpPost("committee")]
    [Authorize(Policy = PermissionNames.EntityTendersManageCommittee)]
    public async Task<ActionResult<TenderCommitteeMemberResponse>> Assign(
        Guid governmentEntityId, Guid tenderId, AssignCommitteeMemberRequest request, CancellationToken cancellationToken) =>
        Ok(await openings.AssignAsync(governmentEntityId, tenderId, request.Email, cancellationToken));

    [HttpDelete("committee/{membershipId:guid}")]
    [Authorize(Policy = PermissionNames.EntityTendersManageCommittee)]
    public async Task<IActionResult> Remove(Guid governmentEntityId, Guid tenderId, Guid membershipId, CancellationToken cancellationToken)
    {
        await openings.RemoveAsync(governmentEntityId, tenderId, membershipId, cancellationToken);
        return NoContent();
    }

    [HttpGet("opening/technical")]
    public async Task<ActionResult<TechnicalOpeningResponse>> GetOpening(
        Guid governmentEntityId, Guid tenderId, CancellationToken cancellationToken) =>
        Ok(await openings.GetOpeningAsync(governmentEntityId, tenderId, cancellationToken));

    [HttpPost("opening/technical")]
    [Authorize(Policy = PermissionNames.EntityBidsOpen)]
    public async Task<ActionResult<TechnicalOpeningResponse>> OpenTechnical(
        Guid governmentEntityId, Guid tenderId, CancellationToken cancellationToken) =>
        Ok(await openings.OpenTechnicalAsync(governmentEntityId, tenderId, cancellationToken));

    [HttpGet("opening/technical/bids")]
    public async Task<ActionResult<TenderPage<TechnicalBidResponse>>> ListTechnical(
        Guid governmentEntityId, Guid tenderId, [FromQuery] int page = 1, CancellationToken cancellationToken = default) =>
        Ok(await openings.ListTechnicalAsync(governmentEntityId, tenderId, page, cancellationToken));

    [HttpGet("opening/technical/bids/{bidId:guid}/document")]
    public async Task<IActionResult> Download(Guid governmentEntityId, Guid tenderId, Guid bidId, CancellationToken cancellationToken)
    {
        var document = await openings.DownloadTechnicalAsync(governmentEntityId, tenderId, bidId, cancellationToken);
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(document.Content, "application/pdf", document.FileName);
    }
}
