using EProcurement.Application.Rbac;
using EProcurement.Application.Tenders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EProcurement.Api.Controllers;

[ApiController]
[Authorize(Policy = PermissionNames.SupplierTendersViewPublished)]
[Route("api/supplier/organizations/{supplierOrganizationId:guid}/tenders")]
public sealed class PublishedTendersController(IPublishedTenderService tenders) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<TenderPage<PublishedTenderListItem>>> List(
        Guid supplierOrganizationId, [FromQuery] int page = 1, [FromQuery] Guid? issuingEntityId = null,
        [FromQuery] DateTimeOffset? closingFromUtc = null, [FromQuery] DateTimeOffset? closingBeforeUtc = null,
        [FromQuery] SupplierTenderAvailability availability = SupplierTenderAvailability.All,
        [FromQuery] SupplierTenderSort sort = SupplierTenderSort.RecentlyPublished,
        CancellationToken cancellationToken = default) =>
        Ok(await tenders.ListAsync(supplierOrganizationId, page,
            new PublishedTenderFilter(issuingEntityId, closingFromUtc, closingBeforeUtc, availability, sort), cancellationToken));

    [HttpGet("issuers")]
    public async Task<ActionResult<IReadOnlyList<TenderIssuer>>> ListIssuers(
        Guid supplierOrganizationId, CancellationToken cancellationToken) =>
        Ok(await tenders.ListIssuersAsync(supplierOrganizationId, cancellationToken));

    [HttpGet("{tenderId:guid}/requirements-pdf")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> DownloadRequirements(Guid supplierOrganizationId, Guid tenderId, CancellationToken cancellationToken)
    {
        var pdf = await tenders.GetRequirementsPdfAsync(supplierOrganizationId, tenderId, cancellationToken);
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(pdf, "application/pdf", "requirements.pdf");
    }

    [HttpGet("{tenderId:guid}")]
    public async Task<ActionResult<PublishedTenderResponse>> Get(Guid supplierOrganizationId, Guid tenderId, CancellationToken cancellationToken) =>
        Ok(await tenders.GetAsync(supplierOrganizationId, tenderId, cancellationToken));
}
