using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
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
public sealed class BidAdvisoryController(IBidOpeningService opening, IHttpClientFactory clients,
    IConfiguration configuration, TimeProvider clock) : ControllerBase
{
    public const string ClientName = "BidAdvisory";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
    };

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
        var secret = configuration["Advisory:SigningKey"];
        var language = ErrorLocalizer.IsArabic(Request.Headers.AcceptLanguage.ToString()) ? "ar" : "en";
        if (secret is not { Length: >= 32 }) throw Unavailable();

        // The same committee and release checks used for downloads run before preparing any payload.
        var evidence = await opening.PrepareAdvisoryAsync(governmentEntityId, tenderId, bidId, type, language, cancellationToken);
        var payload = JsonSerializer.SerializeToUtf8Bytes(evidence, Json);
        var timestamp = clock.GetUtcNow().ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        using var signer = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(secret));
        signer.AppendData(Encoding.ASCII.GetBytes(timestamp + "."));
        signer.AppendData(payload);
        using var message = new HttpRequestMessage(HttpMethod.Post, "analyze")
        {
            Content = new ByteArrayContent(payload),
        };
        message.Content.Headers.ContentType = new("application/json");
        message.Headers.Add("X-Advisory-Timestamp", timestamp);
        message.Headers.Add("X-Advisory-Signature", Convert.ToHexStringLower(signer.GetHashAndReset()));

        try
        {
            using var client = clients.CreateClient(ClientName);
            using var response = await client.SendAsync(message, cancellationToken);
            if (response.StatusCode == HttpStatusCode.UnprocessableEntity)
                throw new AppException(422, "advisory_no_text", "The advisory service could not read text from this PDF.");
            response.EnsureSuccessStatusCode();
            var result = await response.Content.ReadFromJsonAsync<AdvisoryResult>(Json, cancellationToken);
            if (result is null || !ValidText(result.Model, 200) || !ValidText(result.Summary, 1200)
                || result.ReviewPoints is not { Length: > 0 and <= 5 } || result.ReviewPoints.Any(point => !ValidText(point, 500)))
                throw Unavailable();
            return Ok(result);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested &&
            exception is HttpRequestException or OperationCanceledException or JsonException)
        {
            throw Unavailable();
        }
    }

    private static bool ValidText(string? text, int maximum) =>
        text is { Length: > 0 } && text.Length <= maximum && !string.IsNullOrWhiteSpace(text);

    private static AppException Unavailable() => new(503, "advisory_unavailable", "AI advisory is unavailable. Try again later.");

    public sealed record AdvisoryResult(string Model, string Summary, string[] ReviewPoints);
}
