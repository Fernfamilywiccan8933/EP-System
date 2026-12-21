using EProcurement.Application.Bids;
using EProcurement.Application.Rbac;
using EProcurement.Application.Tenders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EProcurement.Api.Controllers;

[ApiController]
[Authorize(Policy = PermissionNames.EntityAwardsDecide)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/entities/{governmentEntityId:guid}/tenders/{tenderId:guid}/award")]
public sealed class TenderAwardsController(ITenderAwardService awards) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<AwardWorkspace>> Get(Guid governmentEntityId, Guid tenderId, CancellationToken cancellationToken) =>
        Ok(await awards.GetAsync(governmentEntityId, tenderId, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<AwardDecision>> Award(Guid governmentEntityId, Guid tenderId, AwardRequest request,
        CancellationToken cancellationToken) =>
        Ok(await awards.AwardAsync(governmentEntityId, tenderId, request, cancellationToken));
}

[ApiController]
[Authorize(Policy = PermissionNames.SupplierBidsViewOwn)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/supplier/organizations/{supplierOrganizationId:guid}/award-notifications")]
public sealed class AwardNotificationsController(ITenderAwardService awards) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<TenderPage<AwardNotification>>> List(Guid supplierOrganizationId, [FromQuery] int page = 1,
        CancellationToken cancellationToken = default) =>
        Ok(await awards.ListNotificationsAsync(supplierOrganizationId, page, cancellationToken));
}
