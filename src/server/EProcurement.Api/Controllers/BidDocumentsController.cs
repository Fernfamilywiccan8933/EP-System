using EProcurement.Application.Bids;
using EProcurement.Application.Rbac;
using EProcurement.Domain.Bids;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EProcurement.Api.Controllers;

[ApiController]
[Route("api/supplier/organizations/{supplierOrganizationId:guid}/tenders/{tenderId:guid}/bid/documents")]
public sealed class BidDocumentsController(IBidDocumentService documents) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = PermissionNames.SupplierBidsViewOwn)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<BidWorkspace>> GetWorkspace(Guid supplierOrganizationId, Guid tenderId,
        CancellationToken cancellationToken) =>
        Ok(await documents.GetWorkspaceAsync(supplierOrganizationId, tenderId, cancellationToken));

    [HttpPut("{envelope}")]
    [Authorize(Policy = PermissionNames.SupplierBidsSubmit)]
    [RequestSizeLimit(IBidDocumentService.MaxBytes)]
    public async Task<ActionResult<BidDocumentReceipt>> Upload(Guid supplierOrganizationId, Guid tenderId, string envelope,
        CancellationToken cancellationToken)
    {
        if (ParseEnvelope(envelope) is not { } kind)
        {
            return NotFound();
        }

        if (!string.Equals(Request.GetTypedHeaders().ContentType?.MediaType.Value, "application/pdf", StringComparison.OrdinalIgnoreCase))
        {
            return StatusCode(StatusCodes.Status415UnsupportedMediaType);
        }

        if (Request.ContentLength > IBidDocumentService.MaxBytes)
        {
            return StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        try
        {
            return Ok(await documents.UploadAsync(supplierOrganizationId, tenderId, kind, Request.Body, cancellationToken));
        }
        catch (BadHttpRequestException exception) when (exception.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return StatusCode(StatusCodes.Status413PayloadTooLarge);
        }
    }

    [HttpGet("{envelope}")]
    [Authorize(Policy = PermissionNames.SupplierBidsViewOwn)]
    public async Task<IActionResult> Download(Guid supplierOrganizationId, Guid tenderId, string envelope,
        CancellationToken cancellationToken)
    {
        if (ParseEnvelope(envelope) is not { } kind)
        {
            return NotFound();
        }

        var document = await documents.DownloadAsync(supplierOrganizationId, tenderId, kind, cancellationToken);
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(document.Content, "application/pdf", document.FileName);
    }

    private static BidEnvelope? ParseEnvelope(string envelope) => envelope.ToLowerInvariant() switch
    {
        "technical" => BidEnvelope.Technical,
        "financial" => BidEnvelope.Financial,
        _ => null,
    };
}
