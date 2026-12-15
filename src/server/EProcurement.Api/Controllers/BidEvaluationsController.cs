using EProcurement.Application.Bids;
using EProcurement.Application.Rbac;
using EProcurement.Application.Tenders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EProcurement.Api.Controllers;

[ApiController]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/entities/{governmentEntityId:guid}/tenders/{tenderId:guid}/opening")]
public sealed class BidEvaluationsController(IBidEvaluationService evaluations) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<EvaluationWorkspaceResponse>> Get(Guid governmentEntityId, Guid tenderId, CancellationToken cancellationToken) =>
        Ok(await evaluations.GetWorkspaceAsync(governmentEntityId, tenderId, cancellationToken));

    [HttpPut("technical/bids/{bidId:guid}/evaluation")]
    public async Task<ActionResult<TechnicalEvaluationResponse>> EvaluateTechnical(Guid governmentEntityId, Guid tenderId, Guid bidId,
        TechnicalEvaluationRequest request, CancellationToken cancellationToken) =>
        Ok(await evaluations.SaveTechnicalAsync(governmentEntityId, tenderId, bidId, request, cancellationToken));

    [HttpPost("financial")]
    [Authorize(Policy = PermissionNames.EntityBidsOpen)]
    public async Task<ActionResult<EvaluationWorkspaceResponse>> OpenFinancial(Guid governmentEntityId, Guid tenderId,
        OpenFinancialRequest request, CancellationToken cancellationToken) =>
        Ok(await evaluations.OpenFinancialAsync(governmentEntityId, tenderId, request.Currency, cancellationToken));

    [HttpGet("financial/bids")]
    public async Task<ActionResult<TenderPage<FinancialBidResponse>>> ListFinancial(Guid governmentEntityId, Guid tenderId,
        [FromQuery] int page = 1, CancellationToken cancellationToken = default) =>
        Ok(await evaluations.ListFinancialAsync(governmentEntityId, tenderId, page, cancellationToken));

    [HttpPut("financial/bids/{bidId:guid}/evaluation")]
    public async Task<ActionResult<FinancialEvaluationResponse>> EvaluateFinancial(Guid governmentEntityId, Guid tenderId, Guid bidId,
        FinancialEvaluationRequest request, CancellationToken cancellationToken) =>
        Ok(await evaluations.SaveFinancialAsync(governmentEntityId, tenderId, bidId, request, cancellationToken));

    [HttpGet("financial/bids/{bidId:guid}/document")]
    public async Task<IActionResult> Download(Guid governmentEntityId, Guid tenderId, Guid bidId, CancellationToken cancellationToken)
    {
        var document = await evaluations.DownloadFinancialAsync(governmentEntityId, tenderId, bidId, cancellationToken);
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(document.Content, "application/pdf", document.FileName);
    }
}
