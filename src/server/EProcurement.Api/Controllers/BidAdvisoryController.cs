using EProcurement.Api.Errors;
using EProcurement.Application.Bids;
using EProcurement.Application.Common;
using EProcurement.Domain.Bids;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EProcurement.Api.Controllers;

[ApiController]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/entities/{governmentEntityId:guid}/tenders/{tenderId:guid}/opening/{envelope}/bids/{bidId:guid}/advisory")]
public sealed class BidAdvisoryController(IBidOpeningService opening, LocalAdvisoryClient advisory) : ControllerBase
{
    public const string ClientName = "BidAdvisory";

    [HttpPost]
    public async Task<ActionResult<AdvisoryResult>> Analyze(Guid governmentEntityId, Guid tenderId, Guid bidId, string envelope,
        CancellationToken cancellationToken)
    {
        var type = envelope switch
        {
            "technical" => BidEnvelope.Technical,
            "financial" => BidEnvelope.Financial,
            _ => throw new AppException(404, ErrorCodes.NotFound, "Resource was not found."),
        };
        var language = ErrorLocalizer.IsArabic(Request.Headers.AcceptLanguage.ToString()) ? "ar" : "en";
        // Apply the envelope release and reviewer assignment checks before sending evidence to AI.
        var evidence = await opening.PrepareAdvisoryAsync(governmentEntityId, tenderId, bidId, type, language, cancellationToken);
        var result = await advisory.RequestAsync<AdvisoryResult>("analyze", evidence, cancellationToken);
        if (!LocalAdvisoryClient.ValidText(result.Model, 200) || !LocalAdvisoryClient.ValidText(result.Summary, 1200)
            || result.ReviewPoints is not { Length: > 0 and <= 5 }
            || result.ReviewPoints.Any(point => !LocalAdvisoryClient.ValidText(point, 500)))
            throw LocalAdvisoryClient.Unavailable();
        return Ok(result);
    }

    public sealed record AdvisoryResult(string Model, string Summary, string[] ReviewPoints);
}
