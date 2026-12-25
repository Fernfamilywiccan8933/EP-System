using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using EProcurement.Application.Common;

namespace EProcurement.Api.Controllers;

public sealed class LocalAdvisoryClient(IHttpClientFactory clients, IConfiguration configuration, TimeProvider clock)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public async Task<T> RequestAsync<T>(string route, object evidence, CancellationToken cancellationToken) where T : class
    {
        var secret = configuration["Advisory:SigningKey"];
        if (secret is not { Length: >= 32 }) throw Unavailable();
        var payload = JsonSerializer.SerializeToUtf8Bytes(evidence, Json);
        var timestamp = clock.GetUtcNow().ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        using var signer = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(secret));
        signer.AppendData(Encoding.ASCII.GetBytes(timestamp + "."));
        signer.AppendData(payload);
        using var message = new HttpRequestMessage(HttpMethod.Post, route)
        {
            Content = new ByteArrayContent(payload),
        };
        message.Content.Headers.ContentType = new("application/json");
        message.Headers.Add("X-Advisory-Timestamp", timestamp);
        message.Headers.Add("X-Advisory-Signature", Convert.ToHexStringLower(signer.GetHashAndReset()));

        try
        {
            using var client = clients.CreateClient(BidAdvisoryController.ClientName);
            using var response = await client.SendAsync(message, cancellationToken);
            if (response.StatusCode == HttpStatusCode.UnprocessableEntity)
                throw new AppException(422, "advisory_no_text", "The advisory service could not read text from this PDF.");
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<T>(Json, cancellationToken) ?? throw Unavailable();
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested &&
            exception is HttpRequestException or OperationCanceledException or JsonException)
        {
            throw Unavailable();
        }
    }

    internal static bool ValidText(string? text, int maximum) =>
        text is { Length: > 0 } && text.Length <= maximum && !string.IsNullOrWhiteSpace(text);

    internal static AppException Unavailable() => new(503, "advisory_unavailable", "AI advisory is unavailable. Try again later.");
}
