using EProcurement.Application.Rbac;
using EProcurement.Application.Tenders;
using EProcurement.Domain.Tenders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace EProcurement.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/entities/{governmentEntityId:guid}/tenders")]
public sealed class TendersController(ITenderService tenders) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<TenderPage<TenderListItem>>> List(
        Guid governmentEntityId, [FromQuery] int page = 1, [FromQuery] TenderStatus? status = null,
        CancellationToken cancellationToken = default) =>
        Ok(await tenders.ListAsync(governmentEntityId, page, status, cancellationToken));

    [HttpGet("{tenderId:guid}")]
    public async Task<ActionResult<TenderResponse>> Get(Guid governmentEntityId, Guid tenderId, CancellationToken cancellationToken) =>
        Ok(await tenders.GetAsync(governmentEntityId, tenderId, cancellationToken));

    [HttpGet("{tenderId:guid}/requirements-pdf")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> DownloadRequirements(Guid governmentEntityId, Guid tenderId, CancellationToken cancellationToken)
    {
        var pdf = await tenders.GetRequirementsPdfAsync(governmentEntityId, tenderId, cancellationToken);
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(pdf, "application/pdf", "requirements.pdf");
    }

    [HttpPost]
    [Authorize(Policy = PermissionNames.EntityTendersCreate)]
    public async Task<ActionResult<TenderResponse>> Create(
        Guid governmentEntityId, TenderDraftRequest request, CancellationToken cancellationToken)
    {
        var created = await tenders.CreateAsync(governmentEntityId, request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { governmentEntityId, tenderId = created.Id }, created);
    }

    [HttpPatch("{tenderId:guid}")]
    [Authorize(Policy = PermissionNames.TenderUpdate)]
    public async Task<ActionResult<TenderResponse>> Update(
        Guid governmentEntityId, Guid tenderId, TenderDraftRequest request, CancellationToken cancellationToken) =>
        Ok(await tenders.UpdateAsync(governmentEntityId, tenderId, request, cancellationToken));

    [HttpPost("{tenderId:guid}/publish")]
    [Authorize(Policy = PermissionNames.EntityTendersPublish)]
    public async Task<ActionResult<TenderResponse>> Publish(
        Guid governmentEntityId,
        Guid tenderId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] PublishTenderRequest? request,
        CancellationToken cancellationToken) =>
        Ok(await tenders.PublishAsync(governmentEntityId, tenderId, request, cancellationToken));
}
