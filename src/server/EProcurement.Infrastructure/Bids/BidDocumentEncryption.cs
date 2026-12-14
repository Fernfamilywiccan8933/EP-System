using System.Security.Cryptography;
using System.Text;
using EProcurement.Application.Common;
using EProcurement.Domain.Bids;
using Microsoft.Extensions.Configuration;

namespace EProcurement.Infrastructure.Bids;

internal sealed class BidDocumentEncryption(IConfiguration configuration)
{
    private const int NonceLength = 12;
    private const int TagLength = 16;
    private const int HeaderLength = NonceLength + TagLength;

    public byte[] Encrypt(BidDocument document, ReadOnlySpan<byte> content)
    {
        using var cipher = CreateCipher();
        var payload = new byte[HeaderLength + content.Length];
        var nonce = payload.AsSpan(0, NonceLength);
        RandomNumberGenerator.Fill(nonce);
        cipher.Encrypt(nonce, content, payload.AsSpan(HeaderLength), payload.AsSpan(NonceLength, TagLength),
            AssociatedData(document));
        return payload;
    }

    public byte[] Decrypt(BidDocument document)
    {
        using var cipher = CreateCipher();
        var payload = document.EncryptedContent.AsSpan();
        var content = new byte[payload.Length - HeaderLength];
        cipher.Decrypt(payload[..NonceLength], payload[HeaderLength..], payload.Slice(NonceLength, TagLength), content,
            AssociatedData(document));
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
