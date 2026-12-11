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
        Guid supplierOrganizationId, [FromQuery] int page = 1, CancellationToken cancellationToken = default) =>
        Ok(await tenders.ListAsync(supplierOrganizationId, page, cancellationToken));

    [HttpGet("{tenderId:guid}")]
    public async Task<ActionResult<PublishedTenderResponse>> Get(Guid supplierOrganizationId, Guid tenderId, CancellationToken cancellationToken) =>
        Ok(await tenders.GetAsync(supplierOrganizationId, tenderId, cancellationToken));
}
