using EProcurement.Api.Errors;
using EProcurement.Application.Common;
using EProcurement.Application.Rbac;
using EProcurement.Application.Tenders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EProcurement.Api.Controllers;

[ApiController]
[Authorize(Policy = PermissionNames.EntityTendersCreate)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/entities/{governmentEntityId:guid}/tenders/technical-checklist/extract")]
public sealed class TechnicalChecklistController(LocalAdvisoryClient advisory) : ControllerBase
{
    [HttpPost]
    [RequestSizeLimit(7_100_000)]
    public async Task<ActionResult<ChecklistExtraction>> Extract(ExtractRequest request, CancellationToken cancellationToken)
    {
        if (request.Document is not { Length: > 0 and <= TenderRequirements.MaximumPdfBytes } pdf
            || !pdf.AsSpan().StartsWith("%PDF-"u8))
            throw new AppException(400, "checklist_invalid_pdf", "Upload a PDF no larger than 5 MiB.");

        var language = ErrorLocalizer.IsArabic(Request.Headers.AcceptLanguage.ToString()) ? "ar" : "en";
        var result = await advisory.RequestAsync<LocalExtraction>("extract-requirements", new { document = pdf, language }, cancellationToken);
        if (!LocalAdvisoryClient.ValidText(result.Model, 200) || result.PageCount < 1 || result.PagesRead < 1
            || result.PagesRead > result.PageCount || result.Suggestions is not { Length: <= ConfirmTechnicalChecklist.MaximumEntries }
            || result.Suggestions.Any(item => item is null || item.Page < 1 || item.Page > result.PageCount
                || !LocalAdvisoryClient.ValidText(item.Requirement, 400) || !LocalAdvisoryClient.ValidText(item.Quote, 240)
                || !LocalAdvisoryClient.ValidText(item.Reason, 240)))
            throw LocalAdvisoryClient.Unavailable();

        return Ok(new ChecklistExtraction(ConfirmTechnicalChecklist.Version(pdf), result.Model, result.PagesRead,
            result.PageCount, result.Partial, result.Suggestions));
    }

    public sealed record ExtractRequest(byte[]? Document);
    public sealed record Suggestion(string Requirement, int Page, string Quote, string Reason);
    public sealed record LocalExtraction(string Model, int PagesRead, int PageCount, bool Partial, Suggestion[] Suggestions);
    public sealed record ChecklistExtraction(string PdfVersion, string Model, int PagesRead, int PageCount, bool Partial, Suggestion[] Suggestions);
}
