using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EProcurement.Application.Bids;
using EProcurement.Application.Common;
using EProcurement.Domain.Bids;
using Microsoft.Extensions.Configuration;

namespace EProcurement.Infrastructure.Bids;

internal sealed class BidDocumentEncryption(IConfiguration configuration)
{
    private const int NonceLength = 12;
    private const int TagLength = 16;
    private const int HeaderLength = NonceLength + TagLength;

    public byte[] Encrypt(BidDocument document, ReadOnlySpan<byte> content) => Encrypt(content, AssociatedData(document));

    public BidPriceQuote EncryptQuote(Bid bid, BidQuote quote) => new()
    {
        BidId = bid.Id, GovernmentEntityId = bid.GovernmentEntityId, TenderId = bid.TenderId,
        EncryptedContent = Encrypt(JsonSerializer.SerializeToUtf8Bytes(quote), QuoteData(bid.GovernmentEntityId, bid.TenderId, bid.Id)),
    };

    public BidQuote DecryptQuote(BidPriceQuote quote)
    {
        try
        {
            return JsonSerializer.Deserialize<BidQuote>(Decrypt(quote.EncryptedContent,
                QuoteData(quote.GovernmentEntityId, quote.TenderId, quote.BidId)))!;
        }
        catch (CryptographicException)
        {
            throw new AppException(503, ErrorCodes.BidDocumentStorageUnavailable, "Bid storage is unavailable.");
        }
    }

    private static byte[] QuoteData(Guid entityId, Guid tenderId, Guid bidId) =>
        Encoding.UTF8.GetBytes($"eprocurement:bid-price-quote:v1:{entityId:D}:{tenderId:D}:{bidId:D}");

    private byte[] Encrypt(ReadOnlySpan<byte> content, byte[] associatedData)
    {
        using var cipher = CreateCipher();
        var payload = new byte[HeaderLength + content.Length];
        var nonce = payload.AsSpan(0, NonceLength);
        RandomNumberGenerator.Fill(nonce);
        cipher.Encrypt(nonce, content, payload.AsSpan(HeaderLength), payload.AsSpan(NonceLength, TagLength),
            associatedData);
        return payload;
    }

    public byte[] Decrypt(BidDocument document) => Decrypt(document.EncryptedContent, AssociatedData(document));

    private byte[] Decrypt(ReadOnlySpan<byte> payload, byte[] associatedData)
    {
        using var cipher = CreateCipher();
        var content = new byte[payload.Length - HeaderLength];
        cipher.Decrypt(payload[..NonceLength], payload[HeaderLength..], payload.Slice(NonceLength, TagLength), content,
            associatedData);
        return content;
    }

    private AesGcm CreateCipher()
    {
        Span<byte> key = stackalloc byte[32];
        try
        {
            if (!Convert.TryFromBase64String(configuration["BidDocuments:EncryptionKey"] ?? "", key, out var length)
                || length != key.Length)
            {
                throw new AppException(503, ErrorCodes.BidDocumentStorageUnavailable, "Bid document storage is unavailable.");
            }

            return new AesGcm(key, TagLength);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    private static byte[] AssociatedData(BidDocument document) =>
        Encoding.UTF8.GetBytes($"eprocurement:bid-document:v1:{document.Id:D}:{document.SupplierId:D}:{document.GovernmentEntityId:D}:{document.TenderId:D}:{document.Envelope}");
}
